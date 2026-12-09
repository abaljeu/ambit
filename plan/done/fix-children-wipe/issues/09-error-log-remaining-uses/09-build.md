# 09 — Error log remaining uses build

Ticket: [09 — Error log remaining uses](../09-error-log-remaining-uses.md)

Slice: an exception while `RouteRegistration.registerPersistenceAndRoutes` composes persistence and routes.

## Entry

`ErrorLog.appendRouteRegistrationFailure` writes kind `ROUTE-REGISTRATION-FAILURE`. `RouteRegistration.recordRouteRegistrationFailure` calls it with `ex.ToString()`, then `registerStartupError` with that same string, and returns the app. The `Ok` arm of `registerPersistenceAndRoutes` is the caller. A `DocumentLoader.tryLoadState` `Error` inside `FileAgent.create` still uses `failwith`. That exception is the one this entry records. `DataDirResult` `Error` still calls `registerStartupError` and writes no `errors.log` line.

The earlier kinds stay:

- `LOAD-FALLBACK`
- `EVENT-DECODE-DROP`
- `RECOVER-INVALID`
- `STARTUP-SWEEP-FAILURE`
- `OUTLINE-MISMATCH`

## Stderr

These `eprintfn` calls stay on stderr:

- `DatabaseSetup.documentStatesMatch` outline detail
- `DatabaseSetup.resolveDbConnection` file-store fallback
- `DbAgent.liveStartupSweep` projection repair
- `RouteRegistration.bindClientHint` client hint

## Tests

- ``loadPersistedState logs the fallback reason`` in `tests/Server.Tests/DbAgentTests.fs`
- ``DbAgent logs an EventLogFile.decodeEvent drop`` in `tests/Server.Tests/DbAgentStartupLogTests.fs`
- ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` in `tests/Server.Tests/DbAgentStartupLogTests.fs`
- ``DbAgent startup sweep failure appends the failure reason to errors.log`` in `tests/Server.Tests/DbAgentStartupLogTests.fs`
- ``resolveDbConnection logs an outline mismatch`` in `tests/Server.Tests/DocumentLoaderTests.fs`
- ``registerPersistenceAndRoutes logs file-agent load failure`` in `tests/Server.Tests/RouteRegistrationLogTests.fs`

`scripts/agent-test.sh --filter FullyQualifiedName~RouteRegistrationLogTests server` passed 1, failed 0, skipped 0. `python3 scripts/standards-scan.py` exited 0.

## Check

Check: pass
