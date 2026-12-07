# 14 — Store the event before the projection build

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

## Order

One `applyEvent` call runs the effect, applies the graph in a local value, stores the event, then stores the graph.

`CoreMailboxAccess.applyEvent` takes the store step. `CoreEventDispatch.persist` passes `store` (`withConfirmedOps`, then `commit`). `persistNew` calls `store` on its own only for an event with no ops.

`DbAgent` calls that store step with the confirmed ops. On store Error the computed graph is dropped. `loaded.state` and the projection stay at the pre-post values.

On store Ok, `loaded.state` takes the post-edit graph and `persistGraphProjection` runs. On projection Error the stashed `PendingProjection` stays. That stash is the one kept between posts. Its event is already stored. The next edit writes that projection before its own. A second failure of that write fails the next edit.

`FileAgent` calls the store step after its apply, then sets the live graph.

The posted Change is appended once.

## Tests

- ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a posted Change keeps the projection revision on the stored event id`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a failed projection after a stored event advances the graph and the next edit writes both projections`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a store Error before the append leaves nothing for the next edit to write`` in `tests/Server.Tests/PersistApplyTests.fs`

The fourth test returns Error from `findSubmissionEvent` on the first post's store lookup. The second post's projection holds only the second Change.

## Check

`scripts/agent-test.sh --filter` for each named test passed 1, failed 0, skipped 0.

`scripts/agent-test.sh` with no arguments passed 64, failed 0, skipped 0.

Check: pass
