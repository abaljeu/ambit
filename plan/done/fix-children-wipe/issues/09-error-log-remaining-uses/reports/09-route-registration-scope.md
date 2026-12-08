# [09 — Error log remaining uses](../../09-error-log-remaining-uses.md) — route registration scope

Mode: implement. Slice: the open Done item **An unhandled exception in RouteRegistration.registerPersistenceAndRoutes writes an entry in errors.log**, including a `DocumentLoader.loadState` failure inside `FileAgent.create`. Earlier Done items (LOAD-FALLBACK, EVENT-DECODE-DROP, RECOVER-INVALID, STARTUP-SWEEP-FAILURE, OUTLINE-MISMATCH) stay implemented; this report names them only.

Stop lines from the ticket stay:

- The `Database.loadPersistedState` fallback, the `DbAgent.loadReconciled` drop, and `EventLog.recover` on `ApplyResult.Invalid` stay as they are.
- The existing `eprintfn` lines stay on stderr.
- `errors.log` keeps every entry in the one append-only file.

## Size limit

[ ] At most 8 source files and 4 tests for this round. Named smallest set: `src/Server/ErrorLog.fs`, `src/Server/RouteRegistration.fs`, `tests/Server.Tests/RouteRegistrationLogTests.fs` (new), `tests/Server.Tests/Gambol.Server.Tests.fsproj`.

## Signatures

[ ] `ErrorLog.append` — `string -> string -> string -> unit` in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.appendForDataDir` — `string option -> string -> string -> unit` (internal) in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.logPath` — `string -> string` in `src/Server/ErrorLog.fs`.
[ ] New `ErrorLog.appendRouteRegistrationFailure` — `string -> string -> unit` in `src/Server/ErrorLog.fs` (recommended name; kind `ROUTE-REGISTRATION-FAILURE`).
[ ] `RouteRegistration.registerPersistenceAndRoutes` — `AmbitApp -> AmbitApp` in `src/Server/RouteRegistration.fs`.
[ ] `RouteRegistration.registerStartupError` — `AmbitApp -> string -> unit` (private) in `src/Server/RouteRegistration.fs`.
[ ] `RouteRegistration.createPersistenceContext` — `AmbitApp -> PersistenceContext` (private) in `src/Server/RouteRegistration.fs`.
[ ] `AmbitApp.CreateBoot` — `AmbitApp -> CoreBoot` (member) in `src/Server/RouteRegistration.fs`.
[ ] `AmbitApp.DataDirResult` — `Result<string, exn>`; `AmbitApp.DataDir` — `string` (empty when `Error`) in `src/Server/AmbitApp.fs`.
[ ] `ParseThread.bootCore` — `CoreBoot -> CoreRuntime` in `src/Server/ParseThread.fs`.
[ ] `CoreRuntime.createPublishing` — `CoreBoot -> (NodeId -> unit) -> CoreRuntime * (NodeId -> unit)` (internal) in `src/Server/Core/CoreRuntime.fs`.
[ ] `CoreRuntime.startHost` — `CoreBoot -> CoreActorPool -> CoreCredentials -> (NodeId -> unit) -> MailboxHost * (NodeId -> unit)` (private) in `src/Server/Core/CoreRuntime.fs`.
[ ] `FileAgent.create` — `string -> FileAgent` in `src/Server/Core/FileAgent.fs`.
[ ] `FileAgent.loadOrFail` — `string -> GraphAtEvent` (private) in `src/Server/Core/FileAgent.fs`.
[ ] `DocumentLoader.tryLoadState` — `string -> Result<GraphAtEvent, string>` in `src/Server/DocumentLoader.fs`.
[ ] `DocumentLoader.loadState` — `string -> GraphAtEvent` in `src/Server/DocumentLoader.fs` (`failwith` on `Error`).
[ ] `DatabaseSetup.resolveDbConnection` — `PersistenceMode -> string -> string -> DbStatus` in `src/Server/DatabaseSetup.fs`.
[ ] `TestBackend.readErrorsLog` — `string -> string` in `tests/Server.Tests/TestBackend.fs`.
[ ] `TestBackend.newTempDir` — `unit -> string` in `tests/Server.Tests/TestBackend.fs`.

