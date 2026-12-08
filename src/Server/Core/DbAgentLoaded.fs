namespace Gambol.Server

open System
open System.Collections.Concurrent
open System.Threading.Tasks
open Gambol.Shared

type internal PendingProjection = {
    graphOnly: bool
    fresh: Ev list
    stateToStore: GraphAtEvent
    confirmations: Ev list
    externalChanges: bool
}

type internal LoadedPersist = {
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

/// Loaded database state, startup reconcile, and file-diff marks.
[<RequireQualifiedAccess>]
module internal DbAgentLoaded =

    let loadReconciled (loaded: LoadedPersist) =
        let before = loaded.state.Value
        let state, log =
            DbAgentHistory.reconcileStartup
                loaded.connectionString
                loaded.liveSaveDataDir
                before
        loaded.eventLog.Value <- log
        loaded.state.Value <- Database.stampReplayed loaded.connectionString before state

    let loadInitialState
        (dataDir: string option)
        (connectionString: string)
        : Async<GraphAtEvent> =
        Database.loadPersistedStateFor connectionString dataDir
        |> Async.AwaitTask

    let makeLoaded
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

    /// Workspaces that own the ops which requested this file diff.
    let private workspacesTouched (graph: Graph) (events: Ev list) =
        events
        |> List.collect (fun event ->
            Ev.ops event |> Option.defaultValue [])
        |> List.choose DocumentOpImpact.opAnchor
        |> List.choose (GraphQuery.enclosingWorkspace graph)
        |> List.distinct

    let rememberWorkspaces loaded (graph: Graph) (events: Ev list) =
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

    let countDiffMark loaded nodeId =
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

    let noteParsed (loaded: LoadedPersist) (nodeId: NodeId) =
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
    let noteWriteFailed (loaded: LoadedPersist) () =
        if loaded.diffInProgress.Value then
            let pending = loaded.diffIds.Value
            loaded.diffIds.Value <- []
            loaded.diffMarksLeft.Value <- 0
            loaded.diffInProgress.Value <- false
            loaded.diffWorkspaces.Value <-
                List.distinct (pending @ loaded.diffWorkspaces.Value)
        loaded.diffNeeded.Value <- true

    let notePersisted (loaded: LoadedPersist) () =
        if List.isEmpty loaded.diffWorkspaces.Value then
            ()
        elif loaded.diffInProgress.Value then
            loaded.diffNeeded.Value <- true
        else
            requestFileDiff loaded

    /// The mailbox push already queued this node. A later file diff skips it.
    let rememberPushed (loaded: LoadedPersist) (nodeId: NodeId) =
        loaded.opsNotifiedIds.Value <-
            nodeId :: loaded.opsNotifiedIds.Value |> List.distinct
        PersistRequestStack.pushBoundNode loaded.stack nodeId

    let persistNoticeRow loaded notice graph =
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

    let private recordStartupSweepFailure loaded (error: string) =
        ErrorLog.appendStartupSweepFailure loaded.liveSaveDataDir error
        loaded.startupError.Value <- Some error
        Error error

    let startupPrelude loaded runStartupSweep = async {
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
    let persistLive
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
