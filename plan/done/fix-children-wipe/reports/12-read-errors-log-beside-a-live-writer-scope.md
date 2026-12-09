# [12 — Read errors.log beside a live writer](../issues/12-read-errors-log-beside-a-live-writer.md) — implement scope

### Signatures

[ ] `ErrorLog.logPath` in `src/Server/ErrorLog.fs` has type `string -> string`.
[ ] `ErrorLog.append` in `src/Server/ErrorLog.fs` has type `string -> string -> string -> unit`.
[ ] `ErrorLog.appendProjectionRepair` in `src/Server/ErrorLog.fs` has type `string option -> string -> unit`.
[ ] `ErrorLog.appendDbConnectionFallback` in `src/Server/ErrorLog.fs` has type `string option -> string -> unit`.
[ ] `ErrorLog.appendLine` in `src/Server/ErrorLog.fs` is `private` and opens `FileStream` with `FileMode.Append`, `FileAccess.Write`, and `FileShare.Read`.
[ ] `DbAgent.createWithDataDir` in `src/Server/Core/DbAgent.fs` has type `string -> string -> DbAgent`.
[ ] `readFileShared` in `tests/Server.Tests/StateEndpointTests.fs` is `private` and has type `string -> string`.
[ ] `EventLogFile.openStream` in `src/Server/EventLogFile.fs` has type `string -> FileStream` and uses `FileShare.ReadWrite`.
[ ] `Gambol.Server.Tests.TestBackend` in `tests/Server.Tests/TestBackend.fs` has no shared helper that reads `ErrorLog.logPath` on this tree.
[ ] The ticket helper slot is a new function in `Gambol.Server.Tests.TestBackend` that takes `dataDir: string`, opens `ErrorLog.logPath dataDir` with `FileMode.Open`, `FileAccess.Read`, and `FileShare.ReadWrite`, and returns the full text.

### Match sites

[ ] `ErrorLog.append` in `src/Server/ErrorLog.fs` calls `tryAppendLine` on `logPath dataDir`.
[ ] `ErrorLog.appendProjectionRepair` and `ErrorLog.appendDbConnectionFallback` in `src/Server/ErrorLog.fs` call `appendForDataDir`.
[ ] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` calls `ErrorLog.appendProjectionRepair` after a successful startup sweep.
[ ] `DbAgentStartupLog.writeDecodeDrops` in `src/Server/Core/DbAgentStartupLog.fs` calls `writeSpan` with kind `EVENT-DECODE-DROP`.
[ ] `DbAgentStartupLog.recoverLogging` in `src/Server/Core/DbAgentStartupLog.fs` calls `writeSpan` with kind `RECOVER-INVALID`.
[ ] `DbAgentHistory.decodeRows` in `src/Server/Core/DbAgentHistory.fs` calls `DbAgentStartupLog.noteStartupDrop` and `DbAgentStartupLog.writeDecodeDrops`.
[ ] `DbAgentHistory.reconcileStartup` and `DbAgentHistory.eventsFromDatabase` in `src/Server/Core/DbAgentHistory.fs` call `decodeRows`.
[ ] `Database.logLoadFallback` in `src/Server/Database.fs` calls `ErrorLog.append` with kind `LOAD-FALLBACK`.
[ ] `DatabaseSetup.resolveDbConnection` in `src/Server/DatabaseSetup.fs` calls `ErrorLog.appendDbConnectionFallback`.
[ ] No server module outside `src/Server/ErrorLog.fs` reads `ErrorLog.logPath`.
[ ] ``DbAgent startup sweep repair logs a PROJECTION-REPAIR entry`` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText(ErrorLog.logPath tempRoot)` after `DbAgent.createWithDataDir` and `CoreMailboxApi.isReady`.
[ ] ``loadPersistedState logs the fallback reason`` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText(ErrorLog.logPath dataDir)` after `Database.loadPersistedStateFor` with no `DbAgent`.
[ ] ``startup logs LOAD-FALLBACK and replays events after zero`` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText(ErrorLog.logPath dataDir)` inside `withAgent` before the agent mailbox is disposed.
[ ] ``DbAgent logs an EventLogFile.decodeEvent drop`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` calls `File.ReadAllText(ErrorLog.logPath dataDir)` in `try` while `DbAgent.createWithDataDir` is still live.
[ ] ``DbAgent logs one summary for many EventLogFile.decodeEvent drops`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` calls `File.ReadAllText(ErrorLog.logPath dataDir)` in `try` while the agent is still live.
[ ] ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` calls `File.ReadAllText(ErrorLog.logPath dataDir)` in `try` while the agent is still live.

### Existing tests

[ ] ``DbAgent startup sweep repair logs a PROJECTION-REPAIR entry`` in `tests/Server.Tests/DbAgentTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` while a `DbAgent` is still running and asserts `PROJECTION-REPAIR`, `deleted=1`, and the orphan id.
[ ] ``startup logs LOAD-FALLBACK and replays events after zero`` in `tests/Server.Tests/DbAgentTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` while a `DbAgent` is still running inside `withAgent` and asserts `LOAD-FALLBACK`.
[ ] ``DbAgent logs an EventLogFile.decodeEvent drop`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` while a `DbAgent` is still running and asserts one `EVENT-DECODE-DROP` summary.
[ ] ``DbAgent logs one summary for many EventLogFile.decodeEvent drops`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` while a `DbAgent` is still running and asserts one `EVENT-DECODE-DROP` line with `count=2`.
[ ] ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` while a `DbAgent` is still running and asserts one `RECOVER-INVALID` summary.
[ ] ``loadPersistedState logs the fallback reason`` in `tests/Server.Tests/DbAgentTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` with no `DbAgent` after `Database.loadPersistedStateFor` returns.
[ ] ``resolveDbConnection logs a file-store fallback when the DB connection fails`` in `tests/Server.Tests/DatabaseSetupTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` with no `DbAgent` after `DatabaseSetup.resolveDbConnection` returns.
[ ] ``append writes one timestamped line`` in `tests/Server.Tests/ErrorLogTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` after `ErrorLog.append` returns with no `DbAgent`.
[ ] ``append is append-only: a later call keeps the earlier line`` in `tests/Server.Tests/ErrorLogTests.fs` uses `File.ReadAllLines(ErrorLog.logPath)` after both `ErrorLog.append` calls return with no `DbAgent`.
[ ] ``append never truncates content written before this process started`` in `tests/Server.Tests/ErrorLogTests.fs` uses `File.ReadAllLines` on `ErrorLog.logPath` after `ErrorLog.append` returns with no `DbAgent`.
[ ] ``appendProjectionRepair writes the projection repair message`` in `tests/Server.Tests/ErrorLogTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` after `ErrorLog.appendProjectionRepair` returns with no `DbAgent`.
[ ] ``appendDbConnectionFallback writes the fallback message`` in `tests/Server.Tests/ErrorLogTests.fs` uses `File.ReadAllText(ErrorLog.logPath)` after `ErrorLog.appendDbConnectionFallback` returns with no `DbAgent`.
[ ] ``logPath sits at SYSTEM errors.log under the data directory`` in `tests/Server.Tests/ErrorLogTests.fs` compares `ErrorLog.logPath` and does not read the file.
[ ] ``a None data directory is a no-op, not an exception`` in `tests/Server.Tests/ErrorLogTests.fs` does not read `errors.log`.
[ ] `readFileShared` in `tests/Server.Tests/StateEndpointTests.fs` is `private` and is used by ``POST changes creates log file`` and ``Log contains valid change data after POST`` to read `EventLogFile.eventsPath`, not `ErrorLog.logPath`.

