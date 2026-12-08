namespace Gambol.Server

open System
open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Gambol.Shared

/// PostgreSQL-backed persist filling. Does not start a mailbox.
type DbAgent = private {
    filling: PersistFilling
    projectionHold: (unit -> unit) ref
}

[<RequireQualifiedAccess>]
module DbAgent =

    type private PendingProjection = {
        graphOnly: bool
        fresh: Ev list
        stateToStore: GraphAtEvent
        confirmations: Ev list
        externalChanges: bool
    }

    type private LoadedPersist = {
        state: GraphAtEvent ref
        pendingProjection: PendingProjection option ref
        eventLog: EventLog ref
        diffInProgress: bool ref
        diffNeeded: bool ref
        diffWorkspaces: NodeId list ref
        diffIds: NodeId list ref
        opsNotifiedIds: NodeId list ref
        diffMarksLeft: int ref
        ready: TaskCompletionSource<unit>
        persistFinished: (Notice -> unit) option ref
        startupError: string option ref
        connectionString: string
        liveSaveDataDir: string option
        persistNode: string -> Graph -> NodeId -> Result<DateTime, string>
        stack: PersistRequest BlockingCollection option ref
        rememberQueue: PendingProjection list ref
        projectionQueue: PendingProjection list ref
        projectionHold: (unit -> unit) ref
        eventStamp: Database.EventStamp option ref
    }

    let private loadReconciled (loaded: LoadedPersist) =
        let before = loaded.state.Value
        let state, log =
            DbAgentHistory.reconcileStartup
                loaded.connectionString
                loaded.liveSaveDataDir
                before
        loaded.eventLog.Value <- log
        loaded.state.Value <- Database.stampReplayed loaded.connectionString before state

    let private loadInitialState
        (dataDir: string option)
        (connectionString: string)
        : Async<GraphAtEvent> =
        Database.loadPersistedStateFor connectionString dataDir
        |> Async.AwaitTask

    let private makeLoaded
        (initialState: GraphAtEvent)
        (connectionString: string)
        (liveSaveDataDir: string option)
        persistNode
        : LoadedPersist =
        { state = ref initialState
          pendingProjection = ref None
          eventLog = ref EventLog.empty
          diffInProgress = ref false
          diffNeeded = ref false
          diffWorkspaces = ref []
          diffIds = ref []
          opsNotifiedIds = ref []
          diffMarksLeft = ref 0
          ready =
            TaskCompletionSource<unit>(
                TaskCreationOptions.RunContinuationsAsynchronously)
          persistFinished = ref None
          startupError = ref None
          connectionString = connectionString
          liveSaveDataDir = liveSaveDataDir
          persistNode = persistNode
          stack = ref None
          rememberQueue = ref []
          projectionQueue = ref []
          projectionHold = ref (fun () -> ())
          eventStamp = ref None }

    let private trimDeletedIds loaded deletedIds =
        let deletedNodeIds = deletedIds |> List.map NodeId
        let trim = DatabaseProjection.trimDeletedNodes deletedNodeIds
        loaded.state.Value <-
            { loaded.state.Value with graph = trim loaded.state.Value.graph }

    let private readProjection loaded =
        Database.tryLoadGraphFromProjection loaded.connectionString
        |> Async.AwaitTask
        |> Async.RunSynchronously

    let private projectionFailed e =
        Error $"Startup projection sweep failed: {e}"

    /// Another host may have committed a repair after this load.
    /// Replay keeps events that are still ahead of that projection.
    let private reloadRecovered loaded graph eventId =
        let baseState =
            { loaded.state.Value with graph = graph; eventId = eventId }
        let recovered =
            DbAgentStartupLog.recoverLogging
                loaded.liveSaveDataDir
                baseState
                loaded.eventLog.Value
        loaded.state.Value <- fst recovered

    let private applyMaintenance loaded
        (result: DatabaseProjection.ProjectionMaintenanceResult)
        =
        let liveDb =
            not (String.IsNullOrWhiteSpace loaded.connectionString)
        if result.requiresReload then
            match readProjection loaded with
            | Ok (graph, _) ->
                loaded.state.Value <-
                    { loaded.state.Value with graph = graph }
                Ok ()
            | Error e -> projectionFailed e
        elif liveDb then
            match readProjection loaded with
            | Ok (graph, eventId) ->
                reloadRecovered loaded graph eventId
                Ok ()
            | Error e -> projectionFailed e
        else
            trimDeletedIds loaded result.deletedIds
            Ok ()

    let private accepted loaded eventId confirmed externalChanges =
        CoreChanges.accepted
            eventId
            loaded.ready.Task.IsCompletedSuccessfully
            confirmed
            externalChanges

    let private tryPersistedEvent loaded submissionId =
        loaded.eventLog.Value.events
        |> List.tryFind (fun e -> e.submissionId = submissionId)

    let private applyOneEvent
        loaded
        (graphOnly: bool)
        ((s: GraphAtEvent), confirmations, externalChanges)
        (event: Ev)
        =
        match tryPersistedEvent loaded event.submissionId with
        | Some storedEvent ->
            Ok(s, storedEvent :: confirmations, externalChanges)
        | None ->
            match Ev.ops event with
            | None -> Error "Event has no Ops"
            | Some ops ->
                let result, amended, appliedOps =
                    ChangeAmendment.applyPosted
                        graphOnly
                        event.id
                        event
                        ops
                        s
                match result with
                | ApplyResult.Invalid (_, errMsg) -> Error errMsg
                | ApplyResult.Unchanged _ ->
                    Error "Unchanged submission is rejected."
                | ApplyResult.Changed s' ->
                    let applied = Ev.withOps event appliedOps
                    let nextState =
                        Database.stampPosted
                            loaded.connectionString
                            loaded.eventStamp
                            event
                            appliedOps
                            { s' with eventId = event.id }
                    Ok(nextState, applied :: confirmations, externalChanges || amended)

    let private applyBatch loaded (graphOnly: bool) events =
        try
            events
            |> List.fold
                (fun acc event ->
                    match acc with
                    | Error err -> Error err
                    | Ok stateAndLog ->
                        applyOneEvent loaded graphOnly stateAndLog event)
                (Ok(loaded.state.Value, [], false))
            |> Result.map (fun (newState, confirmations, externalChanges) ->
                newState, List.rev confirmations, externalChanges)
        with ex ->
            eprintfn "DbAgent: failed to apply batch: %s" ex.Message
            Error $"Database error: {ex.Message}"

    let private persistGraphProjection loaded (newState: GraphAtEvent) events =
        if String.IsNullOrWhiteSpace loaded.connectionString then
            Ok ()
        elif List.isEmpty (Map.toList newState.graph.nodes) then
            Ok ()
        else
            try
                use conn = Database.getConnection loaded.connectionString
                conn.Open()
                use tx = conn.BeginTransaction()
                let patch =
                    DatabaseProjection.plan
                        newState.graph
                        newState.eventId
                        events
                (DatabaseProjection.persistWithTx tx newState.graph patch)
                    .GetAwaiter()
                    .GetResult()
                tx.Commit()
                Ok ()
            with ex ->
                eprintfn "DbAgent: failed to persist projection: %s" ex.Message
                Error $"Database error: {ex.Message}"

    /// Workspaces that own the ops which requested this file diff.
    let private workspacesTouched (graph: Graph) (events: Ev list) =
        events
        |> List.collect (fun event ->
            Ev.ops event |> Option.defaultValue [])
        |> List.choose DocumentOpImpact.opAnchor
        |> List.choose (GraphQuery.enclosingWorkspace graph)
        |> List.distinct

    let private rememberWorkspaces loaded (graph: Graph) (events: Ev list) =
        let more = workspacesTouched graph events
        loaded.diffWorkspaces.Value <-
            loaded.diffWorkspaces.Value @ more |> List.distinct

    let private pushIds (loaded: LoadedPersist) (ids: NodeId list) =
        match loaded.stack.Value with
        | None -> ()
        | Some stack ->
            ids
            |> List.iter (fun nodeId ->
                PersistRequestStack.push stack { nodeId = nodeId })

    let private startFileDiff loaded =
        let graph = loaded.state.Value.graph
        let skip = loaded.opsNotifiedIds.Value
        loaded.opsNotifiedIds.Value <- []
        let pending = loaded.diffWorkspaces.Value
        loaded.diffWorkspaces.Value <- []
        let unparsed id =
            PersistThread.unparsedNode graph id
        let ids =
            pending
            |> List.filter (fun id ->
                not (List.contains id skip) && not (unparsed id))
        let held = pending |> List.filter unparsed
        match ids with
        | [] ->
            if not (List.isEmpty held) then
                loaded.diffWorkspaces.Value <- held
                loaded.diffNeeded.Value <- true
            else
                loaded.diffNeeded.Value <- false
                if List.isEmpty pending then
                    eprintfn
                        "DbAgent: file diff has no owning workspace"
        | _ ->
            if List.isEmpty held then
                loaded.diffNeeded.Value <- false
            else
                loaded.diffWorkspaces.Value <- held
                loaded.diffNeeded.Value <- true
            loaded.diffInProgress.Value <- true
            loaded.diffIds.Value <- ids
            loaded.diffMarksLeft.Value <- List.length ids
            pushIds loaded ids

    let private requestFileDiff loaded =
        match loaded.persistFinished.Value with
        | Some _ -> startFileDiff loaded
        | None -> ()

    let private validatePostChange loaded graphOnly preGraph postGraph =
        match graphOnly, loaded.liveSaveDataDir with
        | true, _ -> Ok ()
        | false, None -> Ok ()
        | false, Some dataDir ->
            DocumentPersistChange.validatePathMoves dataDir preGraph postGraph
            |> Result.bind (fun () ->
                DocumentPersistChange.validateGraphDiskEffects
                    dataDir
                    preGraph
                    postGraph)

    let private submitLiveOps loaded =
        match loaded.stack.Value with
        | None -> Error "persist stack is not bound"
        | Some _ -> Ok ()

    let private persistLiveChange loaded graphOnly fresh =
        match graphOnly, loaded.liveSaveDataDir, fresh with
        | false, Some _, _::_ -> submitLiveOps loaded
        | _ -> Ok ()

    let private clearPendingProjection loaded =
        loaded.pendingProjection.Value <- None

    let private stashPendingProjection
        loaded
        (pending: PendingProjection)
        =
        loaded.pendingProjection.Value <- Some pending

    let private runProjection loaded (pending: PendingProjection) =
        loaded.projectionHold.Value ()
        CoreMailboxEvents.runBounded
            CoreMailboxEvents.ChangeProcessingTimeoutMs
            (fun () ->
                persistGraphProjection
                    loaded
                    pending.stateToStore
                    pending.confirmations)

    let private acceptedFor loaded (pending: PendingProjection) =
        accepted
            loaded
            pending.stateToStore.eventId
            pending.confirmations
            pending.externalChanges

    let private rememberFresh loaded (pending: PendingProjection) =
        if not pending.graphOnly && not (List.isEmpty pending.fresh) then
            let queue = loaded.rememberQueue
            queue.Value <- pending :: queue.Value

    let private flushRemember loaded =
        let queue = loaded.rememberQueue
        let items = List.rev queue.Value
        queue.Value <- []
        items |> List.iter (fun pending ->
            rememberWorkspaces loaded pending.stateToStore.graph pending.fresh)

    let private combinePending
        (older: PendingProjection)
        (newer: PendingProjection)
        =
        { newer with
            confirmations = older.confirmations @ newer.confirmations
            fresh = older.fresh @ newer.fresh }

    /// A failed write stays pending. This post does not try that write again.
    let private keepFailedProjection loaded (pending: PendingProjection) =
        let kept =
            match loaded.pendingProjection.Value with
            | Some older -> combinePending older pending
            | None -> pending
        stashPendingProjection loaded kept

    let private publishStoredChange loaded (pending: PendingProjection) =
        loaded.state.Value <- pending.stateToStore
        rememberFresh loaded pending
        loaded.projectionQueue.Value <- loaded.projectionQueue.Value @ [ pending ]
        Ok(acceptedFor loaded pending)

    let private storeThenPublish loaded pending store =
        match store (acceptedFor loaded pending) with
        | Error err -> Error err
        | Ok event ->
            publishStoredChange loaded pending
            |> Result.map (fun accepted -> event, accepted)

    let private finishAppliedPostChange
        loaded
        (pending: PendingProjection)
        store
        =
        let preGraph = loaded.state.Value.graph
        match
            validatePostChange
                loaded
                pending.graphOnly
                preGraph
                pending.stateToStore.graph
        with
        | Error err -> Error err
        | Ok () ->
            match
                persistLiveChange
                    loaded
                    pending.graphOnly
                    pending.fresh
            with
            | Error err -> Error err
            | Ok () -> storeThenPublish loaded pending store

    let private writeQueuedProjection loaded =
        let accept pending =
            match runProjection loaded pending with
            | Ok () -> true
            | Error error ->
                loaded.liveSaveDataDir
                |> Option.iter (fun dir ->
                    ErrorLog.append dir "PROJECTION-WRITE" error)
                false
        match loaded.projectionQueue.Value with
        | next :: rest ->
            loaded.projectionQueue.Value <- rest
            let wroteOlder =
                match loaded.pendingProjection.Value with
                | None -> true
                | Some older -> accept older
            if wroteOlder then clearPendingProjection loaded
            if not wroteOlder || not (accept next) then
                keepFailedProjection loaded next
            Ok ()
        | [] -> Ok ()

    let private freshConfirmations (events: Ev list) confirmations =
        let submittedIds =
            events
            |> List.map (fun event -> event.submissionId)
            |> Set.ofList
        confirmations
        |> List.filter (fun event ->
            Set.contains event.submissionId submittedIds)

    let private appliedPost loaded (pending: PendingProjection) store =
        if pending.stateToStore.eventId = loaded.state.Value.eventId then
            let current = acceptedFor loaded pending
            store current |> Result.map (fun event -> event, current)
        else
            finishAppliedPostChange loaded pending store

    let private processPostEvents loaded (events: Ev list) graphOnly store =
        if events.IsEmpty then
            Error "changes must not be empty"
        else
            match
                CoreMailboxEvents.runBounded
                    CoreMailboxEvents.ChangeProcessingTimeoutMs
                    (fun () -> applyBatch loaded graphOnly events)
            with
            | Error err -> Error err
            | Ok (newState, confirmations, externalChanges) ->
                appliedPost
                    loaded
                    { graphOnly = graphOnly
                      fresh =
                          freshConfirmations events confirmations
                      stateToStore = newState
                      confirmations = confirmations
                      externalChanges = externalChanges }
                    store

    let private countDiffMark loaded nodeId =
        let counts =
            loaded.diffInProgress.Value
            && List.contains nodeId loaded.diffIds.Value
        if counts then
            loaded.diffIds.Value <-
                loaded.diffIds.Value
                |> List.filter (fun id -> id <> nodeId)
            let left = loaded.diffMarksLeft.Value - 1
            if left > 0 then
                loaded.diffMarksLeft.Value <- left
            else
                loaded.diffMarksLeft.Value <- 0
                loaded.diffInProgress.Value <- false
                if loaded.diffNeeded.Value then
                    requestFileDiff loaded

    let private eventsSince loaded after =
        DbAgentHistory.eventsSince
            loaded.connectionString
            loaded.liveSaveDataDir
            loaded.eventLog
            after

    let private rememberPersistedEvent loaded (persisted: Ev) =
        loaded.eventLog.Value <-
            EventLog.restore [ persisted ] loaded.eventLog.Value

    let private writePersistedEvent loaded (persisted: Ev) =
        try
            Database.appendStampedEvent
                loaded.connectionString loaded.eventStamp persisted
            rememberPersistedEvent loaded persisted
            Ok ()
        with ex ->
            Error $"Event persist error: {ex.Message}"

    let private appendPersistedEvent loaded (persisted: Ev) =
        let recorded =
            if String.IsNullOrWhiteSpace loaded.connectionString then
                rememberPersistedEvent loaded persisted
                Ok ()
            else
                CoreMailboxEvents.runBounded
                    CoreMailboxEvents.ChangeProcessingTimeoutMs
                    (fun () -> writePersistedEvent loaded persisted)
        match recorded with
        | Error error -> Error error
        | Ok () ->
            loaded.state.Value <-
                Ev.withLiveIdWhenNoOps loaded.state.Value persisted
            Ok ()

    let private noteParsed (loaded: LoadedPersist) (nodeId: NodeId) =
        match Map.tryFind nodeId loaded.state.Value.graph.nodes with
        | Some node when
            node.documentState.parseState = ParseState.Parsed
            && node.documentState.persistState =
                PersistState.Unpersisted ->
            if
                loaded.diffNeeded.Value
                && not loaded.diffInProgress.Value
            then
                requestFileDiff loaded
        | _ -> ()

    /// A failed write leaves the node Unpersisted. Drop an in-progress
    /// file diff so a later post can try again.
    let private noteWriteFailed (loaded: LoadedPersist) () =
        if loaded.diffInProgress.Value then
            let pending = loaded.diffIds.Value
            loaded.diffIds.Value <- []
            loaded.diffMarksLeft.Value <- 0
            loaded.diffInProgress.Value <- false
            loaded.diffWorkspaces.Value <-
                List.distinct (pending @ loaded.diffWorkspaces.Value)
        loaded.diffNeeded.Value <- true

    let private notePersisted (loaded: LoadedPersist) () =
        if List.isEmpty loaded.diffWorkspaces.Value then
            ()
        elif loaded.diffInProgress.Value then
            loaded.diffNeeded.Value <- true
        else
            requestFileDiff loaded

    /// The mailbox push already queued this node. A later file diff skips it.
    let private rememberPushed (loaded: LoadedPersist) (nodeId: NodeId) =
        loaded.opsNotifiedIds.Value <-
            nodeId :: loaded.opsNotifiedIds.Value |> List.distinct
        PersistRequestStack.pushBoundNode loaded.stack nodeId

    let private persistNoticeRow loaded notice graph =
        if String.IsNullOrWhiteSpace loaded.connectionString then
            ()
        else
            try
                (Database.writeNoticeRow
                    loaded.connectionString
                    notice
                    graph)
                    .GetAwaiter()
                    .GetResult()
            with ex ->
                eprintfn
                    "DbAgent: failed to persist notice: %s"
                    ex.Message

    let private coreMailboxAccess loaded = {
        graphAtEvent = fun () ->
            flushRemember loaded
            Ok loaded.state.Value
        getEventId = fun () -> Ok loaded.state.Value.eventId
        getEventsSince = fun after -> Ok(eventsSince loaded after)
        getEventLog = fun () -> Ok loaded.eventLog.Value
        findSubmissionEvent = fun submissionId ->
            CoreMailboxEvents.findExisting
                loaded.eventLog.Value.events
                (DbAgentHistory.findSubmissionEvent
                    loaded.connectionString)
                submissionId
        appendEvent = appendPersistedEvent loaded
        applyEvent = fun event graphOnly store ->
            processPostEvents loaded [ event ] graphOnly store
        writeProjection = fun () -> writeQueuedProjection loaded
        replaceGraph = fun notice graph ->
            loaded.state.Value <-
                { loaded.state.Value with graph = graph }
            persistNoticeRow loaded notice graph
        noteDiffDone = countDiffMark loaded
        noteParsed = noteParsed loaded
        pushPersist = rememberPushed loaded
        notePersisted = notePersisted loaded
        noteWriteFailed = noteWriteFailed loaded
    }

    let private logUnhandledException liveSaveDataDir operation context (ex: exn) =
        match liveSaveDataDir with
        | Some dataDir ->
            if operation = "file step" then ErrorLog.append dataDir "FILE-STEP" ex.Message
            HttpResponseLog.appendException
                (HttpResponseLog.logPath dataDir)
                "DbAgent"
                operation
                context
                ex
        | None ->
            eprintfn
                "DbAgent: unhandled exception in %s (%s): %s"
                operation
                context
                ex.Message

    let private formatError liveSaveDataDir operation =
        match liveSaveDataDir with
        | Some dir ->
            $"Internal server error in DbAgent {operation} (dataDir={dir})."
        | None ->
            $"Internal server error in DbAgent {operation}."

    let private recordStartupSweepFailure loaded (error: string) =
        ErrorLog.appendStartupSweepFailure loaded.liveSaveDataDir error
        loaded.startupError.Value <- Some error
        Error error

    let private startupPrelude loaded runStartupSweep = async {
        let result =
            try
                runStartupSweep loaded.state.Value.graph
            with ex ->
                Error $"Startup projection sweep failed: {ex.Message}"
        match result with
        | Ok maintenanceResult ->
            match applyMaintenance loaded maintenanceResult with
            | Ok () ->
                loaded.ready.TrySetResult() |> ignore
                return Ok ()
            | Error error ->
                return recordStartupSweepFailure loaded error
        | Error error ->
            return recordStartupSweepFailure loaded error
    }

    /// No data directory: there is no file. Keep the node's current time.
    let private persistLive
        (dataDir: string option)
        (persistNode: string -> Graph -> NodeId -> Result<DateTime, string>)
        (graph: Graph)
        (nodeId: NodeId)
        : Result<DateTime, string> =
        match dataDir with
        | Some dir -> persistNode dir graph nodeId
        | None ->
            match Map.tryFind nodeId graph.nodes with
            | None -> Error "node not found"
            | Some node -> Ok(NodeUpdateTime.toDbPrecision node.updateTime)

    let private createLoaded
        (initialState: GraphAtEvent)
        (connectionString: string)
        (liveSaveDataDir: string option)
        persistNode
        (runStartupSweep:
            Graph -> Result<DatabaseProjection.ProjectionMaintenanceResult, string>)
        : DbAgent =
        let loaded =
            makeLoaded
                initialState
                connectionString
                liveSaveDataDir
                persistNode
        loadReconciled loaded
        let stack = PersistRequestStack.create ()
        loaded.stack.Value <- Some stack
        let join =
            PersistThread.startPacedPersist {
                currentState = fun () -> Volatile.Read(&loaded.state).Value
                take = fun () -> PersistRequestStack.takeUntilStop stack
                persistNode =
                    fun graph nodeId ->
                        persistLive
                            loaded.liveSaveDataDir
                            loaded.persistNode
                            graph
                            nodeId
                postNotice = PersistThread.postWhenBound loaded.persistFinished
            } ServerRunRegistry.afterSlice
        let stopPersist () =
            PersistRequestStack.stop stack
            join ()
        { filling =
            { handlers = coreMailboxAccess loaded
              onError = logUnhandledException loaded.liveSaveDataDir
              formatError = formatError loaded.liveSaveDataDir
              isReady = fun () -> loaded.ready.Task.IsCompletedSuccessfully
              dispose = stopPersist
              until = Some(startupPrelude loaded runStartupSweep)
              bindPersistFinished = fun post -> loaded.persistFinished.Value <- Some post
              noteDeferred = PersistRequestStack.noteDeferred stack
              releaseDeferred = PersistRequestStack.releaseDeferred stack }
          projectionHold = loaded.projectionHold }

    let private liveStartupSweep
        (dataDir: string option)
        (connectionString: string)
        (_: Graph)
        =
        try
            let result =
                DatabaseProjection.startupSweepPatch
                |> DatabaseProjection.maintenanceCommand
                |> DatabaseProjection.executeMaintenance connectionString
                |> Async.AwaitTask
                |> Async.RunSynchronously
            match result with
            | Error e -> Error $"Startup projection sweep failed: {e}"
            | Ok r ->
                let facts = r.logFacts
                let affected =
                    facts.affectedNodeIds
                    |> List.map string
                    |> String.concat ", "
                let message =
                    $"DbAgent: projection repair deleted={facts.deletedCount} "
                    + $"ownershipUpdates={facts.ownershipUpdateCount} "
                    + $"insertNodes={facts.insertNodeCount} "
                    + $"insertChildren={facts.insertChildCount} "
                    + $"ordinalShifts={facts.ordinalShiftCount} "
                    + $"affected=[{affected}]"
                eprintfn "%s" message
                ErrorLog.appendProjectionRepair dataDir message
                Ok r
        with ex ->
            Error $"Startup projection sweep failed: {ex.Message}"

    let private createWithLiveSave
        (connectionString: string)
        (liveSaveDataDir: string option)
        : DbAgent =
        let initialState =
            loadInitialState liveSaveDataDir connectionString
            |> Async.RunSynchronously
        createLoaded
            initialState
            connectionString
            liveSaveDataDir
            DocumentPersistChange.persistNode
            (liveStartupSweep liveSaveDataDir connectionString)

    let private wrapFakeSweep
        (runStartupSweep: Graph -> Result<Guid list, string>)
        : Graph -> Result<DatabaseProjection.ProjectionMaintenanceResult, string> =
        fun graph ->
            runStartupSweep graph
            |> Result.map (fun ids ->
                { deletedIds = ids
                  requiresReload = false
                  logFacts = ProjectionOwnershipRepair.emptyPlan.logFacts })

    let createForTest
        (initialState: GraphAtEvent)
        (runStartupSweep: Graph -> Result<Guid list, string>)
        : DbAgent =
        createLoaded
            initialState
            ""
            None
            DocumentPersistChange.persistNode
            (wrapFakeSweep runStartupSweep)

    /// Test-only seam: injects a stand-in for the live-persist step (and an optional
    /// liveSaveDataDir) so failure/timeout behavior can be exercised without a real DB
    /// connection or the real (slow/bug-prone) document reconcile path.
    let createForTestWithDependencies
        (initialState: GraphAtEvent)
        (liveSaveDataDir: string option)
        persistNode
        (runStartupSweep: Graph -> Result<Guid list, string>)
        : DbAgent =
        createLoaded
            initialState
            ""
            liveSaveDataDir
            persistNode
            (wrapFakeSweep runStartupSweep)

    let createWithDataDir
        (connectionString: string)
        (dataDir: string)
        : DbAgent =
        createWithLiveSave connectionString (Some dataDir)

    let create (connectionString: string) : DbAgent =
        createWithLiveSave connectionString None

    let internal persist (agent: DbAgent) : PersistFilling =
        agent.filling

    let internal holdProjection (agent: DbAgent) (hold: unit -> unit) =
        agent.projectionHold.Value <- hold