## Match sites

[ ] `Main.configureApplication` in `src/Server/Server.fs` calls `RouteRegistration.registerPersistenceAndRoutes ambit` after `AmbitApp.create`; it does not catch exceptions from that call today.
[ ] `registerPersistenceAndRoutes` matches `this.DataDirResult`: `Error ex` calls `registerStartupError this (ex.ToString())` and returns `this` with no `errors.log` write (no known data directory).
[ ] `registerPersistenceAndRoutes` on `Ok _` runs `createPersistenceContext this` then route registration with no `try/with`; an exception propagates out of `registerPersistenceAndRoutes`.
[ ] `createPersistenceContext` calls `this.CreateBoot ()` then `ParseThread.bootCore boot` and returns a `PersistenceContext` record.
[ ] `AmbitApp.CreateBoot` sets `DbStatus` from `DatabaseSetup.resolveDbConnection DatabaseSetup.PersistenceMode.Db dbConnString dataDir` where `dataDir` is `this.DataDir` and `dbConnString` comes from config `DB_CONNECTION_STRING`.
[ ] `ParseThread.bootCore` calls `CoreRuntime.createPublishing coreBoot rawPush`, which calls `startHost` before returning `CoreRuntime`.
[ ] `CoreRuntime.startHost` on `DatabaseSetup.DbStatus.Ok` uses `DbAgent.createWithDataDir boot.DbConnectionString boot.DataDir`; on any other `DbStatus` uses `FileAgent.persist (FileAgent.create boot.DataDir)`.
[ ] `FileAgent.create` calls `createWithDependencies` which calls `loadOrFail dataDir` before opening the event stream.
[ ] `FileAgent.loadOrFail` matches `DocumentLoader.tryLoadState dataDir`: `Ok state` returns `state`; `Error msg` calls `failwith msg` (same failure semantics as `DocumentLoader.loadState`).
[ ] `DocumentLoader.tryLoadState` chains `DocumentPersistChange.readAllDocuments dataDir` into `stateFromGraph`.
[ ] On `CreateBoot`, `DatabaseSetup.resolveDbConnection` may call `eprintfn` on DB connection fallback and `documentStatesMatch` may call `eprintfn` on outline mismatch; those lines are unchanged by prior slices and stay on stderr during boot when they fire.

## Existing tests

[ ] ``resolveDbConnection logs a file-store fallback when the DB connection fails`` in `tests/Server.Tests/DatabaseSetupTests.fs` — `ErrorLog.logPath` and `DB-CONNECTION-FALLBACK` during `resolveDbConnection`, not `registerPersistenceAndRoutes`.
[ ] ``DbAgent startup sweep failure appends the failure reason to errors.log`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` — `readErrorsLog`, kind `STARTUP-SWEEP-FAILURE`, via `DbAgent.createForTestWithDependencies` and `CoreDoor.postEvents`.
[ ] ``resolveDbConnection logs an outline mismatch`` in `tests/Server.Tests/DocumentLoaderTests.fs` — kind `OUTLINE-MISMATCH` from validate path (per `09-build.md`), not route registration.
[ ] ``appendDbConnectionFallback writes the fallback message`` and related facts in `tests/Server.Tests/ErrorLogTests.fs` — direct `ErrorLog` helpers only.
[ ] `FileAgent.create` / `FileAgent.createWithDependencies` appear in many mailbox tests (for example `tests/Server.Tests/FileAgentFailureTests.fs`); none call `registerPersistenceAndRoutes` or assert `errors.log` on startup throw.
[ ] ``save preparation holds admission until the handoff finishes`` in `tests/Server.Tests/SessionTests.fs` calls `RouteRegistration.postSaveRequest` with `devPersistence`; it does not exercise `registerPersistenceAndRoutes`.

## Copy-from

