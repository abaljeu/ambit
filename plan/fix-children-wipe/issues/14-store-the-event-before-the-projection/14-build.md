# 14 — Store the event before the projection build

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

## Order

`CoreEventDispatch.persistNew` confirms the ops in memory. `store` then appends that confirmed event.

`DbAgent.commitPostChange` runs `persistGraphProjection` only after that append succeeds. On append Error, `loaded.state` stays at the pre-post value, and the projection transaction does not commit.

The posted Change is appended once.

## Tests

- ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs`
- ``a posted Change keeps the projection revision on the stored event id`` in `tests/Server.Tests/PersistApplyTests.fs`

The second test installs a before-insert guard. The guard rejects the insert when `graph.revision` is already at or past the new event id.

## Check

`scripts/agent-test.sh --filter` for ``a failed append leaves the projection and the graph unchanged`` passed 1, failed 0, skipped 0.

`scripts/agent-test.sh --filter` for ``a posted Change keeps the projection revision on the stored event id`` passed 1, failed 0, skipped 0.

`scripts/agent-test.sh` with no arguments passed 34, failed 0, skipped 0.

Check: pass
