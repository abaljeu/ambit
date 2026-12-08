# 14 — Store the event before the projection
**Status**: build
One job: The Server writes each event to the log before it commits the projection. A failed append leaves the projection and the graph unchanged. Alan's write-order rule, Decision 13 in [Fix children wipe](../../project.md), is the reason.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[x] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` calls `persist`, then `store`.
[x] `CoreEventDispatch.persist` calls `CoreMailboxAccess.applyEvent` when the event has ops.
[x] `DbAgent.coreMailboxAccess` in `src/Server/Core/DbAgent.fs` binds `applyEvent` to `processPostEvents` and binds `appendEvent` to `appendPersistedEvent`.
[x] `DbAgent.processPostEvents` calls `applyBatch`, then `finishAppliedPostChange` when the event id advances.
[x] `DbAgent.applyOneEvent` calls `ChangeAmendment.applyPosted` and puts `Ev.withOps` on the confirmation list before `commitPostChange`.
[x] `DbAgent.commitPostChange` calls `persistGraphProjection`, then assigns `loaded.state`.
[x] `DbAgent.persistGraphProjection` calls `DatabaseProjection.plan` and `DatabaseProjection.persistWithTx`, then commits that transaction.
[x] `CoreEventDispatch.store` calls `withConfirmedOps`, then `commit`, which calls `appendEvent`.
[x] `CoreEventDispatch.withConfirmedOps` stores the ops from the confirmation list when those ops differ from the prepared event.
[x] `CoreEventDispatch.commit` returns the stored event when `tryStored` finds that submission id.
[x] `DbAgent.writePersistedEvent` calls `Database.appendEvent` on a new connection. That write auto-commits. It shares no transaction with the projection.

### Tests

[x] ``DbAgent applyEvent applies Ev Ops without leftover Change`` in `tests/Server.Tests/PersistApplyTests.fs` calls `applyEvent`, then `appendEvent`, on the handlers.
[x] ``CoreEventDispatch persist apply does not copy Ev to leftover Change`` in `tests/Server.Tests/PersistApplyTests.fs` posts through `CoreMailboxApi.postEvent` on a FileAgent host.
[x] ``StartActor persist Error does not keep Ev in mailbox log`` in `tests/Server.Tests/PersistHandlersRestoreTests.fs` wraps `appendEvent` so the wrapper returns Error.
[x] `postBody` and `stateOf` in `tests/Server.Tests/PersistApplyTests.fs` post one event and read the graph.
[x] `admittedHostDb` in `tests/Server.Tests/TestBackend.fs` hosts `DbAgent.persist` on a real connection string.
[x] No test fails an append of a posted Change and checks that `graph.revision` and the live graph stay at the pre-post values.

### Reference

[x] [Size limit](plan/context/size-limit.md) allows 8 source files and 4 tests. This ticket changes 5 source files and 4 test files.
[x] Code trace: [14 — Store the event before the projection, write-ticket scope](../../reports/14-store-the-event-before-the-projection-scope.md).

## Do not load

[x] The startup sweep, `ProjectionOwnershipRepair`, and the production orphan query stay out of this ticket.
[x] [Unlimited event history](../../spec.md) stays as it is.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. When a scope report for the ticket already exists, apply this step only to the lines that Existing scope report in Cursor scope names.
2. [x] Change `CoreEventDispatch.persistNew` so `store` appends the confirmed event before `DbAgent.persistGraphProjection` commits.
3. [x] Change `DbAgent.commitPostChange` so `persistGraphProjection` runs only after that append succeeds. On append Error, `loaded.state` stays at the value from before this post, and the projection transaction does not commit.
4. [x] Expand `tests/Server.Tests/PersistApplyTests.fs` with the two facts in Outputs. The event is appended once.
5. [x] Change `DbAgent.commitPostChange` so that after the append succeeds, `loaded.state` takes the post-edit graph even when `persistGraphProjection` returns Error. The event is in the log, so the live graph and `graph.revision` follow it.
6. [x] On a projection Error after a successful append, keep the `PendingProjection`. The next edit writes that pending projection before its own. A projection write that fails again stays pending; nothing retries on its own.
7. [x] Change `DbAgent.stashPendingProjection` to take the `PendingProjection` record instead of six positional arguments.
8. [x] One post runs in this order inside one `applyEvent` call: run the effect, apply to the graph, store the event, store the graph.
  - `CoreMailboxAccess.applyEvent` in `src/Server/Core/CoreMsg.fs` takes the store step as an argument. `CoreEventDispatch.persist` passes `store` (`withConfirmedOps`, then `commit`).
  - `DbAgent` computes the new graph in a local value, calls the store step with the confirmed ops, and only on Ok sets `loaded.state` and writes the projection.
  - On a store Error the computed graph is dropped. `loaded.state` and the projection stay at the pre-post values.
  - `CoreEventDispatch.persistNew` no longer calls `store` after `persist` for an event with ops.
