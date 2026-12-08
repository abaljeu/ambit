namespace Gambol.Server

open System
open Gambol.Shared

/// Apply a posted event, store it, then queue the projection.
[<RequireQualifiedAccess>]
module internal DbAgentPost =

    let private accepted (loaded: LoadedPersist) eventId confirmed externalChanges =
        CoreChanges.accepted
            eventId
            loaded.ready.Task.IsCompletedSuccessfully
            confirmed
            externalChanges

    let private tryPersistedEvent (loaded: LoadedPersist) submissionId =
        loaded.eventLog.Value.events
        |> List.tryFind (fun e -> e.submissionId = submissionId)

    let private applyOneEvent
        (loaded: LoadedPersist)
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
                            (Database.eventStampHold
                                loaded.connectionString
                                loaded.eventStamp)
                            event
                            appliedOps
                            { s' with eventId = event.id }
                    Ok(nextState, applied :: confirmations, externalChanges || amended)

    let private applyBatch (loaded: LoadedPersist) (graphOnly: bool) events =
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

    let private persistGraphProjection (loaded: LoadedPersist) (newState: GraphAtEvent) events =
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

    let private validatePostChange (loaded: LoadedPersist) graphOnly preGraph postGraph =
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

    let private submitLiveOps (loaded: LoadedPersist) =
        match loaded.stack.Value with
        | None -> Error "persist stack is not bound"
        | Some _ -> Ok ()

    let private persistLiveChange (loaded: LoadedPersist) graphOnly fresh =
        match graphOnly, loaded.liveSaveDataDir, fresh with
        | false, Some _, _::_ -> submitLiveOps loaded
        | _ -> Ok ()

    let private clearPendingProjection (loaded: LoadedPersist) =
        loaded.pendingProjection.Value <- None

    let private stashPendingProjection
        (loaded: LoadedPersist)
        (pending: PendingProjection)
        =
        loaded.pendingProjection.Value <- Some pending

    let private runProjection (loaded: LoadedPersist) (pending: PendingProjection) =
        loaded.projectionHold.Value ()
        CoreMailboxEvents.runBounded
            CoreMailboxEvents.ChangeProcessingTimeoutMs
            (fun () ->
                persistGraphProjection
                    loaded
                    pending.stateToStore
                    pending.confirmations)

    let private acceptedFor (loaded: LoadedPersist) (pending: PendingProjection) =
        accepted
            loaded
            pending.stateToStore.eventId
            pending.confirmations
            pending.externalChanges

    let private rememberFresh (loaded: LoadedPersist) (pending: PendingProjection) =
        if not pending.graphOnly && not (List.isEmpty pending.fresh) then
            let queue = loaded.rememberQueue
            queue.Value <- pending :: queue.Value

    let private flushRemember (loaded: LoadedPersist) =
        let queue = loaded.rememberQueue
        let items = List.rev queue.Value
        queue.Value <- []
        items |> List.iter (fun pending ->
            DbAgentLoaded.rememberWorkspaces loaded pending.stateToStore.graph pending.fresh)

    let private combinePending
        (older: PendingProjection)
        (newer: PendingProjection)
        =
        { newer with
            confirmations = older.confirmations @ newer.confirmations
            fresh = older.fresh @ newer.fresh }

    /// A failed write stays pending. This post does not try that write again.
    let private keepFailedProjection (loaded: LoadedPersist) (pending: PendingProjection) =
        let kept =
            match loaded.pendingProjection.Value with
            | Some older -> combinePending older pending
            | None -> pending
        stashPendingProjection loaded kept

    let private publishStoredChange (loaded: LoadedPersist) (pending: PendingProjection) =
        loaded.state.Value <- pending.stateToStore
        rememberFresh loaded pending
        loaded.projectionQueue.Value <- loaded.projectionQueue.Value @ [ pending ]
        Ok(acceptedFor loaded pending)

    let private storeThenPublish (loaded: LoadedPersist) (pending: PendingProjection) store =
        match store (acceptedFor loaded pending) with
        | Error err -> Error err
        | Ok event ->
            publishStoredChange loaded pending
            |> Result.map (fun accepted -> event, accepted)

    let private finishAppliedPostChange
        (loaded: LoadedPersist)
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

    let private writeQueuedProjection (loaded: LoadedPersist) =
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

    let private appliedPost (loaded: LoadedPersist) (pending: PendingProjection) store =
        if pending.stateToStore.eventId = loaded.state.Value.eventId then
            let current = acceptedFor loaded pending
            store current |> Result.map (fun event -> event, current)
        else
            finishAppliedPostChange loaded pending store

    let private processPostEvents (loaded: LoadedPersist) (events: Ev list) graphOnly store =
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

    let private eventsSince (loaded: LoadedPersist) after =
        DbAgentHistory.eventsSince
            loaded.connectionString
            loaded.liveSaveDataDir
            loaded.eventLog
            after

    let private rememberPersistedEvent (loaded: LoadedPersist) (persisted: Ev) =
        loaded.eventLog.Value <-
            EventLog.restore [ persisted ] loaded.eventLog.Value

    let private writePersistedEvent (loaded: LoadedPersist) (persisted: Ev) =
        try
            Database.appendStampedEvent
                (Database.eventStampHold
                    loaded.connectionString
                    loaded.eventStamp)
                persisted
            rememberPersistedEvent loaded persisted
            Ok ()
        with ex ->
            Error $"Event persist error: {ex.Message}"

    let private appendPersistedEvent (loaded: LoadedPersist) (persisted: Ev) =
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

    let coreMailboxAccess (loaded: LoadedPersist) = {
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
            DbAgentLoaded.persistNoticeRow loaded notice graph
        noteDiffDone = DbAgentLoaded.countDiffMark loaded
        noteParsed = DbAgentLoaded.noteParsed loaded
        pushPersist = DbAgentLoaded.rememberPushed loaded
        notePersisted = DbAgentLoaded.notePersisted loaded
        noteWriteFailed = DbAgentLoaded.noteWriteFailed loaded
    }
