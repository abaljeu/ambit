namespace Gambol.Server

open System
open System.Threading
open Gambol.Shared

/// PostgreSQL-backed persist filling. Does not start a mailbox.
type DbAgent = private {
    filling: PersistFilling
    projectionHold: (unit -> unit) ref
}

[<RequireQualifiedAccess>]
module DbAgent =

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

    let private createLoaded
        (initialState: GraphAtEvent)
        (connectionString: string)
        (liveSaveDataDir: string option)
        persistNode
        (runStartupSweep:
            Graph -> Result<DatabaseProjection.ProjectionMaintenanceResult, string>)
        : DbAgent =
        let loaded =
            DbAgentLoaded.makeLoaded
                initialState
                connectionString
                liveSaveDataDir
                persistNode
        DbAgentLoaded.loadReconciled loaded
        let stack = PersistRequestStack.create ()
        loaded.stack.Value <- Some stack
        let join =
            PersistThread.startPacedPersist {
                currentState = fun () -> Volatile.Read(&loaded.state).Value
                take = fun () -> PersistRequestStack.takeUntilStop stack
                persistNode =
                    fun graph nodeId ->
                        DbAgentLoaded.persistLive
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
            { handlers = DbAgentPost.coreMailboxAccess loaded
              onError = logUnhandledException loaded.liveSaveDataDir
              formatError = formatError loaded.liveSaveDataDir
              isReady = fun () -> loaded.ready.Task.IsCompletedSuccessfully
              dispose = stopPersist
              until = Some(DbAgentLoaded.startupPrelude loaded runStartupSweep)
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
            DbAgentLoaded.loadInitialState liveSaveDataDir connectionString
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
