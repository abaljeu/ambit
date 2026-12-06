Check: fail: the unhandled-exception entry in RouteRegistration.registerPersistenceAndRoutes is absent.

# 09 — Error log remaining uses

Ticket: [[../09-error-log-remaining-uses.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `278eec3c` on `cursor/error-log-sweep-and-mismatch-d726` is [09: Log startup sweep failures and outline mismatches](https://github.com/abaljeu/ambit/pull/668). The range is `origin/staging...HEAD`. The merge base is `fa2e1323`, the tip of `origin/staging`.

`DbAgent.recordStartupSweepFailure` calls `ErrorLog.appendStartupSweepFailure` with kind `STARTUP-SWEEP-FAILURE`, then stores that same string on `startupError`. `DbAgent.startupPrelude` calls it for a sweep `Error` and for an `applyMaintenance` `Error`. A sweep exception becomes `Error "Startup projection sweep failed: …"` inside the `try/with`, then takes that same call. `DatabaseSetup.logOutlineMismatch` calls `ErrorLog.appendOutlineMismatch` with kind `OUTLINE-MISMATCH` once from `validateAmbNetworkAgainstDb`, after `statusFromMatches`. Outline inequality records `Snapshot.describeOutlineMismatch`. A revision-only difference records the two event ids. The message includes the `DbStatus` word `Mismatch1` or `Mismatch2`. `documentStatesMatch` still calls `eprintfn` for an outline difference. `ErrorLog.appendForDataDir` writes nothing when `liveSaveDataDir` is `None`. Ticket Status stays `defined` while the route-registration entry remains.

- The `Database.loadPersistedState` fallback stays on its current path.
- The `DbAgent.loadReconciled` decode drop stays on its current path.
- The `EventLog.recover` handling of `ApplyResult.Invalid` stays on its current path.
- `errors.log` stays append-only, with no size bound.

## 1. Standards

- **Scan.** `python scripts/standards-scan.py --diff origin/staging` printed `python: command not found`. `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are under the 40-line limit. The longest new function is `DatabaseSetup.logOutlineMismatch` at 13 lines. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Hard.** [Writing markdown](../../../../.agents/rules/writing-markdown.md) says a link occurs once in a file. [09 — Build](09-build.md) links the ticket twice. [09 — Scope](../../reports/09-error-log-remaining-uses-scope.md) links that same ticket three times.
- **Hard.** [Ticket rules](../../../context/ticket-rules.md) say an extra report goes in `issues/<nn>-<name>/reports/`. This diff adds the scope report under `plan/fix-children-wipe/reports/`.
- **Judgement.** Duplicated Code. `DatabaseSetup.documentStatesMatch` and `DatabaseSetup.outlineMismatchDetail` each take `writtenOutline` of both graphs, then branch on outline inequality, then on `eventId`. `logOutlineMismatch` runs that second walk on every `validateAmbNetworkAgainstDb` call, including a match. Source: [Smell baseline](../../../context/SMELLS.md).

```fsharp
if ln <> rn then
    false
elif left.eventId <> right.eventId then
    false
if leftOutline <> rightOutline then
    Some (Snapshot.describeOutlineMismatch leftOutline rightOutline)
elif left.eventId <> right.eventId then
    Some $"eventId file={leftId} db={rightId}"
```

- **Rules.** The F# diff matches [F# source](../../../../.agents/rules/fsharp-source.md) on line length, function length, and file length. `DbAgent.fs` stays under 800 lines. The new public names `appendStartupSweepFailure` and `appendOutlineMismatch` are more than one word. The diff matches [Refer by name](../../../../.agents/rules/refer-by-name.md). [Core API](../../../../.agents/rules/core-api.md) still has EventLog assign stored serials.

## 2. Spec

- A `Database.loadPersistedState` fallback already writes kind `LOAD-FALLBACK` through `Database.logLoadFallback`. ``loadPersistedState logs the fallback reason`` reads that line. This diff leaves that fallback in place.
- An `EventLogFile.decodeEvent` drop already writes kind `EVENT-DECODE-DROP`. ``DbAgent logs an EventLogFile.decodeEvent drop`` reads the event id and the decode error. This diff leaves that drop in place.
- An `ApplyResult.Invalid` skip already writes kind `RECOVER-INVALID`. ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` reads the event id and the invalid reason. This diff leaves `EventLog.recover` in place.
- A startup sweep failure writes kind `STARTUP-SWEEP-FAILURE`. The detail is the string `CoreMailboxLoop.failedPersist` later returns from `appendEvent` and `applyEvent`: sweep `Error`, sweep exception text prefixed `Startup projection sweep failed:`, or `applyMaintenance` `Error`.
- A file/DB outline mismatch writes one kind `OUTLINE-MISMATCH` entry from `validateAmbNetworkAgainstDb`. The detail is the pre-rebuild difference. `statusFromMatches` supplies `Mismatch1` or `Mismatch2`.
- The `eprintfn` calls in `documentStatesMatch` and the projection-repair line in `DbAgent.liveStartupSweep` stay `eprintfn`.
- The spec stories are history length, startup memory, old-client catch-up, and on-demand read. This diff leaves `DbAgentHistory.reconcileStartup`, `Database.getEventsAfter`, and Poll catch-up in place.
- **Missing.** An unhandled exception in `RouteRegistration.registerPersistenceAndRoutes` has no `errors.log` write. `createPersistenceContext` calls `ParseThread.bootCore`. When `DbStatus` is other than `Ok`, `CoreRuntime.startHost` calls `FileAgent.create`. `FileAgent.loadOrFail` runs `failwith` on a `DocumentLoader.tryLoadState` `Error` (the ticket's `DocumentLoader.loadState` failure). That exception leaves `registerPersistenceAndRoutes`. `DataDirResult` `Error` calls `registerStartupError`, which writes an HTML response and writes no `errors.log` line.
- **Unnamed.** `ErrorLog.appendStartupSweepFailure` and `ErrorLog.appendOutlineMismatch` are new public functions. The ticket names the call sites and leaves these two names unnamed.

## 3. Arch

- No findings. The arch startup path is `loadReconciled`, `getMaxEventId`, `getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. This diff adds a log write on `startupPrelude` failure and on `validateAmbNetworkAgainstDb`. It leaves that startup path and the Poll path in place.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2983` printed `Permission denied`. `bash scripts/check-test.sh 2983` printed `DONE` and `/tmp/ambit-full-suite-20261206-142117.log`.
- **Server.** `scripts/agent-test.sh --full` passed 806, failed 0, skipped 1. Total 807. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1948, failed 0, skipped 4. Total 1952. The skips are these four tests.
  - ``listForPush without git still returns walk``
  - ``recover silently drops a stale Replace and freezes the parent's children empty``
  - ``reuses existing owned path without duplicating``
  - ``planServerFilePresentOps transitions only matching absent files``
- **Sweep.** ``DbAgent startup sweep failure appends the failure reason to errors.log`` uses `DbAgent.createForTestWithDependencies` with `Some dataDir` and a sweep that returns `Error`. `CoreDoor.postEvents` must return that same string. The `STARTUP-SWEEP-FAILURE` line must contain it. The test covers the sweep `Error` arm. The exception arm and the post-sweep reload arm call `recordStartupSweepFailure` with the string the mutation sees.
- **Mismatch.** ``resolveDbConnection logs an outline mismatch`` builds a file outline `disk-only` and a DB outline `db-only`, expects `DbStatus.Mismatch1`, and expects one `OUTLINE-MISMATCH` line containing `file/DB outline mismatch`, `Mismatch1`, and `length left=`.
- **Earlier entries.** Three tests already cover the entries this diff leaves in place.
  - ``loadPersistedState logs the fallback reason`` checks `LOAD-FALLBACK`.
  - ``DbAgent logs an EventLogFile.decodeEvent drop`` checks the event id and the decode error.
  - ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` checks the event id and the invalid reason.
- **Route registration.** The ticket's entry for `RouteRegistration.registerPersistenceAndRoutes` has no test.

## 5. Miss

- **Missing.** `RouteRegistration.registerPersistenceAndRoutes` writes no `errors.log` entry for an unhandled exception. `FileAgent.loadOrFail` still fails with `failwith` on `DocumentLoader.tryLoadState` `Error`, and no test covers that entry.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `plan/fix-children-wipe/project.md` sets Stage to `investigation — waiting on a logged occurrence`. That value is outside the Stage list in [Stage](../../../../doc/agents/project-status.md).
- **Fix.** Set Stage to `build` and set `Updated`.
- **Accepted.** The Stage list is `chart`, `spec`, `arch`, `slice`, `build`, `done`, and `dead`. This Project is implementing tickets, and `build` is that stage.
- **Problem.** `src/Server/DatabaseSetup.fs` line 8, the `resolveConnectionString` comment, is 103 characters.
- **Fix.** Wrap the comment onto more than one line.
- **Accepted.** The line is 103 characters and sits outside this diff. The F# source rule says 100 characters or less. Wrapping the comment leaves behavior unchanged.
