# 09 — Error log remaining uses build

Ticket: [09 — Error log remaining uses](../09-error-log-remaining-uses.md)

Slice: `DbAgent.startupPrelude` sweep failure and `DatabaseSetup.validateAmbNetworkAgainstDb` mismatch. [RouteRegistration.registerPersistenceAndRoutes](../09-error-log-remaining-uses.md) stays for a later round.

## Entries

- `ErrorLog.appendStartupSweepFailure` writes kind `STARTUP-SWEEP-FAILURE`. `DbAgent.recordStartupSweepFailure` calls it for a sweep exception, a sweep `Error`, and a failed post-sweep reload. The detail is the same string a rejected mutation sees. A missing data directory writes nothing.
- `ErrorLog.appendOutlineMismatch` writes kind `OUTLINE-MISMATCH`. `DatabaseSetup.validateAmbNetworkAgainstDb` calls it once when the file and DB outlines or revisions differ. The detail names `Mismatch1` or `Mismatch2` and includes `Snapshot.describeOutlineMismatch`, or the two event ids when only the revision differs. The existing `eprintfn` lines in `documentStatesMatch` stay on stderr.

## Tests

- ``DbAgent startup sweep failure appends the failure reason to errors.log`` in `tests/Server.Tests/DbAgentStartupLogTests.fs`
- ``resolveDbConnection logs an outline mismatch`` in `tests/Server.Tests/DocumentLoaderTests.fs`

`scripts/agent-test.sh` with no arguments passed 48, failed 0, skipped 0. That run covered `DatabaseSetupTests`, `DbAgentStartupLogTests`, `DbAgentTests`, `DocumentLoaderTests`, and `ErrorLogTests`.

## Check

Check: pass