### Copy-from

[ ] `readFileShared` in `tests/Server.Tests/StateEndpointTests.fs` opens `FileMode.Open`, `FileAccess.Read`, and `FileShare.ReadWrite`, then `StreamReader.ReadToEnd()`.
[ ] `EventLogFile.openStream` in `src/Server/EventLogFile.fs` opens `gambol.events` with `FileShare.ReadWrite` for a writer that may hold the file.

### implement

[ ] [12 — Read errors.log beside a live writer](../issues/12-read-errors-log-beside-a-live-writer.md) **Blockers** still names the startup log summary file move; `src/Server/Core/DbAgentStartupLog.fs` is on this tree.
[ ] The ticket **Inputs** claim the startup log summary move is not on staging; `DbAgentStartupLog` and `DbAgentStartupLogTests` are on this tree.
[ ] The ticket **Inputs** claim the three summary tests live in `tests/Server.Tests/DbAgentTests.fs`; they live in `tests/Server.Tests/DbAgentStartupLogTests.fs`.
[ ] The ticket **Inputs** locate ``DbAgent logs an EventLogFile.decodeEvent drop``, ``DbAgent logs one summary for many EventLogFile.decodeEvent drops``, and ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` in `tests/Server.Tests/DbAgentTests.fs`; those tests are in `tests/Server.Tests/DbAgentStartupLogTests.fs`.
[ ] The ticket **Stop when** line treats three summary tests still in `DbAgentTests.fs` as proof the logger move is missing; that stop condition is false on this tree.
[ ] `Gambol.Server.Tests.TestBackend` in `tests/Server.Tests/TestBackend.fs` is opened by `open Gambol.Server.Tests.TestBackend` in `tests/Server.Tests/DbAgentTests.fs` and `tests/Server.Tests/DbAgentStartupLogTests.fs`.
[ ] The shared helper will live in module `Gambol.Server.Tests.TestBackend`; both test files already open that module.
[ ] ``DbAgent startup sweep repair logs a PROJECTION-REPAIR entry`` observes `ErrorLog.appendProjectionRepair` through public `DbAgent.createWithDataDir`, `ErrorLog.logPath`, and log text that contains `PROJECTION-REPAIR` while `CoreMailboxApi.isReady` is true.
[ ] ``DbAgent logs an EventLogFile.decodeEvent drop`` observes `DbAgentStartupLog.writeDecodeDrops` through public `DbAgent.createWithDataDir`, `ErrorLog.logPath`, and log text with one `EVENT-DECODE-DROP` summary while the agent is not disposed.
[ ] ``DbAgent logs one summary for many EventLogFile.decodeEvent drops`` observes the same startup decode-drop path through `DbAgent.createWithDataDir`, `ErrorLog.logPath`, and log text with `count=2` while the agent is not disposed.
[ ] ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` observes `DbAgentStartupLog.recoverLogging` through `DbAgent.createWithDataDir`, `ErrorLog.logPath`, and log text with one `RECOVER-INVALID` summary while the agent is not disposed.
[ ] ``startup logs LOAD-FALLBACK and replays events after zero`` observes `Database` load fallback logging through `withAgent`, `ErrorLog.logPath`, and log text with `LOAD-FALLBACK` before `withAgent` disposes the mailbox.