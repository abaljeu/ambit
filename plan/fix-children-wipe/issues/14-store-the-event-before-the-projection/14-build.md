# 14 — Store the event before the projection build

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

## Order

One `applyEvent` call runs the effect, applies the graph in a local value, stores the event, then stores the graph.

`CoreMailboxAccess.applyEvent` takes the store step. `CoreEventDispatch.persist` passes `store`. `persistNew` calls `store` on its own only for an event with no ops.

On store Ok, `loaded.state` takes the post-edit graph and `rememberWorkspaces` runs. `persistGraphProjection` then runs. A projection Error keeps the `PendingProjection` and the post returns Ok with the stored event. `markAcceptedSpecials` runs from that Ok. A changed File is flagged for persistence.

The next edit writes that pending projection first. A second failure of that write leaves the pending record in place. That edit is stored. Its projection is folded into the same pending record. The failed write is not tried again in that post.

A store Error leaves `loaded.state` and the projection at the pre-post values.

The posted Change is one row. Persist notices are other rows.

## Tests

- ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a posted Change keeps the projection revision on the stored event id`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a failed projection after a stored event advances the graph and the next edit writes both projections`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a store Error before the append leaves nothing for the next edit to write`` in `tests/Server.Tests/PersistApplyTests.fs`

``a posted Change keeps the projection revision on the stored event id`` counts Change rows. The count rises by one. Notice rows from the file step stay out of that count.

``a failed projection after a stored event advances the graph and the next edit writes both projections`` expects Ok from the first post. The File `changedVersion` is the stored event id, and the log holds `NodeUnpersisted` for that File.

## Check

`scripts/agent-test.sh --filter` for the four named tests passed 4, failed 0, skipped 0.

`scripts/agent-test.sh` with no arguments passed 64, failed 0, skipped 0.

Check: pass
