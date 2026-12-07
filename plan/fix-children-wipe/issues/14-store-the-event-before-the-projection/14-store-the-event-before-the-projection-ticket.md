# 14 — Store the event before the projection
**Status**: defined
One job: The Server writes each event to the log before it commits the projection. A failed append leaves the projection and the graph unchanged. Alan's write-order rule, Decision 12 in [Fix children wipe](../../project.md), is the reason.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[ ] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` calls `persist`, then `store`.
[ ] `CoreEventDispatch.persist` calls `CoreMailboxAccess.applyEvent` when the event has ops.
[ ] `DbAgent.coreMailboxAccess` in `src/Server/Core/DbAgent.fs` binds `applyEvent` to `processPostEvents` and binds `appendEvent` to `appendPersistedEvent`.
[ ] `DbAgent.processPostEvents` calls `applyBatch`, then `finishAppliedPostChange` when the event id advances.
[ ] `DbAgent.applyOneEvent` calls `ChangeAmendment.applyPosted` and puts `Ev.withOps` on the confirmation list before `commitPostChange`.
[ ] `DbAgent.commitPostChange` calls `persistGraphProjection`, then assigns `loaded.state`.
[ ] `DbAgent.persistGraphProjection` calls `DatabaseProjection.plan` and `DatabaseProjection.persistWithTx`, then commits that transaction.
[ ] `CoreEventDispatch.store` calls `withConfirmedOps`, then `commit`, which calls `appendEvent`.
[ ] `CoreEventDispatch.withConfirmedOps` stores the ops from the confirmation list when those ops differ from the prepared event.
[ ] `CoreEventDispatch.commit` returns the stored event when `tryStored` finds that submission id.
[ ] `DbAgent.writePersistedEvent` calls `Database.appendEvent` on a new connection. That write auto-commits. It shares no transaction with the projection.

### Tests

[ ] ``DbAgent applyEvent applies Ev Ops without leftover Change`` in `tests/Server.Tests/PersistApplyTests.fs` calls `applyEvent`, then `appendEvent`, on the handlers.
[ ] ``CoreEventDispatch persist apply does not copy Ev to leftover Change`` in `tests/Server.Tests/PersistApplyTests.fs` posts through `CoreMailboxApi.postEvent` on a FileAgent host.
[ ] ``StartActor persist Error does not keep Ev in mailbox log`` in `tests/Server.Tests/PersistHandlersRestoreTests.fs` wraps `appendEvent` so the wrapper returns Error.
[ ] `postBody` and `stateOf` in `tests/Server.Tests/PersistApplyTests.fs` post one event and read the graph.
[ ] `admittedHostDb` in `tests/Server.Tests/TestBackend.fs` hosts `DbAgent.persist` on a real connection string.
[ ] No test fails an append of a posted Change and checks that `graph.revision` and the live graph stay at the pre-post values.

### Reference

[ ] [Size limit](plan/context/size-limit.md) allows 8 source files and 4 tests. This ticket changes 2 source files and adds 2 tests.
[ ] Code trace: [14 — Store the event before the projection, write-ticket scope](../../reports/14-store-the-event-before-the-projection-scope.md).

## Do not load

[ ] `FileAgent.processPostEvents` in `src/Server/Core/FileAgent.fs` stays as it is. It writes no SQL projection.
[ ] `src/Server/Core/CoreMsg.fs` stays as it is.
[ ] The startup sweep, `ProjectionOwnershipRepair`, and the production orphan query stay out of this ticket.
[ ] [Unlimited event history](../../spec.md) stays as it is.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. When a scope report for the ticket already exists, apply this step only to the lines that Existing scope report in Cursor scope names.
2. [ ] Change `CoreEventDispatch.persistNew` so `store` appends the confirmed event before `DbAgent.persistGraphProjection` commits.
3. [ ] Change `DbAgent.commitPostChange` so `persistGraphProjection` runs only after that append succeeds. On append Error, `loaded.state` stays at the value from before this post, and the projection transaction does not commit.
4. [ ] Expand `tests/Server.Tests/PersistApplyTests.fs` with the two facts in Outputs. The event is appended once.

## Outputs

[ ] `src/Server/Core/CoreEventDispatch.fs`
[ ] `src/Server/Core/DbAgent.fs`
[ ] `tests/Server.Tests/PersistApplyTests.fs` — add these tests:
  - ``a failed append leaves the projection and the graph unchanged``
  - ``a posted Change keeps the projection revision on the stored event id``

## Stop when

[ ] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs. A new member on `CoreMailboxAccess` is that stop.
[ ] Stop when the edit contradicts Decision 12 in the project file.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``a failed append leaves the projection and the graph unchanged``
  - `tests/Server.Tests`: ``a posted Change keeps the projection revision on the stored event id``
[ ] All executed tests pass.
[ ] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
