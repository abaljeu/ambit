Check: pass

# 09 — Error log remaining uses

Ticket: [[../09-error-log-remaining-uses.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `73fe347e` on `cursor/error-log-sweep-and-mismatch-d726` is [09: Log remaining cold-start errors](https://github.com/abaljeu/ambit/pull/668). The range is `origin/staging...HEAD`. The merge base is `fa2e1323`, the tip of `origin/staging`.

`DbAgent.recordStartupSweepFailure` calls `ErrorLog.appendStartupSweepFailure` with kind `STARTUP-SWEEP-FAILURE`, stores that string on `startupError`, and returns `Error`. `DbAgent.startupPrelude` calls it for a sweep `Error` and for an `applyMaintenance` `Error`. A sweep exception becomes `Error "Startup projection sweep failed: …"` inside the `try/with`, then takes that same call. `DatabaseSetup.logOutlineMismatch` calls `ErrorLog.appendOutlineMismatch` with kind `OUTLINE-MISMATCH` once from `validateAmbNetworkAgainstDb`, after `statusFromMatches`. Outline inequality records `Snapshot.describeOutlineMismatch`. A revision-only difference records the two event ids. The message includes the `DbStatus` word. `documentStatesMatch` still calls `eprintfn` for an outline difference. `RouteRegistration.recordRouteRegistrationFailure` calls `ErrorLog.appendRouteRegistrationFailure` with kind `ROUTE-REGISTRATION-FAILURE` and `ex.ToString()`, then `registerStartupError` with that same string, and returns the app. The `Ok` arm of `registerPersistenceAndRoutes` is the caller. `ErrorLog.appendForDataDir` writes nothing when `liveSaveDataDir` is `None`.

- The `Database.loadPersistedState` fallback stays on its current path.
- The `DbAgent.loadReconciled` decode drop stays on its current path.
- The `EventLog.recover` handling of `ApplyResult.Invalid` stays on its current path.
- `errors.log` stays append-only, with no size bound.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are under the 40-line limit. The longest new function is `RouteRegistration.registerRunningPersistence` at 22 lines. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Hard.** [Writing markdown](../../../../../.agents/rules/writing-markdown.md) says a link occurs once in a file. [09 — Scope](../../reports/09-error-log-remaining-uses-scope.md) links the ticket three times: the title, the match-site line for `RouteRegistration.registerPersistenceAndRoutes`, and the source-and-test-files line.
- **Hard.** That same rule says a list is an unnumbered list. `09-build.md` writes the five earlier kinds as one sentence. `reports/09-route-registration-scope.md` writes the three stop lines as one sentence.
- **Judgement.** Duplicated Code. `DatabaseSetup.documentStatesMatch` and `DatabaseSetup.outlineMismatchDetail` each take `writtenOutline` of both graphs, then branch on outline inequality, then on `eventId`. `logOutlineMismatch` runs that second walk on every `validateAmbNetworkAgainstDb` call, including a match. Source: [Smell baseline](../../../../context/SMELLS.md).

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

- **Rules.** The F# diff matches [F# source](../../../../../.agents/rules/fsharp-source.md) on line length, function length, and file length. `DbAgent.fs` is 695 lines. `DatabaseSetup.fs` is 172. `ErrorLog.fs` is 69. `RouteRegistration.fs` is 483. The new public names `appendStartupSweepFailure`, `appendOutlineMismatch`, and `appendRouteRegistrationFailure` are more than one word. The diff matches [Refer by name](../../../../../.agents/rules/refer-by-name.md). [Core API](../../../../../.agents/rules/core-api.md) still has EventLog assign stored serials.

## 2. Spec

- **All history kept.** Startup still leaves rows at or before the checkpoint in the `events` table. `DbAgentHistory.clearWhenRecoverEmpties` still deletes the table when recover turns a non-empty suffix into an empty log.
- **No history at startup.** `DbAgentHistory.reconcileStartup` still sets the hot window from `Database.getMaxEventId` and `Database.getEventsAfter` the checkpoint.
- **Old client catches up.** A Poll cursor still reads the hot window or `Database.getEventsAfter`. This diff leaves that path in place.
- **Read on demand.** `Database.getEventsAfter` still serves a cursor outside the hot window. This diff leaves that read in place.
- A `Database.loadPersistedState` fallback writes kind `LOAD-FALLBACK` through `Database.logLoadFallback`. ``loadPersistedState logs the fallback reason`` reads that line. This diff leaves that fallback in place.
- An `EventLogFile.decodeEvent` drop writes one kind `EVENT-DECODE-DROP` summary for the pass. The line includes `firstEventId`, `lastEventId`, and the first decode error. ``DbAgent logs an EventLogFile.decodeEvent drop`` reads those fields. This diff leaves that drop in place.
- An `ApplyResult.Invalid` skip writes one kind `RECOVER-INVALID` summary for the pass. The line includes `firstEventId`, `lastEventId`, and the first invalid reason. ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` reads those fields. This diff leaves `EventLog.recover` in place.
- A startup sweep failure writes kind `STARTUP-SWEEP-FAILURE`. The detail is the string a rejected mutation sees: sweep `Error`, sweep exception text prefixed `Startup projection sweep failed:`, or `applyMaintenance` `Error` through `projectionFailed`.
- A file/DB outline mismatch writes one kind `OUTLINE-MISMATCH` entry from `validateAmbNetworkAgainstDb`. The detail is the pre-rebuild difference. `statusFromMatches` supplies `Mismatch1` or `Mismatch2`. `resolveDbConnection` calls that function in File mode. `AmbitApp.CreateBoot` calls `resolveDbConnection` with `PersistenceMode.Db`.
- An exception in the `Ok` arm of `registerPersistenceAndRoutes` writes kind `ROUTE-REGISTRATION-FAILURE`. The detail is `ex.ToString()`. `FileAgent.loadOrFail` still uses `failwith` when `DocumentLoader.tryLoadState` returns `Error`. Empty `DB_CONNECTION_STRING` yields `DbStatus.Absent`, and `CoreRuntime.startHost` then calls `FileAgent.create`.
- The `eprintfn` calls in `documentStatesMatch`, `resolveDbConnection`, `DbAgent.liveStartupSweep`, and `RouteRegistration.bindClientHint` stay `eprintfn`.
- **Extra.** The `Ok` arm catches that exception, calls `registerStartupError` with `ex.ToString()`, and returns the app. The ticket requires the `errors.log` entry. The startup-error page is behavior the ticket and the spec leave out.
- **Unnamed.** `ErrorLog.appendStartupSweepFailure`, `ErrorLog.appendOutlineMismatch`, and `ErrorLog.appendRouteRegistrationFailure` are new public functions. The ticket names the call sites and leaves these three names unnamed.

## 3. Arch

- No findings. The arch startup path is `loadReconciled`, `getMaxEventId`, `getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. This diff adds a log write on `startupPrelude` failure and on `validateAmbNetworkAgainstDb`. It leaves that startup path and the Poll path in place.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2950` printed `Permission denied`. `bash scripts/check-test.sh 2950` printed `DONE` and `/tmp/ambit-full-suite-20261206-173358.log`.
- **Server.** `scripts/agent-test.sh --full` passed 807, failed 0, skipped 1. Total 808. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1948, failed 0, skipped 4. Total 1952.
- **Skip.** ``listForPush without git still returns walk``
- **Skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Skip.** ``reuses existing owned path without duplicating``
- **Skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Sweep.** ``DbAgent startup sweep failure appends the failure reason to errors.log`` uses `DbAgent.createForTestWithDependencies` with `Some dataDir` and a sweep that returns `Error`. `CoreDoor.postEvents` must return that same string. The `STARTUP-SWEEP-FAILURE` line must contain it. The test covers the sweep `Error` arm. The exception arm and the post-sweep reload arm call `recordStartupSweepFailure` with the string the mutation sees.
- **Mismatch.** ``resolveDbConnection logs an outline mismatch`` builds a file outline `disk-only` and a DB outline `db-only`, expects `DbStatus.Mismatch1`, and expects one `OUTLINE-MISMATCH` line containing `file/DB outline mismatch`, `Mismatch1`, and `length left=`.
- **Route registration.** ``registerPersistenceAndRoutes logs file-agent load failure`` builds an `AmbitApp` with `Ok dataDir`, empty `DB_CONNECTION_STRING`, and a root `.amb` of `-> not-a-ref`. It expects one `ROUTE-REGISTRATION-FAILURE` line containing `invalid ref line`.
- **Fallback test.** ``loadPersistedState logs the fallback reason`` checks `LOAD-FALLBACK` and the fallback reason.
- **Decode-drop test.** ``DbAgent logs an EventLogFile.decodeEvent drop`` checks the event id and the decode error.
- **Recover test.** ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` checks the event id and the invalid reason.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `plan/fix-children-wipe/project.md` sets Stage to `investigation — waiting on a logged occurrence`. That value is outside the Stage list in [Stage](../../../../doc/agents/project-status.md).
- **Fix.** Set Stage to `build` and set `Updated`.
- **Accepted.** This Project is implementing tickets. `build` is that stage.
- **Problem.** `src/Server/DatabaseSetup.fs` line 8, the `resolveConnectionString` comment, is 103 characters.
- **Fix.** Wrap the comment onto more than one line.
- **Accepted.** The line is 103 characters and sits outside this diff. The F# source rule says 100 characters or less. Wrapping the comment leaves behavior unchanged.
- **Problem.** [10 — Fixed history window at startup](../10-fixed-history-window-at-startup.md) still has Status `defined`, and the body says the fixed window is superseded. After 09 — Error log remaining uses became `coded`, the projects overview names 10 — Fixed history window at startup as the next ticket.
- **Fix.** Set that ticket's Status to `cancelled` if the window work stays abandoned, or re-slice it and leave Status `defined`.
- **Accepted.** 11 — Unlimited history on demand replaced the fixed window. Status `defined`, and this diff's Can start? `yes`, names 10 — Fixed history window at startup as work to start. `cancelled` matches an abandoned ticket. The `superseded` cell in `project.md` is outside the Status list.
