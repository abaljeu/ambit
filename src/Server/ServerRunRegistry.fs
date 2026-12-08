namespace Gambol.Server

open System.Diagnostics
open System.Reflection
open System.Threading
open System.Threading.Tasks

/// One registered stop for a server started in this process.
[<RequireQualifiedAccess>]
type internal ServerRunStop =
    | Host of (unit -> unit)
    | ParseUnblock of (unit -> unit)
    | ParseJoin of (unit -> unit)
    | PersistUnblock of (unit -> unit)
    | PersistJoin of (unit -> unit)
    | Pool of (unit -> unit)
    | Mailbox of (unit -> unit)

/// Process-wide handles for servers and background work tests must stop.
module internal ServerRunRegistry =

    let private gate = obj ()
    let private stops = ref ([] : ServerRunStop list)
    let private tasks = ref ([] : Task list)
    let private persistQueued = ref 0

    /// A persist request was pushed.
    let notePersistQueued () =
        System.Threading.Interlocked.Increment persistQueued |> ignore

    /// That request has left the persist thread.
    let notePersistFinished () =
        System.Threading.Interlocked.Decrement persistQueued |> ignore

    let persistPendingCount () = persistQueued.Value

    let register (stop: ServerRunStop) =
        lock gate (fun () -> stops.Value <- stop :: stops.Value)

    let registerHost stop =
        register (ServerRunStop.Host stop)

    let registerParseUnblock stop =
        register (ServerRunStop.ParseUnblock stop)

    let registerParseJoin stop =
        register (ServerRunStop.ParseJoin stop)

    let registerPersistUnblock stop =
        register (ServerRunStop.PersistUnblock stop)

    let registerPersistJoin stop =
        register (ServerRunStop.PersistJoin stop)

    let registerPool stop =
        register (ServerRunStop.Pool stop)

    let registerMailbox stop =
        register (ServerRunStop.Mailbox stop)

    /// Remember a background task so reset can wait until it finishes.
    let track (task: Task) =
        lock gate (fun () ->
            let live =
                tasks.Value
                |> List.filter (fun item -> not item.IsCompleted)
            tasks.Value <- task :: live)

    let private takeStops () =
        lock gate (fun () ->
            let copy = stops.Value
            stops.Value <- []
            copy)

    let private takeTasks () =
        lock gate (fun () ->
            let copy = tasks.Value
            tasks.Value <- []
            copy)

    /// Each reset wait ends or fails. 8s matches change-processing's bound.
    let private resetBoundMs = 8000

    exception private ResetBoundHit of string

    let private boundMessage testName waitingFor =
        "reset between tests timed out in '"
        + testName
        + "' while waiting for "
        + waitingFor

    let private usableTestName (name: string) =
        name <> ".ctor"
        && name <> ".cctor"
        && not (name.Contains "MoveNext")
        && not (name.StartsWith "<")

    /// F# task state machine: ``method name@line``.
    let private nameBeforeAt (raw: string) =
        match raw.LastIndexOf '@' with
        | index when index > 0 -> Some(raw.Substring(0, index))
        | _ -> None

    let private testsMethodName (method: MethodBase) =
        match method.DeclaringType with
        | null -> None
        | declared ->
            match declared.Assembly.GetName().Name with
            | null -> None
            | name when name.EndsWith ".Tests" ->
                if method.Name.Contains "MoveNext" then
                    nameBeforeAt declared.Name
                else
                    Some method.Name
            | _ -> None

    let private resettingTestName () =
        let frames = StackTrace().GetFrames()
        let rec oldest index =
            if index < 0 then
                "unknown test"
            else
                match frames.[index].GetMethod() with
                | null -> oldest (index - 1)
                | method ->
                    match testsMethodName method with
                    | Some name when usableTestName name -> name
                    | _ -> oldest (index - 1)
        if isNull frames || frames.Length = 0 then
            "unknown test"
        else
            oldest (frames.Length - 1)

    let private tryBounded testName waitingFor (stop: unit -> unit) =
        let doneSignal = new ManualResetEventSlim(false)
        let worker =
            new Thread(fun () ->
                try
                    stop ()
                with _ ->
                    ()
                doneSignal.Set() |> ignore)
        worker.IsBackground <- true
        worker.Name <- "gambol-reset-bound"
        worker.Start()
        if doneSignal.Wait resetBoundMs then
            doneSignal.Dispose()
            None
        else
            Some(boundMessage testName waitingFor)

    let private run
        (choose: ServerRunStop -> (unit -> unit) option)
        (waitingFor: string)
        (testName: string)
        (items: ServerRunStop list)
        =
        items
        |> List.choose choose
        |> List.fold (fun hits stop ->
            match tryBounded testName waitingFor stop with
            | None -> hits
            | Some message -> message :: hits) []
        |> List.rev

    let private waitOne testName (task: Task) =
        let finished =
            try
                task.Wait resetBoundMs
            with _ ->
                true
        if finished then
            None
        else
            Some(boundMessage testName "background task")

    /// Abandoned appends can track a follower after the first wait starts.
    let private waitOutstanding testName =
        let rec wait hits =
            let pending =
                takeTasks ()
                |> List.filter (fun task -> not task.IsCompleted)
            if List.isEmpty pending then
                hits
            else
                let next =
                    pending
                    |> List.fold (fun acc task ->
                        match waitOne testName task with
                        | None -> acc
                        | Some message -> message :: acc) hits
                wait next
        wait [] |> List.rev

    let private restoreHosts (hosts: ServerRunStop list) =
        lock gate (fun () -> stops.Value <- hosts @ stops.Value)

    let private raiseIfAny hits =
        match hits with
        | message :: _ -> raise (ResetBoundHit message)
        | [] -> ()

    /// Pool, parse, mailbox, then persist, so a late notice cannot follow
    /// the persist join.
    let private finishWorkers testName items =
        let poolHits =
            run (function
                | ServerRunStop.Pool stop -> Some stop
                | _ -> None) "actor pool stop" testName items
        let parseUnblockHits =
            run (function
                | ServerRunStop.ParseUnblock stop -> Some stop
                | _ -> None) "parse unblock" testName items
        let parseJoinHits =
            run (function
                | ServerRunStop.ParseJoin stop -> Some stop
                | _ -> None) "parse join" testName items
        let mailboxHits =
            run (function
                | ServerRunStop.Mailbox stop -> Some stop
                | _ -> None) "mailbox shutdown" testName items
        let persistUnblockHits =
            run (function
                | ServerRunStop.PersistUnblock stop -> Some stop
                | _ -> None) "persist unblock" testName items
        let persistJoinHits =
            run (function
                | ServerRunStop.PersistJoin stop -> Some stop
                | _ -> None) "persist join" testName items
        poolHits
        @ parseUnblockHits
        @ parseJoinHits
        @ mailboxHits
        @ persistUnblockHits
        @ persistJoinHits
        @ waitOutstanding testName

    let private drainCollect testName =
        let hosts, workers =
            takeStops ()
            |> List.partition (function
                | ServerRunStop.Host _ -> true
                | _ -> false)
        let hits = finishWorkers testName workers
        restoreHosts hosts
        hits

    /// Finish parse, mailbox, and persist. Host stops stay registered.
    let drainBackground () =
        raiseIfAny (drainCollect (resettingTestName ()))

    /// Stop background work, then the host. Actor bodies are cancelled.
    let stopAll () =
        let testName = resettingTestName ()
        let workerHits = drainCollect testName
        let hostHits =
            run (function
                | ServerRunStop.Host stop -> Some stop
                | _ -> None) "host stop" testName (takeStops ())
        raiseIfAny (
            workerHits @ hostHits @ waitOutstanding testName)

    /// Sleep between one-node slices.
    /// A 5-minute window at 60% CPU is 3 CPU minutes.
    /// 100 ms keeps a slice of up to 150 ms of CPU on that line.
    [<Literal>]
    let sliceMilliseconds = 100

    let afterSlice () =
        System.Threading.Thread.Sleep sliceMilliseconds
