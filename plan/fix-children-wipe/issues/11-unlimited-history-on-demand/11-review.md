Check: fail: ``Db Graph greater than Log drops persist EventLog`` returns events 1 and 2, and ``startup reads only events after the checkpoint`` still passes when startup reads the newest 1024 rows.

# 11 — Unlimited history on demand

Ticket: [[../11-unlimited-history-on-demand.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `75553846` on `cursor/unlimited-history-on-demand-7753` is [Unlimited history on demand](https://github.com/abaljeu/ambit/pull/651), against `origin/staging` at `4ced7cc7`.

`DbAgentHistory.reconcileStartup` sets `nextId` from `Database.getMaxEventId` and keeps `Database.getEventsAfter` the projection checkpoint as the hot window. `CoreMailboxLoop.replyEventsSince` answers a cursor inside that window from the mailbox log, and an older cursor from `DbAgentHistory.eventsSince`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are all under the 40-line limit. The longest new function is `Database.tryEventBySubmission` at 20 lines. `suffixLog` is 17. No `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Hard.** No findings. [Core API](../../../../.agents/rules/core-api.md) says since of `EventId.zero` is every stored int. A Poll at that cursor reads `Database.getEventsAfter` when the hot window starts later, and `EventLog.since` when the window starts at the first event. Both return every decoded stored event.
- **Judgement.** Duplicated Code. `CoreMailboxLoop.memoryServes` and `DbAgentHistory.memoryServes` are the same predicate. Source: [Smell baseline](../../../context/SMELLS.md).

```fsharp
let private memoryServes (log: EventLog) (after: EventId) =
    match List.tryLast log.events with
    | Some oldest ->
        EventId.value after >= EventId.value oldest.id - 1
    | None ->
        EventId.value after >= EventId.value log.nextId - 1
```

- **Rules.** The source diff matches [.agents/rules/fsharp-source.md](../../../../.agents/rules/fsharp-source.md) on line length, function length, and file length. `DbAgent.fs` is 688 lines. `DbAgentHistory.fs` is 207. `Database.getMaxEventId` and `Database.tryEventBySubmission` are one short SQL statement each. The diff matches [.agents/rules/writing-markdown.md](../../../../.agents/rules/writing-markdown.md) and [.agents/rules/refer-by-name.md](../../../../.agents/rules/refer-by-name.md).

## 2. Spec

- **All history kept.** Startup leaves rows at or before the checkpoint in the `events` table. ``startup load leaves event rows older than the window in the table`` still reads them back with `Database.getEvents`. `clearWhenRecoverEmpties` still deletes the table when recover turns a non-empty suffix into an empty log.
- **No history at startup.** `DbAgentHistory.suffixLog` reads `Database.getMaxEventId` and `Database.getEventsAfter` the checkpoint. `startupEventWindow`, `floorOfRows`, `olderThanWindow`, and `windowFloor` are gone. `Api.eventsThroughSnapshot` is unchanged.
- **Old client catches up.** A cursor at or after the oldest kept id minus one uses `EventLog.since`. An older cursor uses `Database.getEventsAfter`, decoded newest-head. `SyncLogic.inStoredOrder` sorts that list before apply. ``poll from event 1 returns every later event`` expects newest-head ids `2023` down through `1000`, then `4`.
- **Read on demand.** `CoreMailboxLoop.replyEventsSince` calls `getEventsSince` when `memoryServes` is false. `DbAgentHistory.eventsSince` reads the database on that path.
- **Extra.** `DbAgentHistory.rememberFetched` merges every on-demand row into `loaded.eventLog` and keeps it. Story 4 — Read on demand — serves a history need without holding all events. The arch hot-window sentence also keeps events read on demand.
- **Unnamed.** `CoreMailboxAccess.findSubmissionEvent` and `Database.tryEventBySubmission` are new. The ticket and the spec leave them unnamed. `CoreEventDispatch.tryStored` uses the lookup when the submission id is outside the mailbox log.

## 3. Arch

- No findings. The startup path is `getMaxEventId`, `getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. The Poll branch is the same predicate in `CoreMailboxLoop.replyEventsSince` and `DbAgentHistory.eventsSince`: the hot window, or `Database.getEventsAfter` and `decodeRows`. Both arms return newest-head, the order `EventLog.since` already uses. `DbAgent.startupEventWindow` is gone. A far-behind cursor stays on that catch-up path.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2917` printed `Permission denied`. `bash scripts/check-test.sh 2917` printed `DONE` and `/tmp/ambit-full-suite-20261130-143339.log`.
- **Server.** `scripts/agent-test.sh --full` passed 797, failed 1, skipped 1. Total 799. The skip is ``Change.upload structure persistence preserves existing file mtime``. The script stops on that failure, so Shared did not run in that pid.
- **Shared.** `dotnet test tests/Shared.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1` passed 1948, failed 0, skipped 4. Total 1952. The skips are ``listForPush without git still returns walk``, ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, and ``planServerFilePresentOps transitions only matching absent files``.
- **Failing.** ``Db Graph greater than Log drops persist EventLog`` stores events 1 and 2, rebuilds the projection at event id 5, and expects `CoreMailboxApi.eventHistory` to be empty. The suffix after checkpoint 5 is empty, so `EventLog.recoverOnInvalid` drops the in-memory log and sets `nextId` to 6. `memoryServes` then treats cursor 0 as outside that window. `eventHistory` reads `Database.getEventsAfter` 0 and returns event 2, then event 1. `Assert.Empty` fails at `MailboxHistoryDurabilityTests.fs` line 407. The event-id assert on the next line does not run.
- **Poll.** ``poll from event 1 returns every later event`` inserts the bad rows 1, 2, and 3, event 4, and ids 1000 through 2023, with the checkpoint at 1500. `Api.postPoll` from event 1 must return those decoded ids newest-head. The assert drops any id outside that expected set before the compare, so an extra decoded id would still pass.
- **Startup read.** ``startup reads only events after the checkpoint`` expects the tip node, the absence of the event-4 node, and `nextId` 2031. A newest-1024 read of this fixture also keeps the tip node, leaves event 4 out of the graph, and places `nextId` past the bad row 2030. The test calls `CoreMailboxApi.eventHistory`, which is a Poll from zero, and asserts `nextId` only.
- **Checkpoint below the suffix.** ``startup recover applies events after a checkpoint below the suffix`` uses checkpoint 5, expects the tip node, event id 2023, and `nextId` 2024.
- **LOAD-FALLBACK.** ``startup logs LOAD-FALLBACK and replays events after zero`` expects the tip node, event id 2023, and the `LOAD-FALLBACK` line.
- **State endpoint.** `tests/Server.Tests/StateEndpointTests.fs` is unchanged. The Server run includes it. The only failure is the durability test above.

## 5. Miss

- **Failing test.** ``Db Graph greater than Log drops persist EventLog`` returns the stored events that `EventLog.recoverOnInvalid` dropped from the hot window.
- **Startup test.** ``startup reads only events after the checkpoint`` checks the graph and `nextId`. Those facts also hold for a newest-1024 read when the checkpoint sits inside that window.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** 11 — Unlimited history on demand names `DbAgent.eventsSince` as the Poll reader. The caller that answers Poll is `CoreMailboxLoop.runQuery` on `Query.EventsSince`.
- **Fix.** This branch routes an older cursor from that query to the database. The arch flow can stay as written.
- **Accepted.** The mailbox log is the live Poll log. `DbAgentHistory.eventsSince` still does the database read. The arch flow names that read.
- **Problem.** `Database.getNewestEvents` has no caller after startup stopped using it. The arch marks the fixed startup window obsolescent.
- **Fix.** Delete it in a later cleanup once nothing outside this repo is confirmed to call it.
- **Accepted.** The only definition left is `Database.getNewestEvents`. This ticket leaves that cleanup.
- **Problem.** Core API says since of `EventId.zero` is every stored int. Seed used to call that cursor, which would read the whole table.
- **Fix.** Seed now probes a cursor the hot window covers. A zero Poll reads the database when the window does not start at the first event. The rule text can say that explicitly.
- **Rejected.** A zero Poll still returns every decoded stored event. Seed is an internal probe, and the rule describes the since result. The rule text can stay.
