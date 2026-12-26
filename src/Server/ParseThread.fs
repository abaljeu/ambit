namespace Gambol.Server

open System.Threading
open System.Threading.Tasks
open Gambol.Shared

/// Dependencies for the long-lived Parse consumer thread (outside Core).
type ParseThreadDeps =
    { dataDir: string
      consumer: unit -> NodeId option
      push: NodeId -> unit
      getGraph: unit -> Async<Result<Graph, string>>
      postOps: NodeId -> Op list -> Async<Result<unit, string>>
      markUnparsed: NodeId -> unit
      finishParse: NodeId -> unit }

/// One long-lived Parse consumer thread: pull stack, run planParseFile
/// or Directory reconcile.
[<RequireQualifiedAccess>]
module ParseThread =

    type private InnerDeps =
        { dataDir: string
          consumer: unit -> NodeId option
          push: NodeId -> unit
          getGraph: unit -> Async<Result<Graph, string>>
          postOps: NodeId -> Op list -> Async<Result<unit, string>>
          finishParse: NodeId -> unit
          reportPlanFailure: NodeId -> string -> unit }

    let private activeStop = AsyncLocal<Task option>()

    let private reportPost (err: string) =
        eprintfn "ParseThread: content post failed: %s" err

    // Queue processing is currently wrong. It caused a whole-workspace
    // reconcile that exceeded the Azure Free plan CPU quota: 60%
    // short-window, 5% daily average. This is not a decision to drop the
    // requeue step. Re-enable once queue processing is fixed (pending
    // github-transport Load ticket: move Load onto a paced Parse thread).
    let internal requeueOnUnparsed = false

    let private enqueueIfRequeue
        (push: NodeId -> unit)
        (ids: NodeId list)
        =
        // Queue processing is currently wrong. It caused a whole-workspace
        // reconcile that exceeded the Azure Free plan CPU quota: 60%
        // short-window, 5% daily average. This is not a decision to drop
        // the requeue step. Re-enable once queue processing is fixed
        // (pending github-transport Load ticket: move Load onto a paced
        // Parse thread). Unparsed is still set by the caller.
        if requeueOnUnparsed then
            ids |> List.iter push

    let private alreadyParsed (graph: Graph) (nodeId: NodeId) =
        match Map.tryFind nodeId graph.nodes with
        | Some node when
            node.documentState.parseState = ParseState.Parsed -> true
        | _ -> false

    let private afterPost
        (deps: InnerDeps)
        (nodeId: NodeId)
        (push: NodeId list)
        (posted: Result<unit, string>)
        =
        match posted with
        | Error err -> reportPost err
        | Ok () ->
            // requeueOnUnparsed is false: Unparsed stays set, and these
            // ids are not added to the Parse queue. Queue processing is
            // currently wrong. It caused a whole-workspace reconcile that
            // exceeded the Azure Free plan CPU quota: 60% short-window,
            // 5% daily average. This is not a decision to drop the requeue
            // step. Re-enable once queue processing is fixed (pending
            // github-transport Load ticket: move Load onto a paced Parse
            // thread).
            enqueueIfRequeue deps.push push
            deps.finishParse nodeId

    let private parseFile
        (deps: InnerDeps)
        (graph: Graph)
        (fileId: NodeId)
        =
        async {
            match
                DocumentPersistWrite.planParseFile
                    deps.dataDir
                    graph
                    fileId
                    None
            with
            | Error err ->
                deps.reportPlanFailure fileId err
                return ()
            | Ok ops ->
                let! posted = deps.postOps fileId ops
                return afterPost deps fileId [] posted
        }

    let private reconcileDirectory
        (deps: InnerDeps)
        (graph: Graph)
        (directoryId: NodeId)
        =
        NodeLockPool.withLockResult graph directoryId (fun () ->
            DirectoryReconcile.planDirectoryReconcile
                { dataDir = deps.dataDir
                  graph = graph
                  directoryId = directoryId
                  discover =
                    DocumentPersistPath.discoverImmediateMembers })

    let private parseDirectory
        (deps: InnerDeps)
        (graph: Graph)
        (directoryId: NodeId)
        =
        async {
            match reconcileDirectory deps graph directoryId with
            | Error err ->
                deps.reportPlanFailure directoryId err
                return ()
            | Ok planned ->
                let! posted = deps.postOps directoryId planned.ops
                return afterPost deps directoryId planned.push posted
        }

    let private parseOne (deps: InnerDeps) (nodeId: NodeId) =
        async {
            let! graphResult = deps.getGraph ()
            match graphResult with
            | Error _ -> return ()
            | Ok graph when alreadyParsed graph nodeId -> return ()
            | Ok graph ->
                match Map.tryFind nodeId graph.nodes with
                | Some { kind = Special File } ->
                    return! parseFile deps graph nodeId
                | Some { kind = Special (Directory | Workspace) } ->
                    return! parseDirectory deps graph nodeId
                | _ -> return ()
        }

    /// A fault on an abandoned parse stays observed after stop wins the wait.
    let private observeFault (work: Task) =
        work.ContinueWith(
            (fun (doneTask: Task) -> doneTask.Exception |> ignore),
            TaskContinuationOptions.OnlyOnFaulted)
        |> ignore

    /// True when this node finished. False when parse stop won the wait.
    /// A mailbox ask does not observe parse stop, so the wait has a second signal.
    let private runUntilStop
        (work: Async<unit>)
        (stop: TaskCompletionSource<unit>)
        : bool =
        let finished = TaskCompletionSource<unit>()
        let priorStop = activeStop.Value
        activeStop.Value <- Some stop.Task
        try
            Async.StartWithContinuations(
                work,
                (fun () -> finished.TrySetResult() |> ignore),
                (fun ex -> finished.TrySetException ex |> ignore),
                (fun _ -> finished.TrySetCanceled() |> ignore))
        finally
            activeStop.Value <- priorStop
        if Task.WaitAny(finished.Task, stop.Task) = 0 then
            finished.Task.GetAwaiter().GetResult()
            true
        else
            observeFault finished.Task
            false

    let private loop
        (deps: InnerDeps)
        (pace: unit -> unit)
        (stop: TaskCompletionSource<unit>)
        =
        let rec run () =
            match deps.consumer () with
            | None -> ()
            | Some _ when stop.Task.IsCompleted -> ()
            | Some fileId ->
                if runUntilStop (parseOne deps fileId) stop then
                    pace ()
                    if not stop.Task.IsCompleted then
                        run ()
        run ()

    /// Hosts the consumer. Reset joins this thread after the stack stops.
    let private startInner (deps: InnerDeps) (pace: unit -> unit) =
        let stop = TaskCompletionSource<unit>()
        ServerRunRegistry.registerParseUnblock (fun () ->
            stop.TrySetResult() |> ignore)
        let thread =
            Thread(ThreadStart(fun () -> loop deps pace stop))
        thread.IsBackground <- true
        thread.Name <- "gambol-parse"
        thread.Start()
        let gate = obj ()
        let joined = ref false
        let join () =
            lock gate (fun () ->
                if not joined.Value then
                    joined.Value <- true
                    thread.Join())
        ServerRunRegistry.registerParseJoin join

    // Optional arguments are members. The let forms pass the silent reporter.
    type internal ParseThreadStart =
        static member startPacedParse
            (deps: ParseThreadDeps,
             pace: unit -> unit,
             ?reportPlanFailure: NodeId -> string -> unit)
            : unit =
            let report =
                defaultArg reportPlanFailure (fun _ _ -> ())
            startInner
                { dataDir = deps.dataDir
                  consumer = deps.consumer
                  push = deps.push
                  getGraph = deps.getGraph
                  postOps = deps.postOps
                  finishParse = deps.finishParse
                  reportPlanFailure = report }
                pace

        static member start
            (deps: ParseThreadDeps,
             ?reportPlanFailure: NodeId -> string -> unit)
            : unit =
            ParseThreadStart.startPacedParse(
                deps,
                ignore,
                ?reportPlanFailure = reportPlanFailure)

    let startPacedParse (deps: ParseThreadDeps) (pace: unit -> unit) =
        ParseThreadStart.startPacedParse(deps, pace)

    let start (deps: ParseThreadDeps) =
        ParseThreadStart.start(deps)

    let private postOneChunk
        (handle: CoreChangesDoor)
        (chunk: Op list)
        : Async<Result<unit, string>> =
        async {
            let event = GraphOnlyChangePost.mint "Parse" chunk
            match! CoreDoor.postGraphOnly handle event with
            | Ok _ -> return Ok ()
            | Error err -> return Error err
        }

    /// Pace between accepted Parse chunks, and the stop check after each.
    type internal ParsePacing =
        { paceAsync: unit -> Async<unit>
          isStopped: unit -> bool }

    /// Notice sink for one Parse post of one Node.
    type internal ParseNotice =
        { postNotice: Notice -> unit
          nodeId: NodeId }

    let private paceWithStop (stopTask: Task) (delayMs: int) : Async<unit> =
        async {
            if not stopTask.IsCompleted then
                let delayTask = Task.Delay delayMs
                let! _ = Task.WhenAny(delayTask, stopTask) |> Async.AwaitTask
                ()
        }

    let internal activeParsePacing () : ParsePacing =
        match activeStop.Value with
        | Some stopTask ->
            { paceAsync =
                fun () ->
                    paceWithStop stopTask ServerRunRegistry.sliceMilliseconds
              isStopped = fun () -> stopTask.IsCompleted }
        | None ->
            { paceAsync =
                fun () -> Async.Sleep ServerRunRegistry.sliceMilliseconds
              isStopped = fun () -> false }

    let rec internal postChunksPaced
        (notice: ParseNotice)
        (postChunk: Op list -> Async<Result<unit, string>>)
        (pacing: ParsePacing)
        (chunks: Op list list)
        : Async<Result<unit, string>> =
        match chunks with
        | [] -> async.Return(Ok ())
        | chunk :: rest ->
            async {
                if pacing.isStopped () then
                    return Error "parse stopped"
                else
                    match! postChunk chunk with
                    | Error _ when pacing.isStopped () ->
                        return Error "parse stopped"
                    | Error err ->
                        notice.postNotice
                            (Notice.ParseFailed(notice.nodeId, err))
                        return Error err
                    | Ok () when List.isEmpty rest -> return Ok ()
                    | Ok () when pacing.isStopped () ->
                        return Error "parse stopped"
                    | Ok () ->
                        do! pacing.paceAsync ()
                        if pacing.isStopped () then
                            return Error "parse stopped"
                        else
                            return!
                                postChunksPaced notice postChunk pacing rest
            }

    /// Posts NodeParsing, then ownership-complete Parse chunks.
    /// Notices go through postNotice, which boot hands in.
    let internal postParseOpsPaced
        (notice: ParseNotice)
        (handle: CoreChangesDoor)
        (pacing: ParsePacing)
        (ops: Op list)
        : Async<Result<unit, string>> =
        async {
            notice.postNotice (Notice.NodeParsing notice.nodeId)
            if List.isEmpty ops then
                return Ok ()
            else
                match! CoreMailboxApi.tryGraphAtEvent handle.host with
                | Error err ->
                    notice.postNotice
                        (Notice.ParseFailed(notice.nodeId, err))
                    return Error err
                | Ok state ->
                    let chunks =
                        GraphOnlyChangeChunks.splitOwnershipComplete
                            state.graph
                            ops
                    return!
                        postChunksPaced
                            notice
                            (postOneChunk handle)
                            pacing
                            chunks
        }

    let internal postParseOpsWithPace
        (notice: ParseNotice)
        (handle: CoreChangesDoor)
        (paceAsync: unit -> Async<unit>)
        (ops: Op list)
        : Async<Result<unit, string>> =
        let pacing =
            { paceAsync = paceAsync
              isStopped = (activeParsePacing ()).isStopped }
        postParseOpsPaced notice handle pacing ops

    let postParseOps
        (postNotice: Notice -> unit)
        (handle: CoreChangesDoor)
        (nodeId: NodeId)
        (ops: Op list)
        : Async<Result<unit, string>> =
        postParseOpsPaced
            { postNotice = postNotice; nodeId = nodeId }
            handle
            (activeParsePacing ())
            ops

    let graphFromHost
        (host: MailboxHost)
        : unit -> Async<Result<Graph, string>> =
        fun () ->
            async {
                match! CoreMailboxApi.tryGraphAtEvent host with
                | Error err -> return Error err
                | Ok state -> return Ok state.graph
            }

    /// Builds the parse stack and starts the consumer. Callers do not receive push.
    let bootCore (coreBoot: CoreBoot) : CoreRuntime =
        let rawPush, consumer = ParseStack.create ()
        let core, push = CoreRuntime.createPublishing coreBoot rawPush
        let parseHandle =
            CoreDoor.create true core.host core.parseCaller
        let postNotice = CoreMailboxApi.postNotice core.host
        ParseThreadStart.startPacedParse(
            { dataDir = coreBoot.DataDir
              consumer = consumer
              push = push
              getGraph = graphFromHost core.host
              postOps = postParseOps postNotice parseHandle
              markUnparsed = ignore
              finishParse =
                fun nodeId ->
                    postNotice (Notice.NodeParsed nodeId) },
            ServerRunRegistry.afterSlice,
            fun nodeId err ->
                postNotice (Notice.ParseFailed(nodeId, err)))
        core
