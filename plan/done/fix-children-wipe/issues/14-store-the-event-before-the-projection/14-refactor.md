# 14 — Store the event before the projection

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [14 — Store the event before the projection](14-review.md)

Check: pass

## 1. Change

[x] `DbAgentLoaded` in `src/Server/Core/DbAgentLoaded.fs` holds `LoadedPersist`, startup reconcile, and the file-diff marks.
[x] `DbAgentPost` in `src/Server/Core/DbAgentPost.fs` applies the post, stores the event, then queues the projection.
[x] `DbAgentPost.storeThenPublish` returns on a store Error before `DbAgentPost.publishStoredChange` assigns `loaded.state`.
[x] Public construction stays in `module DbAgent` in `src/Server/Core/DbAgent.fs`.
[x] `ErrorLog.appendStartupSweepFailure` names `DbAgentLoaded.startupPrelude`.
[x] `Database.EventStampHold` carries `connectionString` and the `EventStamp` cell.
[x] `Database.eventStampHold` builds an `EventStampHold`.
[x] `Database.stampPosted` and `Database.appendStampedEvent` take one `EventStampHold`.
[x] `Database.executeAppend` takes one private `AppendedEvent`.
[x] `Database.appendEvent` keeps its four arguments and sets `recordedAt` with `NodeUpdateTime.now ()`.
[x] `DbAgentPost.persistGraphProjection` calls `Map.toList` on `newState.graph.nodes`.

## 2. Hard finding

[x] [F# source](.agents/rules/fsharp-source.md) allows 800 lines or less. `src/Server/Core/DbAgent.fs` was 801 lines.
[x] `src/Server/Core/DbAgent.fs` is 182 lines.
[x] `src/Server/Core/DbAgentLoaded.fs` is 305 lines.
[x] `src/Server/Core/DbAgentPost.fs` is 334 lines.

## 3. Suite

[x] `scripts/agent-test.sh --filter` on `tests/Server.Tests` passed 141, failed 0, skipped 0. Duration 28 seconds.

The filter names

- `DbAgentTests`
- `DbAgentFailureTests`
- `DbAgentNoticeTests`
- `DbAgentStartupLogTests`
- `PersistApplyTests`
- `PersistHandlersRestoreTests`
- `MailboxHistoryDurabilityTests`
- `CoreMailboxDoorTests`
- `ResetBetweenTestsHangTests`
- `DatabaseProjectionContractTests`
- `PersistThreadTests`
- `CoreLoopNoticeTests`

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] The measure block lists each new binding at 40 lines or under.
[x] `DbAgentLoaded.startFileDiff` is 34 lines.
[x] `DbAgentPost.applyOneEvent` is 36 lines.