9. [x] Remove the stash that carries a graph from `persist` to `appendEvent`. The only `PendingProjection` kept between posts is the one from step 6: its event is stored and its projection write failed.
10. [x] `FileAgent`'s `applyEvent` calls the store step after its apply, in the same order. `CoreMailboxLoop.failedPersist` and the test handlers in `TestBackend.fs`, `PersistThreadTests.fs` and `CoreLoopNoticeTests.fs` take the new argument.
11. [x] Add ``a store Error before the append leaves nothing for the next edit to write`` to `tests/Server.Tests/PersistApplyTests.fs`. It makes `findSubmissionEvent` return Error on the first post, then posts a second Change and checks that the projection holds only the second Change.
12. [x] Once the event is stored, the post runs the file step (`markAcceptedSpecials`, `rememberWorkspaces`) whether or not the projection write succeeds. A changed File graph is flagged for persistence regardless of the database.
13. [x] A projection write failure is not an error. The post returns Ok with the stored event. This holds for the post's own projection and for the pending projection the next edit writes first. Only an Error before or during the event store fails the post.
14. [x] In ``a posted Change keeps the projection revision on the stored event id``, check that the `events` row count rose by exactly one, instead of filtering rows by the stored id.
15. [x] Extend ``a failed projection after a stored event advances the graph and the next edit writes both projections``: the first post returns Ok, and its File is flagged for persistence.
16. [x] Persist is async. The post waits only for the event store. Once the event is stored, the post returns Ok with the stored event and does not wait on the file step (`markAcceptedSpecials`, `rememberWorkspaces`); that step runs after the post returns, and an Error from it goes to the error log and never reaches the post.
17. [x] Add ``a file step Error after a stored event still returns Ok`` to `tests/Server.Tests/PersistApplyTests.fs`. It makes the file step return Error on a posted Change and checks that the post returns Ok with the stored event.
18. [x] The projection write is async too. The post waits only for the event store, then returns Ok with the stored event. The projection write runs after the reply, in event order. A failed projection write goes to the error log and stays pending, and the next edit's projection write writes it first.
19. [x] Add ``a post does not wait on the projection write`` to `tests/Server.Tests/PersistApplyTests.fs`. It holds the projection write, posts a Change, and checks that the post returns Ok with the stored event before that write runs. Then it releases the write and checks that the projection holds the Change.
20. [x] In database mode, a node's `updateTime` comes from its event's time, held in the existing `events.recorded_at` column (Alan 2026-12-08). The post picks the time once, and `append-event.sql` writes it into `recorded_at` instead of letting the column default to NOW(). The Database event readers (`events-all.sql`, `events-after.sql`, `event-by-submission.sql`) also select `recorded_at` and expose it as the event's time. The live apply and a replay of that event both stamp the node with it, so two Servers that apply the same event give the node the same `updateTime`. No schema migration, and no time field in the event payload. File mode keeps stamping with the current time, since its log holds no time.
21. [x] Change ``DbAgent reload preserves node updateTime from projection`` in `tests/Server.Tests/DbAgentTests.fs` so it holds whether or not the queued projection write has landed when the second Server starts.
22. [x] Add ``a replayed node keeps its event time`` to `tests/Server.Tests/PersistApplyTests.fs`. It posts a NewNode, holds the projection write, starts a second Server that replays the event, and checks that the node's `updateTime` equals the event's `recorded_at`.

## Outputs

[x] `src/Server/Core/CoreEventDispatch.fs`
[x] `src/Server/Core/DbAgent.fs`
[x] `src/Server/Core/CoreMsg.fs`
[x] `src/Server/Core/FileAgent.fs`
[x] `src/Server/Core/CoreMailboxLoop.fs`
[x] `src/Server/Database.fs` and `src/Server/Sql/append-event.sql`, `events-all.sql`, `events-after.sql`, `event-by-submission.sql`: the event's time from `recorded_at`
[x] `tests/Server.Tests/DbAgentTests.fs`: ``DbAgent reload preserves node updateTime from projection``
[x] `tests/Server.Tests/TestBackend.fs`, `tests/Server.Tests/PersistThreadTests.fs`, `tests/Server.Tests/CoreLoopNoticeTests.fs`: the new `applyEvent` argument
[x] `tests/Server.Tests/PersistApplyTests.fs` — add these tests:
  - ``a failed append leaves the projection and the graph unchanged``
  - ``a posted Change keeps the projection revision on the stored event id``
  - ``a failed projection after a stored event advances the graph and the next edit writes both projections``
  - ``a store Error before the append leaves nothing for the next edit to write``
  - ``a file step Error after a stored event still returns Ok``
  - ``a post does not wait on the projection write``
  - ``a replayed node keeps its event time``

## Stop when

[x] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs and Outputs.
[ ] Stop when the edit contradicts Decision 13 in the project file.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``a failed append leaves the projection and the graph unchanged``
  - `tests/Server.Tests`: ``a posted Change keeps the projection revision on the stored event id``
  - `tests/Server.Tests`: ``a failed projection after a stored event advances the graph and the next edit writes both projections``
  - `tests/Server.Tests`: ``a store Error before the append leaves nothing for the next edit to write``
  - `tests/Server.Tests`: ``a file step Error after a stored event still returns Ok``
  - `tests/Server.Tests`: ``a post does not wait on the projection write``
  - `tests/Server.Tests`: ``a replayed node keeps its event time``
  - `tests/Server.Tests`: ``DbAgent reload preserves node updateTime from projection``
[x] All executed tests pass.
[x] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
