# [09 — Error log remaining uses](../issues/09-error-log-remaining-uses.md) — implement scope

Slice: This round covers only the `DbAgent.startupPrelude` sweep failure and the `DatabaseSetup.validateAmbNetworkAgainstDb` mismatch. The `RouteRegistration.registerPersistenceAndRoutes` item is a later round.

### Signatures

[ ] `ErrorLog.append` — `string -> string -> string -> unit` in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.appendForDataDir` — `string option -> string -> string -> unit` (internal) in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.appendProjectionRepair` — `string option -> string -> unit` in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.appendDbConnectionFallback` — `string option -> string -> unit` in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.logPath` — `string -> string` in `src/Server/ErrorLog.fs`.
[ ] `DbAgent.startupPrelude` — `LoadedPersist -> (Graph -> Result<DatabaseProjection.ProjectionMaintenanceResult, string>) -> Async<Result<unit, string>>` (private) in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.liveStartupSweep` — `string option -> string -> Graph -> Result<DatabaseProjection.ProjectionMaintenanceResult, string>` (private) in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.applyMaintenance` — `LoadedPersist -> DatabaseProjection.ProjectionMaintenanceResult -> Result<unit, string>` (private) in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.projectionFailed` — `string -> Result<unit, string>` (private) in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.createLoaded` — takes `liveSaveDataDir: string option` and `runStartupSweep: Graph -> Result<DatabaseProjection.ProjectionMaintenanceResult, string>` in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.createForTestWithDependencies` — public test seam with optional `liveSaveDataDir` and fake sweep in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.createWithDataDir` — `string -> string -> DbAgent` sets `liveSaveDataDir` to `Some dataDir` in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.create` — `string -> DbAgent` sets `liveSaveDataDir` to `None` in `src/Server/Core/DbAgent.fs`.
[ ] `PersistFilling.until` — `Async<Result<unit, string>> option` in `src/Server/Core/CoreMsg.fs`.
[ ] `DatabaseSetup.validateAmbNetworkAgainstDb` — `string -> string -> DbStatus` (private) in `src/Server/DatabaseSetup.fs`.
[ ] `DatabaseSetup.documentStatesMatch` — `GraphAtEvent -> GraphAtEvent -> bool` in `src/Server/DatabaseSetup.fs`.
[ ] `DatabaseSetup.resolveDbConnection` — `PersistenceMode -> string -> string -> DbStatus` in `src/Server/DatabaseSetup.fs`.
[ ] `DatabaseSetup.statusFromMatches` — `bool -> bool -> DbStatus` in `src/Server/DatabaseSetup.fs`.
[ ] `Database.loadPersistedStateFor` — `string -> string option -> Task<GraphAtEvent>` in `src/Server/Database.fs`.
[ ] `TestBackend.readErrorsLog` — `string -> string` in `tests/Server.Tests/TestBackend.fs`.
[ ] `TestBackend.newTempDir` — `unit -> string` in `tests/Server.Tests/TestBackend.fs`.

### Match sites

[ ] `createLoaded` in `DbAgent.fs` sets `until = Some(startupPrelude loaded runStartupSweep)` on `PersistFilling`.
[ ] `createWithLiveSave` passes `(liveStartupSweep liveSaveDataDir connectionString)` as `runStartupSweep` into `createLoaded`.
[ ] `createForTest` / `createForTestWithDependencies` wrap the test sweep with `wrapFakeSweep` before `createLoaded`.
[ ] `startupPrelude` calls `runStartupSweep loaded.state.Value.graph` inside `try/with`, then `match`es `Ok maintenanceResult` or `Error error`.
[ ] On `Ok`, `startupPrelude` calls `applyMaintenance loaded maintenanceResult`; on `Ok ()` it calls `loaded.ready.TrySetResult()`; on `Error error` it sets `loaded.startupError` and returns `Error error`.
[ ] On sweep `Error error`, `startupPrelude` sets `loaded.startupError` and returns `Error error` without calling `TrySetResult`.
[ ] `applyMaintenance` calls `readProjection loaded` (`Database.tryLoadGraphFromProjection`) when `result.requiresReload` or when `liveDb` is true; `Error e` flows through `projectionFailed e`.
[ ] `liveStartupSweep` calls `DatabaseProjection.startupSweepPatch |> maintenanceCommand |> executeMaintenance connectionString` synchronously; `Error e` becomes `Error $"Startup projection sweep failed: {e}"`; `Ok r` runs `eprintfn` and `ErrorLog.appendProjectionRepair` then `Ok r`; outer `with ex` becomes `Error $"Startup projection sweep failed: {ex.Message}"`.
[ ] `CoreMailboxLoop.startWithPrelude` runs `until` on a background task; `Ok ()` enters normal `pump`; `Error error` enters `failedLoop` and rejects mutations with the same error string via `failedPersist`.
[ ] `resolveDbConnection` in File mode with a non-empty DB calls `validateAmbNetworkAgainstDb connStr dataDir`.
[ ] `validateAmbNetworkAgainstDb` loads file state via `DocumentLoader.tryLoadState`, DB state via `loadPersistedDbState` (`Database.loadPersistedStateFor connStr (Some dataDir)`), compares with `documentStatesMatch`, optionally `Database.rebuildFromDocumentFiles`, reloads DB, then `statusFromMatches matchesBefore matchesAfter`.
[ ] `documentStatesMatch` returns `false` when normalized outlines differ or when `eventId` differs; outline inequality triggers `eprintfn` before returning `false`.
[ ] [RouteRegistration.registerPersistenceAndRoutes](../issues/09-error-log-remaining-uses.md) is out of this round.

### `DbAgent.startupPrelude` and `liveStartupSweep` control flow (current)

[ ] File `src/Server/Core/DbAgent.fs`, functions `startupPrelude`, `liveStartupSweep`, `applyMaintenance`, `projectionFailed`, `readProjection`.
[ ] `startupPrelude` body:

```fsharp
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
            loaded.startupError.Value <- Some error
            return Error error
    | Error error ->
        loaded.startupError.Value <- Some error
        return Error error
}
```

[ ] `applyMaintenance` post-sweep reload paths return `projectionFailed e` where `projectionFailed e = Error $"Startup projection sweep failed: {e}"` when `readProjection` fails.
[ ] `liveStartupSweep` body:

```fsharp
let private liveStartupSweep (dataDir: string option) (connectionString: string) (_: Graph) =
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
                facts.affectedNodeIds |> List.map string |> String.concat ", "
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
```

[ ] Failure paths (`sweep` `Error`, sweep exception, `applyMaintenance` `Error`) set `startupError` and do not write `errors.log` today.
[ ] Success repair path already writes kind `PROJECTION-REPAIR` and keeps the same `eprintfn` line.

### `DatabaseSetup.validateAmbNetworkAgainstDb` (current)

[ ] File `src/Server/DatabaseSetup.fs`, function `validateAmbNetworkAgainstDb`:

```fsharp
let private validateAmbNetworkAgainstDb (connStr: string) (dataDir: string) : DbStatus =
    let fileState =
        match DocumentLoader.tryLoadState dataDir with
        | Microsoft.FSharp.Core.Ok state -> state
        | Microsoft.FSharp.Core.Error msg -> failwith msg

    let dbState = loadPersistedDbState connStr dataDir
    let matchesBefore = documentStatesMatch fileState dbState

    if not matchesBefore then
        Database.rebuildFromDocumentFiles connStr fileState
        |> Async.AwaitTask
        |> Async.RunSynchronously

    let dbAfter = loadPersistedDbState connStr dataDir
    let matchesAfter = documentStatesMatch fileState dbAfter
    statusFromMatches matchesBefore matchesAfter
