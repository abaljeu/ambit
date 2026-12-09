# 14 — Store the event before the projection build

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

## Order

One `applyEvent` call runs the effect, applies the graph in a local value, stores the event, then queues the graph.

`CoreMailboxAccess.applyEvent` takes the store step. `CoreEventDispatch.persist` passes `store`. `CoreMailboxLoop.replyPosted` arms the projection step when that store returns Ok, then replies.

The projection step runs on the next mailbox turn, after that turn replies. `DbAgent.writeQueuedProjection` writes a pending projection first, then the queued graph. A projection Error is appended to `errors.log` as `PROJECTION-WRITE` and the record stays pending.

`CoreEventDispatch.postEvent` runs the file step before it returns. The mailbox post uses `CoreEventDispatch.postEventDeferringFile` and does not.

On store Ok, `loaded.state` takes the post-edit graph. `DbAgent.rememberFresh` stashes the workspace list. The PlaceOrder reply is Ok with the stored event.

The post that returns the stored event then reads the log. After that read replies, the mailbox runs the file step, then the projection step. `DbAgent.graphAtEvent` flushes the stashed workspaces (`DbAgent.rememberWorkspaces`). `CoreEventDispatch.markAcceptedSpecials` runs. An Error from the file step goes to the mailbox `onError` path and to `errors.log` as `FILE-STEP`. The post result stays Ok.

The next edit's projection step writes a pending projection first. A second failure of that write leaves the pending record in place.

A store Error leaves `loaded.state` and the projection at the pre-post values. No file step is armed. No projection step is armed.

The posted Change is one row. Persist notices are other rows. Those notices are written by the file step after the post returns.

## Tests

- ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a posted Change keeps the projection revision on the stored event id`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a failed projection after the stored event advances the graph and next edit writes both`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a store Error before the append leaves nothing for the next edit to write`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a file step Error after a stored event still returns Ok`` in `tests/Server.Tests/PersistApplyTests.fs`

``a posted Change keeps the projection revision on the stored event id`` counts Change rows. The count rises by one. Notice rows from the file step stay out of that count.

``a failed projection after the stored event advances the graph and next edit writes both`` expects Ok from the first post. The File `changedVersion` is the stored event id, and the log holds `NodeUnpersisted` for that File.

``a file step Error after a stored event still returns Ok`` makes the Notice append return Error. The post returns Ok with the stored Change.

Alan accepted the inspection of the post path on 2026-12-08. The post returns after the event store. The graph write runs on a later mailbox turn. The ticket keeps that order. `tests/Server.Tests/PersistApplyTests.fs` has no timing assert on that return. `DbAgent.holdProjection` stays. These tests call it:

- ``a replayed node keeps its event time``
- ``DbAgent reload preserves node updateTime from projection``

``db bootstrap duplicate returns stored Change and rejects no-op`` in `tests/Server.Tests/DatabaseProjectionContractTests.fs` reads `graph.xmin` after `CoreMailboxApi.graphAtEvent`. That call waits until the queued projection has committed.

## Event time

In database mode `Database.stampPosted` reads `NodeUpdateTime.now` once. That reading stamps the nodes the applied ops touch. `Database.appendStampedEvent` writes that same reading into `events.recorded_at`.

These readers select `recorded_at` onto `Database.EventRow`:

- `events-all.sql`
- `events-after.sql`
- `event-by-submission.sql`

`Database.stampReplayed` applies that time to the nodes when a second Server replays the event. File mode does not set the stamp, so apply keeps the current time.

``DbAgent reload preserves node updateTime from projection`` holds the projection write, starts a second Server, then releases the write and starts a third Server. Both reloads match `recorded_at`.

``a replayed node keeps its event time`` holds the projection write, starts a second Server, and checks the node's `updateTime` against `recorded_at`.

## Settle

`PersistRequestStack.stop` waits for steps a live mailbox turn has claimed. The events-since turn claims those steps before it replies, so they push before the stack completes. Armed steps that no turn has claimed do not block `stop`.

Shutdown runs every queued step, then closes the gate, before `stop`. A closed gate is not waited on. A push after the stack completes drops the request.

``rebuildFromDocumentFiles aligns DB with on-disk document`` calls `PersistRequestStack.stop`, then reads the log. `settleRootPersisted` bounds each log read by the 2 second window.

## Check

`scripts/agent-test.sh --filter` for ``postEvent returns the stored start when that start stops at once``, ``rebuildFromDocumentFiles aligns DB with on-disk document``, `PersistApplyTests`, and `DbAgentTests` passed 39, failed 0, skipped 0.

Check: pass
