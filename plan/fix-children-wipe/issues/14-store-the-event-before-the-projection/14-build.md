# 14 — Store the event before the projection build

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

## Order

One `applyEvent` call runs the effect, applies the graph in a local value, stores the event, then stores the graph.

`CoreMailboxAccess.applyEvent` takes the store step. `CoreEventDispatch.persist` passes `store`. `CoreEventDispatch.postEvent` runs the file step before it returns. The mailbox post uses `CoreEventDispatch.postEventDeferringFile` and does not.

On store Ok, `loaded.state` takes the post-edit graph. `DbAgent.rememberFresh` stashes the workspace list. `DbAgent.persistGraphProjection` then runs. A projection Error keeps the `PendingProjection`. The PlaceOrder reply is Ok with the stored event.

The post that returns the stored event then reads the log. After that read replies, the mailbox runs the file step. `DbAgent.graphAtEvent` flushes the stashed workspaces (`DbAgent.rememberWorkspaces`). `CoreEventDispatch.markAcceptedSpecials` runs. An Error from that step goes to the mailbox `onError` path and to `errors.log` as `FILE-STEP`. The post result stays Ok.

The next edit writes a pending projection first. A second failure of that write leaves the pending record in place.

A store Error leaves `loaded.state` and the projection at the pre-post values. No file step is armed.

The posted Change is one row. Persist notices are other rows. Those notices are written by the file step after the post returns.

## Tests

- ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a posted Change keeps the projection revision on the stored event id`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a failed projection after a stored event advances the graph and the next edit writes both projections`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a store Error before the append leaves nothing for the next edit to write`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a file step Error after a stored event still returns Ok`` in `tests/Server.Tests/PersistApplyTests.fs`

``a posted Change keeps the projection revision on the stored event id`` counts Change rows. The count rises by one. Notice rows from the file step stay out of that count.

``a failed projection after a stored event advances the graph and the next edit writes both projections`` expects Ok from the first post. The File `changedVersion` is the stored event id, and the log holds `NodeUnpersisted` for that File.

``a file step Error after a stored event still returns Ok`` makes the Notice append return Error. The post returns Ok with the stored Change.

## Check

`scripts/agent-test.sh --filter FullyQualifiedName~PersistApplyTests server` passed 14, failed 0, skipped 0.

`scripts/agent-test.sh --filter` for ``an edit logs NodeUnpersisted for its owning special``, ``ordinary edit posts NodeUnpersisted``, ``a graph-only change logs no NodeUnpersisted``, and ``dispatch takes the graph-only round from origin Parse`` passed 4, failed 0, skipped 0.

Check: pass