```

[ ] Mismatch condition: `documentStatesMatch` is false for outline or revision; `validateAmbNetworkAgainstDb` yields `DbStatus.Mismatch1` when rebuild fixes alignment, `DbStatus.Mismatch2` when rebuild does not.
[ ] `documentStatesMatch` `eprintfn` on outline inequality (must stay on stderr): `Gambol: outline mismatch detail:…`, `Gambol: wrote raw outlines to …`.
[ ] No `errors.log` append on the mismatch path today; `loadPersistedDbState` may already emit kind `LOAD-FALLBACK` via `Database.logLoadFallback` when projection load fails (separate from outline mismatch).

### `ErrorLog` shape (current helpers)

[ ] Module `ErrorLog` in `src/Server/ErrorLog.fs` uses private `writeGate` object, `oneLine` escapes newlines, `appendLine` opens with `FileMode.Append` and `FileShare.Read`.
[ ] `append dataDir kind detail` always writes under `logPath dataDir`; never throws (`tryAppendLine`).
[ ] `appendForDataDir (dataDir: string option) kind detail` calls `append` only when `dataDir` is `Some dir`; `None` is a no-op.
[ ] `appendProjectionRepair dataDir message` → `appendForDataDir dataDir "PROJECTION-REPAIR" message`.
[ ] `appendDbConnectionFallback dataDir message` → `appendForDataDir dataDir "DB-CONNECTION-FALLBACK" message`.
[ ] `Database.logLoadFallback` in `src/Server/Database.fs` uses `ErrorLog.append dir "LOAD-FALLBACK" reason` when `dataDir` is `Some dir`.
[ ] `DbAgentStartupLog.writeSpan` uses `ErrorLog.appendForDataDir` with kinds `EVENT-DECODE-DROP` and `RECOVER-INVALID` in `src/Server/Core/DbAgentStartupLog.fs`.

### `dataDir` at the two call sites

[ ] `startupPrelude` / `liveStartupSweep` receive `loaded.liveSaveDataDir` or the partial application from `createWithLiveSave`: `Some dataDir` for `createWithDataDir`, `None` for `create`.
[ ] `validateAmbNetworkAgainstDb` always receives concrete `dataDir: string` from `resolveDbConnection`; `appendDbConnectionFallback` on connection failure uses `Some dataDir` in the same function.
[ ] `None` live save directory: `appendForDataDir` skips the file; stderr-only behavior remains for `logUnhandledException` when no directory.

### Existing tests

[ ] ``append writes one timestamped line`` in `tests/Server.Tests/ErrorLogTests.fs` checks `ErrorLog.append` format and timestamp.
[ ] ``appendProjectionRepair writes the projection repair message`` in `ErrorLogTests.fs` checks kind `PROJECTION-REPAIR`.
[ ] ``appendDbConnectionFallback writes the fallback message`` in `ErrorLogTests.fs` checks kind `DB-CONNECTION-FALLBACK`.
[ ] ``a None data directory is a no-op, not an exception`` in `ErrorLogTests.fs` checks projection-repair and DB-fallback helpers with `None`.
[ ] ``DbAgent startup sweep repair logs a PROJECTION-REPAIR entry`` in `tests/Server.Tests/DbAgentTests.fs` uses `createWithDataDir`, orphan projection, `readErrorsLog`, asserts repair counts.
[ ] ``DbAgent startup sweep failure preserves reads and fails mutations closed`` in `DbAgentTests.fs` uses `createForTest` with sweep `Error`; asserts `isReady` false and mutation error text; does not read `errors.log`.
[ ] ``DbAgent missing ROOT fails closed while reads stay available`` in `DbAgentTests.fs` uses `create` without dataDir; post-sweep `readProjection` failure; asserts mutation contains `Startup projection sweep failed`; does not read `errors.log`.
[ ] ``loadPersistedState logs the fallback reason`` and ``startup logs LOAD-FALLBACK and replays events after zero`` in `DbAgentTests.fs` use `File.ReadAllText(ErrorLog.logPath dataDir)` for kind `LOAD-FALLBACK`.
[ ] ``DbAgent logs an EventLogFile.decodeEvent drop`` and related tests in `tests/Server.Tests/DbAgentStartupLogTests.fs` use `readErrorsLog` after `createWithDataDir`.
[ ] ``resolveDbConnection logs a file-store fallback when the DB connection fails`` in `tests/Server.Tests/DatabaseSetupTests.fs` uses `File.ReadAllText(ErrorLog.logPath dataDir)` for `DB-CONNECTION-FALLBACK`.
[ ] ``resolveDbConnection file mode divergent amb rebuild returns Mismatch1`` in `tests/Server.Tests/DocumentLoaderTests.fs` forces outline mismatch and asserts `DbStatus.Mismatch1` only; does not read `errors.log`.
[ ] ``statusFromMatches returns Mismatch1 when rebuild fixes mismatch`` and ``statusFromMatches returns Mismatch2 when rebuild does not fix mismatch`` in `DatabaseSetupTests.fs` unit-test status mapping only.

### Copy-from

[ ] `ErrorLog.appendProjectionRepair` in `src/Server/ErrorLog.fs` — same `dataDir` option handling and kind string pattern for a new startup-sweep-failure helper.
[ ] `ErrorLog.appendDbConnectionFallback` in `src/Server/ErrorLog.fs` — same option `dataDir` pattern for a new outline-mismatch helper.
[ ] `Database.logLoadFallback` in `src/Server/Database.fs` — `Some dir` only, fixed kind string, detail is the human message.
[ ] `DbAgentStartupLog.writeSpan` in `src/Server/Core/DbAgentStartupLog.fs` — routes through `ErrorLog.appendForDataDir` with a stable kind.

### Test fixture patterns (copy)

[ ] `newTempDir ()` from `TestBackend` creates `gambol-test-{guid}` under temp.
[ ] `readErrorsLog dataDir` opens `ErrorLog.logPath dataDir` with `FileShare.ReadWrite` while the writer may hold the file.
[ ] `DbAgentStartupLogTests` and repair test: `requireDbConnStr`, `resetTestDatabase`, `newTempDir`, `DbAgent.createWithDataDir connStr dataDir`, `readErrorsLog dataDir` in `try/finally` with `(DbAgent.persist agent).dispose ()`.
[ ] Sweep failure test pattern: `DbAgent.createForTest` or `createForTestWithDependencies` with `(Some dataDir)` and `fun _ -> Error "Startup projection sweep failed: …"`; wait with `Task.Delay` or `waitUntil` on `CoreMailboxApi.isReady`.
[ ] Mismatch integration pattern from `DocumentLoaderTests`: seed DB with `Database.rebuildFromDocumentFiles`, write different outline to disk with `writeAmbFiles`, call `DatabaseSetup.resolveDbConnection PersistenceMode.File connStr dataDir`, assert `DbStatus`.
[ ] Direct API tests for `ErrorLog` helpers use `File.ReadAllText(ErrorLog.logPath dataDir)` immediately after append.

### Public seams for tests (behavior unchanged)

[ ] Read `errors.log` via `readErrorsLog` or `File.ReadAllText(ErrorLog.logPath dataDir)` without changing fallback, decode-drop, recover-invalid, or `EventLog.recover` behavior.
[ ] Inject sweep failure via `DbAgent.createForTestWithDependencies` fake `runStartupSweep` (maps through `wrapFakeSweep` to `ProjectionMaintenanceResult`).
[ ] Force live post-sweep reload failure via bad projection rows plus `DbAgent.createWithDataDir` (same seam as ``DbAgent missing ROOT fails closed while reads stay available``).
[ ] Force file/DB outline mismatch via `DatabaseSetup.resolveDbConnection` File mode (same seam as `DocumentLoaderTests`).
[ ] Assert mailbox readiness with `CoreMailboxApi.isReady` and mutation rejection text (existing failure tests); logging is additive.

### Proposed test names (spec)

[ ] ``DbAgent startup sweep failure appends the failure reason to errors.log``
[ ] ``DbAgent post-sweep projection reload failure appends the failure reason to errors.log``
[ ] ``resolveDbConnection file mode outline mismatch appends an outline mismatch entry to errors.log``
[ ] ``resolveDbConnection file mode persistent outline mismatch appends Mismatch2 detail to errors.log`` (optional fourth test if Mismatch1 alone is enough for one focused test, prefer one test per Done checkbox for this slice: one sweep-failure test, one mismatch test).

### Source and test files for this slice (limits)

[ ] Source files (≤ 8): `src/Server/ErrorLog.fs`, `src/Server/Core/DbAgent.fs`, `src/Server/DatabaseSetup.fs` (3 files; room for `src/Server/Database.fs` only if mismatch logging must not double-call `LOAD-FALLBACK`).
[ ] Test files (≤ 4): `tests/Server.Tests/DbAgentTests.fs` or `DbAgentStartupLogTests.fs` (startup sweep failure log), `tests/Server.Tests/DatabaseSetupTests.fs` or `DocumentLoaderTests.fs` (outline mismatch log), optionally extend `ErrorLogTests.fs` for a new helper kind string.
[ ] [RouteRegistration.registerPersistenceAndRoutes](../issues/09-error-log-remaining-uses.md) stays unchecked and out of this round.

### Already logged (avoid double-log)

[ ] Successful startup sweep repair: `eprintfn` plus `ErrorLog.appendProjectionRepair` with kind `PROJECTION-REPAIR` in `liveStartupSweep`.
[ ] `LOAD-FALLBACK` during `loadPersistedDbState` inside `validateAmbNetworkAgainstDb` when DB projection load fails (via `Database.loadPersistedStateFor`).
[ ] `DB-CONNECTION-FALLBACK` on `resolveDbConnection` `catch` (different path from mismatch status).
[ ] `EVENT-DECODE-DROP` and `RECOVER-INVALID` during `loadReconciled` / `reloadRecovered` at DbAgent startup (not part of this slice’s new behavior).

### implement

[ ] Ticket Done claims a startup sweep failure in `startupPrelude` writes `errors.log`; code sets `startupError` and returns `Error` with message prefix `Startup projection sweep failed:` and writes no `ErrorLog` entry on failure branches.
[ ] Ticket Done claims a file/DB outline mismatch in `validateAmbNetworkAgainstDb` writes `errors.log`; code returns `Mismatch1` or `Mismatch2` with no dedicated `ErrorLog` entry (only `documentStatesMatch` `eprintfn` on stderr for outline diffs).
[ ] Ticket Done claims existing `eprintfn` on these paths stay on stderr; the repair success line in `liveStartupSweep` and the outline detail lines in `documentStatesMatch` must remain; sweep failure branches today have no `eprintfn` to preserve.
[ ] New startup-sweep-failure test: use `createForTestWithDependencies` with `Some dataDir` and sweep `Error`, or `createWithDataDir` with a broken projection after sweep; call `readErrorsLog dataDir`; assert one new kind line contains the same failure string mutations see (`Startup projection sweep failed:`).
[ ] New outline-mismatch test: follow `DocumentLoaderTests` ``resolveDbConnection file mode divergent amb rebuild returns Mismatch1`` setup; after `resolveDbConnection`, `readErrorsLog dataDir` (or `File.ReadAllText` on `logPath`); assert a new kind line records mismatch (and does not duplicate `LOAD-FALLBACK` unless projection load also failed).