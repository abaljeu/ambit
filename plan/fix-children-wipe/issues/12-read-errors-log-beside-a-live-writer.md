# 12 — Read errors.log beside a live writer
**Status**: defined
One job: A test reads `<dataDir>/SYSTEM/errors.log` and gets the text while a DbAgent still has that file open for append. That read is the Windows case of the log from [07 — Persistent server error log](07-persistent-error-log.md), where `DbAgent startup sweep repair logs a PROJECTION-REPAIR entry` calls `File.ReadAllText` while the agent is still running.

Type: bug-fixing
Blockers: the move of the startup log summaries into their own logger file

## Inputs

### Working

#### Writer

[x] `ErrorLog.logPath` in `src/Server/ErrorLog.fs` returns `<dataDir>/SYSTEM/errors.log`.
[x] `ErrorLog.appendLine` in `src/Server/ErrorLog.fs` opens the file with `FileMode.Append`, `FileAccess.Write`, and `FileShare.Read`, writes one line, and disposes the stream before it returns.
[x] `ErrorLog.append`, `ErrorLog.appendProjectionRepair`, and `ErrorLog.appendDbConnectionFallback` in `src/Server/ErrorLog.fs` write through `appendLine`.
[x] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` calls `ErrorLog.appendProjectionRepair` after a successful startup sweep.
[x] `DbAgentHistory.decodeRows` in `src/Server/Core/DbAgentHistory.fs` appends kind `EVENT-DECODE-DROP` through `ErrorLog.append`.
[x] `DbAgentHistory.recoverLogging` in `src/Server/Core/DbAgentHistory.fs` appends kind `RECOVER-INVALID` through `ErrorLog.append`.
[x] `DbAgentHistory.suffixLog` in `src/Server/Core/DbAgentHistory.fs` calls `decodeRows` from `DbAgentHistory.reconcileStartup`.
[x] `DbAgentHistory.eventsFromDatabase` in `src/Server/Core/DbAgentHistory.fs` calls `decodeRows` when a live agent loads events after a cursor, so an append can run after startup.
[x] `Database.logLoadFallback` in `src/Server/Database.fs` appends kind `LOAD-FALLBACK`.
[x] `DatabaseSetup.resolveDbConnection` in `src/Server/DatabaseSetup.fs` appends kind `DB-CONNECTION-FALLBACK` when the DB connection fails.
[x] The only server use of `ErrorLog.logPath` is the write inside `ErrorLog.append`.
[x] `DbAgent` in `src/Server/Core/DbAgent.fs` calls `DbAgentHistory.reconcileStartup` and `DbAgentHistory.recoverLogging` for the startup summaries. The `EVENT-DECODE-DROP` and `RECOVER-INVALID` lines are written in `src/Server/Core/DbAgentHistory.fs`.
[x] The move of those startup log summaries into their own logger file is not on staging. The same move places these tests in their own test file.
  - `DbAgent logs an EventLogFile.decodeEvent drop`
  - `DbAgent logs one summary for many EventLogFile.decodeEvent drops`
  - `DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`
[x] On this tree those three tests are in `tests/Server.Tests/DbAgentTests.fs`.
[x] The build of this ticket starts from a staging that includes that move.
[x] The shared helper covers those three tests in their new file, and the reads that remain in `tests/Server.Tests/DbAgentTests.fs`.
  - `DbAgent startup sweep repair logs a PROJECTION-REPAIR entry`
  - `startup logs LOAD-FALLBACK and replays events after zero`

#### Reads while the agent is running

[x] `File.ReadAllText` and `File.ReadAllLines` open the path with `FileAccess.Read` and `FileShare.Read`.
[x] On Windows, that open throws `System.IO.IOException` with message `The process cannot access the file because it is being used by another process` when `ErrorLog.appendLine` holds the file.
[x] On Linux, the same read returns the text.
[x] `DbAgent startup sweep repair logs a PROJECTION-REPAIR entry` in `tests/Server.Tests/DbAgentTests.fs` calls `DbAgent.createWithDataDir`, waits until the agent is ready, then calls `File.ReadAllText` on `ErrorLog.logPath`. The agent is still running. The test asserts `PROJECTION-REPAIR`, `deleted=1`, and the orphan id.
[x] `DbAgent logs an EventLogFile.decodeEvent drop` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText` on `ErrorLog.logPath` inside `try`, while the agent is running, and disposes the agent in `finally`. The test asserts one `EVENT-DECODE-DROP` summary.
[x] `DbAgent logs one summary for many EventLogFile.decodeEvent drops` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText` on `ErrorLog.logPath` inside `try`, while the agent is running, and disposes the agent in `finally`. The test asserts one `EVENT-DECODE-DROP` line with `count=2`.
[x] `DbAgent logs an ApplyResult.Invalid skip from EventLog.recover` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText` on `ErrorLog.logPath` inside `try`, while the agent is running, and disposes the agent in `finally`. The test asserts one `RECOVER-INVALID` summary.
[x] `startup logs LOAD-FALLBACK and replays events after zero` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText` on `ErrorLog.logPath` inside `withAgent`, before `withAgent` disposes the mailbox. The test asserts `LOAD-FALLBACK`.

#### Reads after the writer returns

[x] `loadPersistedState logs the fallback reason` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText` after `Database.loadPersistedStateFor` returns. That test creates no agent.
[x] `resolveDbConnection logs a file-store fallback when the DB connection fails` in `tests/Server.Tests/DatabaseSetupTests.fs` calls `File.ReadAllText` after `DatabaseSetup.resolveDbConnection` returns. That test creates no agent.
[x] `append writes one timestamped line` in `tests/Server.Tests/ErrorLogTests.fs` calls `File.ReadAllText` after `ErrorLog.append` returns.
[x] `append is append-only: a later call keeps the earlier line` in `tests/Server.Tests/ErrorLogTests.fs` calls `File.ReadAllLines` after both `ErrorLog.append` calls return.
[x] `append never truncates content written before this process started` in `tests/Server.Tests/ErrorLogTests.fs` calls `File.ReadAllLines` after `ErrorLog.append` returns.
[x] `appendProjectionRepair writes the projection repair message` in `tests/Server.Tests/ErrorLogTests.fs` calls `File.ReadAllText` after `ErrorLog.appendProjectionRepair` returns.
[x] `appendDbConnectionFallback writes the fallback message` in `tests/Server.Tests/ErrorLogTests.fs` calls `File.ReadAllText` after `ErrorLog.appendDbConnectionFallback` returns.
[x] `logPath sits at SYSTEM errors.log under the data directory` in `tests/Server.Tests/ErrorLogTests.fs` compares `ErrorLog.logPath` and does not read the file.
[x] `a None data directory is a no-op, not an exception` in `tests/Server.Tests/ErrorLogTests.fs` calls the helpers with no data directory and does not read a file.

