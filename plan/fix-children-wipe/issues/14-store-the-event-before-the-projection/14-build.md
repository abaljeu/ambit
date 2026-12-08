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
- ``a failed projection after a stored event advances the graph and the next edit writes both projections`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a store Error before the append leaves nothing for the next edit to write`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a file step Error after a stored event still returns Ok`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a post does not wait on the projection write`` in `tests/Server.Tests/PersistApplyTests.fs`

``a posted Change keeps the projection revision on the stored event id`` counts Change rows. The count rises by one. Notice rows from the file step stay out of that count.

``a failed projection after a stored event advances the graph and the next edit writes both projections`` expects Ok from the first post. The File `changedVersion` is the stored event id, and the log holds `NodeUnpersisted` for that File.

``a file step Error after a stored event still returns Ok`` makes the Notice append return Error. The post returns Ok with the stored Change.

``a post does not wait on the projection write`` holds `DbAgent.holdProjection`, posts a Change, and reads Ok with the stored event while `graph.revision` is still the pre-post value. After the hold releases, the projection revision is the stored event id.

``db bootstrap duplicate returns stored Change and rejects no-op`` in `tests/Server.Tests/DatabaseProjectionContractTests.fs` reads `graph.xmin` after `CoreMailboxApi.graphAtEvent`. That call waits until the queued projection has committed.

## Check

`scripts/agent-test.sh --filter` for `PersistApplyTests`, `DatabaseProjectionContractTests`, and ``DbAgent new process loads state from projection and changes after post`` passed 26, failed 0, skipped 0.

Check: pass
