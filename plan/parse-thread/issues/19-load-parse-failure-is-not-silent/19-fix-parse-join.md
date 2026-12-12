# 19 — Load parse failure is not silent: parse join

Ticket: [19 — Load parse failure is not silent](19-load-parse-failure-is-not-silent-ticket.md)

## Cause

[ ] [Test backend](../../../../tests/Server.Tests/TestBackend.fs) `resetTestDatabase` calls `drainBackground`. The failing wait message is `reset between tests timed out while waiting for parse join`.
[ ] [Server run registry](../../../../src/Server/ServerRunRegistry.fs) `workerStopOrder` runs parse unblock, then parse join, then mailbox shutdown. `resetBoundMs` is 8000.
[ ] [Parse stack](../../../../src/Server/ParseStack.fs) `requestStop` sets `stopped` and pulses the consumer monitor. That pulse wakes `consumer`.
[ ] The parse thread was inside `parseOne`. `parseOne` starts with `getGraph`. `bootCore` sets `getGraph` to [Core mailbox api](../../../../src/Server/Core/CoreMailboxApi.fs) `tryGraphAtEvent`. That ask is `PostAndAsyncReply` for `Query.GraphAtEvent`.
[ ] The mailbox `Start` call uses its default token. That reply wait ends when the mailbox replies.
[ ] A phase trace of one failing run showed parse thread `t337` in `WaitSleepJoin` after `getGraph` for node `242f94c3-8a71-4142-8b55-b38650b4ba93`. `join begin` is the last line for that thread inside the 8000 ms bound.
[ ] The same trace showed the plan Error arm return to the consumer. The error text was `cannot parse binary file`. The reporter had posted, and the thread was back in `consumer`.
[ ] The stuck frame is the reply wait. Parse unblock has run. Mailbox shutdown stays later in `workerStopOrder`, so the reply wait is still open when the join bound fires.
[ ] The filtered run failed once, in `ChangeEndpointResilienceTests.exact raw change array is rejected and server remains responsive`, during `createSystemCssClient`. The full suite reported the same message from `GitSaveEndpointTests` `GET capabilities reports gitSave when data dir is a repo` during `createClientForDir`. Both paths call `resetTestDatabase`. The next reset is the waiter. The live parse thread belongs to an earlier host.
[ ] [28 — Undo succeeds inside an unparsed document](../../../client-never-fails/issues/28-undo-succeeds-in-unparsed-document/28-undo-succeeds-in-unparsed-document-ticket.md) leaves Undo and Redo open in an Unparsed document through `Op.guardsUnparsedForBody`. That gate sits on apply. `Query.GraphAtEvent` stays a mailbox ask. Each side's suite passed alone. The merged suite is the run that posts `Notice.ParseFailed` from `bootCore` and applies Undo on an Unparsed document in one process. The join wait above is the frame that hit the bound.

## Fix

[ ] [Parse thread](../../../../src/Server/ParseThread.fs) `startInner` registers a parse unblock that completes a `TaskCompletionSource<unit>`. Registration is before `thread.Start`.
[ ] `runUntilStop` runs `parseOne` and waits with `Task.WaitAny` until that work finishes or the signal completes.
[ ] When the signal wins, the loop returns. `thread.Join` returns. `resetBoundMs` stays 8000.
[ ] When the signal is already complete, the loop returns. The node just popped from the stack stays Unparsed.
[ ] A fault on the abandoned `parseOne` is observed with `ContinueWith` and `OnlyOnFaulted`.
[ ] ``parse stop joins a thread blocked in getGraph`` in [Parse thread load tests](../../../../tests/Server.Tests/ParseThreadLoadTests.fs) blocks `getGraph` on a task that completes after `drainBackground` returns. The test waits on an event that `getGraph` sets, then calls `drainBackground`.

## Merge

[ ] `origin/staging` is merged with a merge commit. The [Projects overview](../../../../plan/index.md) conflict keeps each project row once.
[ ] [Sync logic](../../../../src/Shared/SyncLogic.fs) keeps `latestNoticeMessage`, `parseFailedMessage`, `Op.guardsUnparsedForEvent`, and `applyOpsAllowing false` on the undo paths.