#### Copy-from

[x] `readFileShared` in `tests/Server.Tests/StateEndpointTests.fs` opens `FileMode.Open`, `FileAccess.Read`, and `FileShare.ReadWrite`, then reads the stream to the end.
[x] `EventLogFile.openStream` in `src/Server/EventLogFile.fs` opens `gambol.events` with `FileShare.ReadWrite`.

### Reference

[x] [Size limit](plan/context/size-limit.md) allows 8 files and 4 tests. This ticket changes 5 tests. Three of them read `errors.log` from the new summary test file. Two remain in `tests/Server.Tests/DbAgentTests.fs`. All five call one shared helper.

## Do not load

[x] `src/Server/ErrorLog.fs` stays on `FileShare.Read`.
[x] `tests/Server.Tests/ErrorLogTests.fs` stays on `File.ReadAllText` and `File.ReadAllLines`.
[x] `tests/Server.Tests/DatabaseSetupTests.fs` stays on `File.ReadAllText`.
[x] `loadPersistedState logs the fallback reason` stays on `File.ReadAllText`.
[x] A size bound or a rotation policy for `errors.log` stays out of this ticket.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] Start from a staging that includes the move of the startup log summaries into their own logger file, and the move of the three summary tests into their own test file.
3. [ ] Expand `tests/Server.Tests/TestBackend.fs` with a shared helper. `DbAgentTests` already opens that module. The new summary test file opens it too. The helper takes a data directory, opens `ErrorLog.logPath` with `FileMode.Open`, `FileAccess.Read`, and `FileShare.ReadWrite`, and returns the full text.
4. [ ] Change the three summary tests in their new file, and the two remaining reads in `tests/Server.Tests/DbAgentTests.fs`, so each calls that helper. Each test still reads while the agent is running. Each test keeps its current assertions.

## Outputs

[ ] `tests/Server.Tests/TestBackend.fs` holds the shared helper.
[ ] The new summary test file calls the helper for these tests.
  - `DbAgent logs an EventLogFile.decodeEvent drop`
  - `DbAgent logs one summary for many EventLogFile.decodeEvent drops`
  - `DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`
[ ] `tests/Server.Tests/DbAgentTests.fs` calls the helper for the two reads that remain there.
[ ] Distinct files: 1. `tests/Server.Tests/TestBackend.fs`. 2. The new summary test file. 3. `tests/Server.Tests/DbAgentTests.fs`.
[ ] The helper returns the log text when a writer holds the file with `FileAccess.Write` and `FileShare.Read`.
[ ] `DbAgent startup sweep repair logs a PROJECTION-REPAIR entry` calls the helper while the agent is running and still asserts `PROJECTION-REPAIR`, `deleted=1`, and the orphan id.
[ ] `DbAgent logs an EventLogFile.decodeEvent drop` calls the helper while the agent is running and still asserts one `EVENT-DECODE-DROP` summary.
[ ] `DbAgent logs one summary for many EventLogFile.decodeEvent drops` calls the helper while the agent is running and still asserts one `EVENT-DECODE-DROP` line with `count=2`.
[ ] `DbAgent logs an ApplyResult.Invalid skip from EventLog.recover` calls the helper while the agent is running and still asserts one `RECOVER-INVALID` summary.
[ ] `startup logs LOAD-FALLBACK and replays events after zero` calls the helper while the agent is running and still asserts `LOAD-FALLBACK`.

## Stop when

[ ] Rewrite `plan/fix-children-wipe/issues/12-read-errors-log-beside-a-live-writer/12-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the edit changes `ErrorLog.appendLine`.
[ ] Stop when the edit disposes the agent so that `File.ReadAllText` can run.
[ ] Stop when the three summary tests are still in `tests/Server.Tests/DbAgentTests.fs`. That is the sign the logger-file move is not on this staging.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``DbAgent startup sweep repair logs a PROJECTION-REPAIR entry``
  - `tests/Server.Tests`: ``DbAgent logs an EventLogFile.decodeEvent drop``
  - `tests/Server.Tests`: ``DbAgent logs one summary for many EventLogFile.decodeEvent drops``
  - `tests/Server.Tests`: ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover``
  - `tests/Server.Tests`: ``startup logs LOAD-FALLBACK and replays events after zero``
[ ] All executed tests pass.
[ ] Rewrite `plan/fix-children-wipe/issues/12-read-errors-log-beside-a-live-writer/12-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
