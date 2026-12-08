Check: pass

# 11 — Unlimited history on demand

Ticket: [[../11-unlimited-history-on-demand.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `1a482271` on `cursor/unlimited-history-on-demand-7753` is [Unlimited history on demand](https://github.com/abaljeu/ambit/pull/651). The range is `origin/staging...HEAD`. The merge base is `4ced7cc7`. The `origin/staging` tip is `47465644`, and that tip merges cleanly with this branch.

`DbAgentHistory.reconcileStartup` sets `nextId` from `Database.getMaxEventId` and keeps `Database.getEventsAfter` the projection checkpoint as the hot window. `CoreMailboxLoop.replyEventsSince` answers a cursor inside the mailbox log from that log. An older cursor goes to `DbAgentHistory.eventsSince`. That read uses the database when the agent hot window does not cover the cursor, and `rememberFetched` keeps the rows. `CoreEventDispatch.tryStored`, `CoreEventDispatch.commit`, and `CoreMailboxActors.replyStoredOr` ask `CoreMailboxAccess.findSubmissionEvent` only.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are under the 40-line limit. The longest new function is `Database.tryEventBySubmission` at 20 lines. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Hard.** No findings. [Core API](../../../../../.agents/rules/core-api.md) says since of `EventId.zero` is every stored int. A Poll at that cursor reads `Database.getEventsAfter` when the hot window starts later, and `EventLog.since` when the window starts at the first event. Both return every decoded stored event.
- **Judgement.** Duplicated Code. `CoreMailboxLoop.memoryServes` and `DbAgentHistory.memoryServes` are the same predicate. Source: [Smell baseline](../../../../context/SMELLS.md).

```fsharp
let private memoryServes (log: EventLog) (after: EventId) =
    match List.tryLast log.events with
    | Some oldest ->
        EventId.value after >= EventId.value oldest.id - 1
    | None ->
        EventId.value after >= EventId.value log.nextId - 1
```

- **Rules.** The source diff matches [F# source](../../../../../.agents/rules/fsharp-source.md) on line length, function length, and file length. `DbAgent.fs` is 692 lines. `DbAgentHistory.fs` is 207. `CoreMailboxLoop.fs` is 565. `Database.getMaxEventId` and `Database.tryEventBySubmission` are one short SQL statement each. The diff matches [Writing markdown](../../../../../.agents/rules/writing-markdown.md) and [Refer by name](../../../../../.agents/rules/refer-by-name.md).

## 2. Spec

- **All history kept.** Startup leaves rows at or before the checkpoint in the `events` table. `clearWhenRecoverEmpties` deletes the table when recover turns a non-empty suffix into an empty log. That clear is the moved recover path. A checkpoint past the stored tip has an empty suffix, so the table stays, and a Poll at zero returns the stored events.
- **No history at startup.** `DbAgentHistory.suffixLog` reads `Database.getMaxEventId` and `Database.getEventsAfter` the checkpoint, and keeps that suffix as the hot window. A search of `src/Server` for `startupEventWindow`, `floorOfRows`, and `olderThanWindow` has no matches. `Api.eventsThroughSnapshot` is unchanged.
- **Old client catches up.** A cursor at or after the oldest kept id minus one uses `EventLog.since`. An older cursor uses `Database.getEventsAfter`, decoded, then reversed to newest-head. `SyncLogic.inStoredOrder` sorts that list before apply. ``poll from event 1 returns every later event`` expects newest-head ids `2023` down through `1000`, then `4`.
- **Read on demand.** `CoreMailboxLoop.replyEventsSince` calls `getEventsSince` when `memoryServes` is false. `DbAgentHistory.eventsSince` reads the database on that path. `DbAgentHistory.rememberFetched` keeps those rows in the agent hot window. Decision 3 accepts that keep.
- **Submission lookup.** `CoreEventDispatch.tryStored` and `CoreEventDispatch.commit` call `findSubmissionEvent`. `CoreMailboxActors.replyStoredOr` calls that same field. `DbAgent.coreMailboxAccess` passes the hot-window events and `DbAgentHistory.findSubmissionEvent` into `CoreMailboxEvents.findExisting`. `FileAgent.coreMailboxAccess` passes its in-memory events and a store that returns `Ok None`.
- **Unnamed.** `CoreMailboxAccess.findSubmissionEvent`, `CoreMailboxEvents.findExisting`, and `Database.tryEventBySubmission` are new. The ticket decision describes the lookup. The ticket, the spec, and the arch leave these three names unnamed.

## 3. Arch

- No findings. The startup path is `getMaxEventId`, `getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. The Poll branch is the same predicate in `CoreMailboxLoop.replyEventsSince` and `DbAgentHistory.eventsSince`: the hot window, or `Database.getEventsAfter` and `decodeRows`. The database arm is reversed to newest-head, the order `EventLog.since` already uses. A far-behind cursor stays on that catch-up path.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2960` printed `Permission denied`. `bash scripts/check-test.sh 2960` printed `DONE` and `/tmp/ambit-full-suite-20261130-155703.log`.
- **Server.** `scripts/agent-test.sh --full` passed 799, failed 0, skipped 1. Total 800. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1948, failed 0, skipped 4. Total 1952. The skips are ``listForPush without git still returns walk``, ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, and ``planServerFilePresentOps transitions only matching absent files``.
- **Poll.** ``poll from event 1 returns every later event`` inserts event 4 and ids 1000 through 2023, with the checkpoint at 1500. `Api.postPoll` from event 1 must return those decoded ids newest-head. The assert drops any id outside that expected set before the compare, so an extra decoded id would still pass.
- **Startup read.** ``startup reads only events after the checkpoint`` reads `getEventLog` before any older Poll. The oldest in-memory id must be 1501. A newest-`WindowSize` read of this fixture keeps id 1001, so that assert fails. `nextId` is 2031, past the undecodable tip row 2030.
- **Checkpoint past the log.** ``Db checkpoint past the log returns both stored events`` expects a Poll at zero to return event 2, then event 1. `nextId` is 6. The graph event id stays 5.
- **Submission seam.** ``findExisting reads the store only when memory has no submission`` calls `findExisting` with a store that returns `Error "store"`. A known submission returns the in-memory event. A missing submission returns that store error.
- **Checkpoint below the suffix.** ``startup recover applies events after a checkpoint below the suffix`` uses checkpoint 5, expects the tip node, event id 2023, and `nextId` 2024.
- **LOAD-FALLBACK.** ``startup logs LOAD-FALLBACK and replays events after zero`` expects the tip node, event id 2023, and the `LOAD-FALLBACK` line.
- **State endpoint.** `tests/Server.Tests/StateEndpointTests.fs` is unchanged. The Server run includes it.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** 11 — Unlimited history on demand names `DbAgent.eventsSince` as the Poll reader. The caller that answers Poll is `CoreMailboxLoop.runQuery` on `Query.EventsSince`.
- **Fix.** This branch routes an older cursor from that query to the database. The arch flow can stay as written.
- **Accepted.** The mailbox log is the live Poll log. `DbAgentHistory.eventsSince` still does the database read. The arch flow names that read.
- **Problem.** `Database.getNewestEvents` has no caller after startup stopped using it. The arch marks the fixed startup window obsolescent.
- **Fix.** Delete it in a later cleanup once nothing outside this repo is confirmed to call it.
- **Accepted.** The only definition in this repo is `Database.getNewestEvents`. This ticket leaves that cleanup.
- **Problem.** Core API says since of `EventId.zero` is every stored int. A zero Poll reads the database when the hot window starts later.
- **Fix.** The rule text can say that the read goes to the database.
- **Rejected.** A zero Poll still returns every decoded stored event. The rule describes that result. The rule text can stay.
