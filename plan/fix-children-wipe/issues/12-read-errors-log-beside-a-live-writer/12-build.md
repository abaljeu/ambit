# 12 — Read errors.log beside a live writer build

Ticket: [12 — Read errors.log beside a live writer](../12-read-errors-log-beside-a-live-writer.md)

Check: pass

## Helper

`readErrorsLog` in `tests/Server.Tests/TestBackend.fs` opens `ErrorLog.logPath` with `FileMode.Open`, `FileAccess.Read`, and `FileShare.ReadWrite`, then reads the stream to the end.

`ErrorLog.appendLine` in `src/Server/ErrorLog.fs` opens with `FileShare.Read`.

## Tests

These tests call `readErrorsLog` while the agent is running.

- ``DbAgent startup sweep repair logs a PROJECTION-REPAIR entry`` in `tests/Server.Tests/DbAgentTests.fs`
- ``startup logs LOAD-FALLBACK and replays events after zero`` in `tests/Server.Tests/DbAgentTests.fs`
- ``DbAgent logs an EventLogFile.decodeEvent drop`` in `tests/Server.Tests/DbAgentStartupLogTests.fs`
- ``DbAgent logs one summary for many EventLogFile.decodeEvent drops`` in `tests/Server.Tests/DbAgentStartupLogTests.fs`
- ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` in `tests/Server.Tests/DbAgentStartupLogTests.fs`

`loadPersistedState logs the fallback reason` in `tests/Server.Tests/DbAgentTests.fs` calls `File.ReadAllText`.

## Size

[Size limit](plan/context/size-limit.md) allows 4 tests. This ticket names 5 tests. Alan, 2026-12-06, said start this ticket.

## Check

`scripts/agent-test.sh --filter` for the five named tests passed 5, failed 0, skipped 0.

`scripts/agent-test.sh` with no arguments passed 25, failed 0, skipped 0.

`scripts/agent-test.sh --full` passed. Server passed 803, failed 0, skipped 1. Shared passed 1948, failed 0, skipped 4.
