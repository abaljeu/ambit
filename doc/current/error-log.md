# Error log

Category: Capability

See Also:

- [Persistence model](persistence-model.md)
- [Db agent](db-agents.md)
- [Mailbox](mailbox.md)
- [Server](server.md)

The Server appends timestamped lines to `<dataDir>/SYSTEM/errors.log`.

## Sources

[x] Writer: [Error log](src/Server/ErrorLog.fs).
[x] `SYSTEM` folder: [Bookkeeping](src/Server/Bookkeeping.fs) `systemDir`.
[x] `LOAD-FALLBACK`: [Database](src/Server/Database.fs) `logLoadFallback`.
[x] `EVENT-DECODE-DROP` and `RECOVER-INVALID`: [Db agent startup log](src/Server/Core/DbAgentStartupLog.fs).
[x] `PROJECTION-REPAIR` and `STARTUP-SWEEP-FAILURE`: [Db agent](src/Server/Core/DbAgent.fs).
[x] `FILE-STEP`: `DbAgent.logUnhandledException` and [File agent](src/Server/Core/FileAgent.fs) `createWithDependencies`, when [Core mailbox loop](src/Server/Core/CoreMailboxLoop.fs) `logFileStepError` reports operation `file step`.
[x] `PROJECTION-WRITE`: [Db agent post](src/Server/Core/DbAgentPost.fs) `writeQueuedProjection`.
[x] `DB-CONNECTION-FALLBACK` and `OUTLINE-MISMATCH`: [Database setup](src/Server/DatabaseSetup.fs).
[x] `ROUTE-REGISTRATION-FAILURE`: [Route registration](src/Server/RouteRegistration.fs).
[x] `START`: [Server](src/Server/Server.fs) `Main.configureApplication` and [Build info](src/Server/BuildInfo.fs) `programVersion`.

## File

[x] Path: `<dataDir>/SYSTEM/errors.log`.
[x] The file stays across process starts.
[x] `ErrorLog.append` writes one line. A write error ends the call.
[x] `ErrorLog.appendForDataDir` writes when the data directory is known.
[x] The open mode is `FileMode.Append`, `FileAccess.Write`, and `FileShare.Read`.
[x] A line is the UTC timestamp in round-trip form `o`, the kind, and the detail.
[x] A newline in the detail is stored as `\n`.

## Entries

[x] `PROJECTION-REPAIR`: `DbAgent.liveStartupSweep` writes the repair counts and the affected ids after a sweep that returns those counts.
[x] `FILE-STEP`: the detail is the file-step Error.
[x] `PROJECTION-WRITE`: the detail is the projection Error string, when the data directory is known.
[x] `DB-CONNECTION-FALLBACK`: `DatabaseSetup.resolveDbConnection` writes `Gambol: DB connection failed - falling back to file store.` plus the exception message.
[x] `LOAD-FALLBACK`: `Database.logLoadFallback` writes the `Error` reason from `Database.tryLoadGraphFromProjection` when the data directory is known.
[x] On that `Error`, `Database.loadPersistedStateFor` returns a `GraphAtEvent` whose graph is `Graph.create ()` and whose event id is `EventId.zero`.
[x] `EVENT-DECODE-DROP`: one line per `DbAgentHistory.decodeRows` pass that drops a row.
[x] That detail holds `count`, `firstEventId`, `lastEventId`, and the first decode error.
[x] `RECOVER-INVALID`: one line per `DbAgentStartupLog.recoverLogging` pass that sees an invalid event.
[x] That detail holds `count`, `firstEventId`, `lastEventId`, and the first invalid reason.
[x] `EventLog.recoverOnInvalid` advances past that event.
[x] `STARTUP-SWEEP-FAILURE`: `DbAgent.recordStartupSweepFailure` writes the error string and stores that string on `startupError`.
[x] `DbAgent.startupPrelude` calls that function for a sweep `Error`, a sweep exception, and an `applyMaintenance` `Error`.
[x] The error string starts with `Startup projection sweep failed:`.
[x] `OUTLINE-MISMATCH`: `DatabaseSetup.logOutlineMismatch` writes the pre-rebuild difference when `DatabaseSetup.validateAmbNetworkAgainstDb` finds one.
[x] The line includes `file/DB outline mismatch`, the `DbStatus` word, and the difference.
[x] An outline difference uses `Snapshot.describeOutlineMismatch`.
[x] A revision-only difference names the file event id and the database event id.
[x] `ROUTE-REGISTRATION-FAILURE`: `RouteRegistration.recordRouteRegistrationFailure` writes `ex.ToString()`.
[x] The `Ok` arm of `RouteRegistration.registerPersistenceAndRoutes` calls that function when composition throws.
[x] `registerStartupError` receives that same string.
[x] `START`: one line when the data directory resolves, and the detail is `BuildInfo.programVersion`.
[x] `BuildInfo.programVersion` is the `AssemblyInformationalVersionAttribute` text, or `dev` when that text is blank.
[x] [Server project](src/Server/Gambol.Server.fsproj) sets `InformationalVersion` to `dev` and `IncludeSourceRevisionInInformationalVersion` to `false`.
[x] Published program version: [Deploy](scripts/_deploy.sh) passes `-p:InformationalVersion` set to `git rev-parse HEAD`.

## Stderr

[x] `DbAgent.liveStartupSweep` prints the projection-repair line with `eprintfn`.
[x] `DbAgentPost.persistGraphProjection` prints a projection failure with `eprintfn`.
[x] `DatabaseSetup.resolveDbConnection` prints the file-store fallback line with `eprintfn`.
[x] `DatabaseSetup.writeOutlineMismatchStderr` prints an outline difference with `eprintfn`.
[x] That function writes `gambol-outline-left.txt` and `gambol-outline-right.txt` under the process temp path.
