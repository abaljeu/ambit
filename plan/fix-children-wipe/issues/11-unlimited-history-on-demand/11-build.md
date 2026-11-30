# 11 — Unlimited history on demand build

Ticket: [11 — Unlimited history on demand](../11-unlimited-history-on-demand.md)

## Startup

`DbAgent.loadReconciled` calls `DbAgentHistory.reconcileStartup`.

- `Database.getMaxEventId` sets `nextId` past the table tip, including a row that does not decode.
- `Database.getEventsAfter` reads only the rows after the projection checkpoint.
- That suffix is the hot window. `EventLog.recoverOnInvalid` replays it.
- `startupEventWindow`, `floorOfRows`, `olderThanWindow`, and `windowFloor` are gone.

A checkpoint of zero, including `LOAD-FALLBACK`, reads every row after zero and replays the rows that decode.

## Poll

`Api.eventsThroughSnapshot` is unchanged. Poll reaches events through `CoreMailboxLoop.runQuery` on `Query.EventsSince`, not through `DbAgent.eventsSince` alone.

- A cursor inside the hot window is `EventLog.since` on the mailbox log.
- An older cursor calls `DbAgentHistory.eventsSince`, which reads `Database.getEventsAfter` and returns the decoded rows newest-first.
- The id just under the oldest kept event is still inside the window, so a log that starts at event 1 still answers `EventId.zero` from memory.
- Mailbox seed probes that covered cursor. It does not read rows before the checkpoint.

## Dedupe

A submission id missing from the hot window is `Database.tryEventBySubmission`. `CoreEventDispatch.tryStored` returns that stored event, so a replay after restart does not apply it again.

## Tests

`tests/Server.Tests/DbAgentTests.fs`:

- ``startup reads only events after the checkpoint`` puts a node before the checkpoint and one at the tip, plus an undecodable row past the tip. The early node stays out of the graph, the tip node is applied, and `nextId` is past the undecodable row.
- ``poll from event 1 returns every later event`` inserts more than 1024 events, starts `DbAgent`, and `Api.postPoll` from event 1 returns every later decoded event, newest-first.
- ``startup recover applies events after a checkpoint below the suffix`` replays a checkpoint of 5.
- ``startup logs LOAD-FALLBACK and replays events after zero`` still logs `LOAD-FALLBACK` and replays the decoded suffix.

`scripts/agent-test.sh --filter` for `DbAgentTests`, `StateEndpointTests`, and `MailboxAskTests` passed 65, failed 0. The same command for those three plus `CoreLoopNoticeTests`, `PersistThreadTests`, and `PersistHandlersRestoreTests` passed 99, failed 0.
