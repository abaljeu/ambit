# 14 — Store the event before the projection build

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

## Order

`CoreEventDispatch.persistNew` confirms the ops in memory. `store` then appends that confirmed event.

`DbAgent.commitPostChange` runs `persistGraphProjection` only after that append succeeds. On append Error, `loaded.state` stays at the pre-post value, and the projection transaction does not commit.

On projection Error after that append, `loaded.state` takes the post-edit graph. The stashed `PendingProjection` stays. The next edit writes that projection before its own. A second failure of that write fails the next edit.

`DbAgent.stashPendingProjection` takes the `PendingProjection` record.

The posted Change is appended once.

## Tests

- ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a posted Change keeps the projection revision on the stored event id`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a failed projection after a stored event advances the graph and the next edit writes both projections`` in `tests/Server.Tests/PersistApplyTests.fs`

The third test rejects the first graph upsert. The live graph holds the first node at the stored event id. The projection revision stays at the pre-post value. The second post commits that projection, then the projection for the second Change.

## Check

`scripts/agent-test.sh --filter` for the three named tests passed 3, failed 0, skipped 0.

`scripts/agent-test.sh` with no arguments passed 35, failed 0, skipped 0.

Check: pass