[ ] `DbAgent.recordStartupSweepFailure` in `src/Server/Core/DbAgent.fs` calls `ErrorLog.appendStartupSweepFailure loaded.liveSaveDataDir error` then stores the same string for the mutation seam.
[ ] `ErrorLog.appendStartupSweepFailure` in `src/Server/ErrorLog.fs` delegates to `appendForDataDir` with a fixed kind string.
[ ] `DatabaseSetup.resolveDbConnection` `with ex` in `src/Server/DatabaseSetup.fs` keeps `eprintfn "%s" message` on stderr and calls `ErrorLog.appendDbConnectionFallback (Some dataDir) message` with the same message text.
[ ] `registerPersistenceAndRoutes` `DataDirResult` `Error ex` branch already calls `registerStartupError this (ex.ToString())`; the `Ok _` failure path should reuse `registerStartupError` with `ex.ToString()` after logging so the host still serves the HTML startup error page.

## implement

[ ] **Ticket:** An unhandled exception in `RouteRegistration.registerPersistenceAndRoutes` writes an entry in `errors.log`. **Code:** the `Ok _` body has no `try/with` and no `ErrorLog` call; `FileAgent.loadOrFail` still `failwith`s on `DocumentLoader.tryLoadState` `Error`, which escapes `registerPersistenceAndRoutes`. **Change:** wrap the `Ok _` composition (from `createPersistenceContext` through route registration) in `try/with`; on `ex`, call `ErrorLog.appendRouteRegistrationFailure this.DataDir (ex.ToString())`, then `registerStartupError this (ex.ToString())`, then return `this`.
[ ] **Ticket:** Including `DocumentLoader.loadState` failure inside `FileAgent.create`. **Code:** `FileAgent.create` → `loadOrFail` → `failwith msg` when `tryLoadState` returns `Error`; this runs when `CoreRuntime.startHost` chose the file agent (`DbStatus` not `Ok`). **Change:** no `FileAgent` edit required if the outer `try/with` in `registerPersistenceAndRoutes` catches the propagated exception and logs with `this.DataDir`.
[ ] **Ticket:** The existing `eprintfn` lines on these paths still go to stderr. **Code:** `registerPersistenceAndRoutes`, `createPersistenceContext`, `ParseThread.bootCore`, `CoreRuntime.startHost`, `FileAgent.loadOrFail`, and `DocumentLoader` have no `eprintfn` on the exception path; `CreateBoot` may still invoke `DatabaseSetup.resolveDbConnection` and `documentStatesMatch` `eprintfn` before `FileAgent.create`. **Change:** add only `ErrorLog.append`; leave all existing `eprintfn` call sites as they are (do not redirect stderr into `errors.log` for those lines).
[ ] **Ticket:** One focused test covers this entry. **Code:** no test asserts a `ROUTE-REGISTRATION-FAILURE` (or equivalent) line from `registerPersistenceAndRoutes`. **New test:** ``registerPersistenceAndRoutes appends route registration failure when file-agent startup throws`` in `tests/Server.Tests/RouteRegistrationLogTests.fs` — build a minimal `AmbitApp` with `DataDirResult = Ok dataDir`, empty `DB_CONNECTION_STRING` in config so `CreateBoot` yields `DbStatus.Absent` and `FileAgent.create` runs; place a corrupt root `.amb` (or other layout that makes `DocumentLoader.tryLoadState` return `Error`); call the public `RouteRegistration.registerPersistenceAndRoutes`; read `TestBackend.readErrorsLog dataDir`; assert exactly one line containing kind `ROUTE-REGISTRATION-FAILURE` and the load error text; optionally assert a fallback request returns HTTP 500 HTML from `registerStartupError`. **Public seams:** `RouteRegistration.registerPersistenceAndRoutes`, `ErrorLog.logPath`, `TestBackend.readErrorsLog`, and `DocumentLoader.tryLoadState` (fixture setup only).
[ ] **Recommended kind string:** `ROUTE-REGISTRATION-FAILURE` (same hyphenated ALL CAPS pattern as `STARTUP-SWEEP-FAILURE` and `OUTLINE-MISMATCH`).
[ ] **Detail text:** `ex.ToString()` on the caught exception, matching the existing `registerStartupError` message for `DataDirResult` `Error`.