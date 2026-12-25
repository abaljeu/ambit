namespace Gambol.Server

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
    let private parseStopped = ref false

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

    /// Parse thread start clears this. Unblock sets it so chunk posts halt.
    let clearParseStopped () =
        parseStopped.Value <- false

    let noteParseStopped () =
        parseStopped.Value <- true

    let parseIsStopped () = parseStopped.Value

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

    let private boundMessage waitingFor =
        "reset between tests timed out while waiting for " + waitingFor

    let private tryBounded waitingFor (stop: unit -> unit) =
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
            Some(boundMessage waitingFor)

    let private run
        (choose: ServerRunStop -> (unit -> unit) option)
        (waitingFor: string)
        (items: ServerRunStop list)
        =
        items
        |> List.choose choose
        |> List.fold (fun hits stop ->
            match tryBounded waitingFor stop with
            | None -> hits
            | Some message -> message :: hits) []
        |> List.rev

    let private waitOne (task: Task) =
        let finished =
            try
                task.Wait resetBoundMs
            with _ ->
                true
        if finished then
            None
        else
            Some(boundMessage "background task")

    /// Abandoned appends can track a follower after the first wait starts.
    let private waitOutstanding () =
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
                        match waitOne task with
                        | None -> acc
                        | Some message -> message :: acc) hits
                wait next
        wait [] |> List.rev

    let private restoreHosts (hosts: ServerRunStop list) =
        lock gate (fun () -> stops.Value <- hosts @ stops.Value)

    let private resultOfHits hits =
        match hits with
        | [] -> Ok ()
        | messages -> Error messages

    /// Pool, parse unblock, parse join, mailbox, persist unblock, persist
    /// join. A late notice cannot follow the persist join.
    let private workerStopOrder =
        [
            (function
                | ServerRunStop.Pool stop -> Some stop
                | _ -> None), "actor pool stop"
            (function
                | ServerRunStop.ParseUnblock stop -> Some stop
                | _ -> None), "parse unblock"
            (function
                | ServerRunStop.ParseJoin stop -> Some stop
                | _ -> None), "parse join"
            (function
                | ServerRunStop.Mailbox stop -> Some stop
                | _ -> None), "mailbox shutdown"
            (function
                | ServerRunStop.PersistUnblock stop -> Some stop
                | _ -> None), "persist unblock"
            (function
                | ServerRunStop.PersistJoin stop -> Some stop
                | _ -> None), "persist join"
        ]

    let private finishWorkers items =
        let kindHits =
            workerStopOrder
            |> List.collect (fun (choose, waitingFor) ->
                run choose waitingFor items)
        kindHits @ waitOutstanding ()

    let private drainCollect () =
        let hosts, workers =
            takeStops ()
            |> List.partition (function
                | ServerRunStop.Host _ -> true
                | _ -> false)
        let hits = finishWorkers workers
        restoreHosts hosts
        hits

    /// Finish parse, mailbox, and persist. Host stops stay registered.
    let drainBackground () : Result<unit, string list> =
        let result = resultOfHits (drainCollect ())
        clearParseStopped ()
        result

    /// Stop background work, then the host. Actor bodies are cancelled.
    let stopAll () : Result<unit, string list> =
        let workerHits = drainCollect ()
        let hostHits =
            run (function
                | ServerRunStop.Host stop -> Some stop
                | _ -> None) "host stop" (takeStops ())
        let result =
            resultOfHits (
                workerHits @ hostHits @ waitOutstanding ())
        clearParseStopped ()
        result

    /// Sleep between one-node slices.
    /// A 5-minute window at 60% CPU is 3 CPU minutes.
    /// 100 ms keeps a slice of up to 150 ms of CPU on that line.
    [<Literal>]
    let sliceMilliseconds = 100

    let afterSlice () =
        System.Threading.Thread.Sleep sliceMilliseconds
