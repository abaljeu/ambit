# [14 — Store the event before the projection](../issues/14-store-the-event-before-the-projection/14-store-the-event-before-the-projection-ticket.md) — write-ticket scope

### Signatures

[ ] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` has type `Context -> Caller -> Ev -> Result<Ev * CoreChangesAccepted option, string>`.
[ ] `CoreEventDispatch.store` in `src/Server/Core/CoreEventDispatch.fs` has type `Context -> CoreChangesAccepted option -> Ev -> Result<Ev, string>`.
[ ] `CoreEventDispatch.persist` in `src/Server/Core/CoreEventDispatch.fs` has type `Context -> Ev -> bool -> Result<CoreChangesAccepted option, string>`.
[ ] `CoreEventDispatch.withConfirmedOps` in `src/Server/Core/CoreEventDispatch.fs` has type `Ev -> CoreChangesAccepted -> Ev`.
[ ] `CoreEventDispatch.postEvent` in `src/Server/Core/CoreEventDispatch.fs` has type `Context -> Caller -> Ev -> Result<Ev * CoreChangesAccepted option, string>`.
[ ] `CoreEventDispatch.appendNew` in `src/Server/Core/CoreEventDispatch.fs` has type `Context -> Ev -> Result<Ev, string>`.
[ ] `CoreEventDispatch.commit` in `src/Server/Core/CoreEventDispatch.fs` has type `Context -> Ev -> Result<Ev, string>`.
[ ] `DbAgent.commitPostChange` in `src/Server/Core/DbAgent.fs` has type `LoadedPersist -> bool -> Ev list -> GraphAtEvent -> Ev list -> bool -> Result<CoreChangesAccepted, string>`.
[ ] `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` has type `LoadedPersist -> GraphAtEvent -> Ev list -> Result<unit, string>`.
[ ] `DbAgent.processPostEvents` in `src/Server/Core/DbAgent.fs` has type `LoadedPersist -> Ev list -> bool -> Result<CoreChangesAccepted, string>`.
[ ] `DbAgent.appendPersistedEvent` in `src/Server/Core/DbAgent.fs` has type `LoadedPersist -> Ev -> Result<unit, string>`.
[ ] `DbAgent.writePersistedEvent` in `src/Server/Core/DbAgent.fs` has type `LoadedPersist -> Ev -> Result<unit, string>`.
[ ] `Database.appendEvent` in `src/Server/Database.fs` has type `string -> int -> Guid -> string -> Task`.
[ ] `DatabaseProjection.plan` in `src/Server/DatabaseProjection.fs` has type `Graph -> EventId -> Ev list -> ProjectionPatch`.
[ ] `DatabaseProjection.persistWithTx` in `src/Server/DatabaseProjection.fs` has type `IDbTransaction -> Graph -> ProjectionPatch -> Task`.
[ ] `CoreMailboxAccess.applyEvent` in `src/Server/Core/CoreMsg.fs` has type `Ev -> bool -> Result<CoreChangesAccepted, string>`.
[ ] `CoreMailboxAccess.appendEvent` in `src/Server/Core/CoreMsg.fs` has type `Ev -> Result<unit, string>`.

### Match sites

[ ] `CoreEventDispatch.postEvent` in `src/Server/Core/CoreEventDispatch.fs` calls `persistNew` when `tryStored` returns `Ok None`.
[ ] `CoreMailboxLoop.replyPosted` in `src/Server/Core/CoreMailboxLoop.fs` calls `CoreEventDispatch.postEvent` after `editEvent` or `MailboxLog.eventFromPlacedOrder` builds the `Ev`.
[ ] `CoreMailboxLoop.placeOrder` in `src/Server/Core/CoreMailboxLoop.fs` routes `Order.Change` with `ChangeOrigin.Edit` through `replyEdit` to `replyPosted`, and routes `Order.Change` with `ChangeOrigin.Parse`, `Order.Undo`, and `Order.Redo` through `replyPlaced` to `replyPosted`.
[ ] `CoreMailboxApi.acceptOne` in `src/Server/Core/CoreMailboxApi.fs` calls `MailboxHost.postPlacedOrder`, which reaches `placeOrder` and `replyPosted` for placed orders.
[ ] `CoreMailboxApi.postEvent` in `src/Server/Core/CoreMailboxApi.fs` calls `acceptOne`, then reloads the stored `Ev` from the mailbox log.
[ ] `CoreMailboxApi.postEvents` and `CoreMailboxApi.postMailboxChange` in `src/Server/Core/CoreMailboxApi.fs` call `postPrepared`, which posts each placed order through the same mailbox path as `acceptOne`.
[ ] `CoreDoor.postEvents` in client tests reaches `CoreEventDispatch.postEvent` through `CoreMailboxApi.postEvents` or `postMailboxChange` on an admitted door.
[ ] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` calls `prepare`, then `persist`, then `store`, then `markAcceptedSpecials` on success.
[ ] `CoreEventDispatch.persist` in `src/Server/Core/CoreEventDispatch.fs` calls `context.persist.applyEvent completed skipFile` when the posted `Ev` has ops.
[ ] `CoreEventDispatch.store` in `src/Server/Core/CoreEventDispatch.fs` calls `withConfirmedOps` when `persist` returned `Some`, then calls `commit`, which calls `appendNew`, which calls `context.persist.appendEvent`.
[ ] `DbAgent.coreMailboxAccess` in `src/Server/Core/DbAgent.fs` binds `applyEvent` to `processPostEvents` with one event and binds `appendEvent` to `appendPersistedEvent`.
[ ] `DbAgent.processPostEvents` in `src/Server/Core/DbAgent.fs` calls `applyBatch`, then `finishAppliedPostChange` when `newState.eventId` advances.
[ ] `DbAgent.applyBatch` in `src/Server/Core/DbAgent.fs` folds `applyOneEvent` and returns reversed `confirmations` before any `commitPostChange` call.
[ ] `DbAgent.applyOneEvent` in `src/Server/Core/DbAgent.fs` calls `ChangeAmendment.applyPosted` and pushes `Ev.withOps event appliedOps` onto `confirmations`.
[ ] `DbAgent.finishAppliedPostChange` in `src/Server/Core/DbAgent.fs` calls `commitPostChange`, which calls `persistGraphProjection` before assigning `loaded.state.Value`.
[ ] `DbAgent.appendPersistedEvent` in `src/Server/Core/DbAgent.fs` calls `writePersistedEvent`, which calls `Database.appendEvent` on its own connection after `persistGraphProjection` may already have committed.
[ ] `FileAgent.processPostEvents` in `src/Server/Core/FileAgent.fs` updates `loaded.state.Value` in memory and does not call `DatabaseProjection` or `persistGraphProjection`.
[ ] `runOrdinaryEdit` in `tests/Server.Tests/CoreMailboxDoorTests.fs` calls `CoreEventDispatch.postEvent` with a canned `CoreEventDispatch.Context`.
[ ] ``dispatch takes the graph-only round from origin Parse`` in `tests/Server.Tests/Issue41CoreMailboxTests.fs` calls `CoreEventDispatch.postEvent` directly on a canned context.

### Existing tests

[ ] ``DbAgent applyEvent applies Ev Ops without leftover Change`` in `tests/Server.Tests/PersistApplyTests.fs` calls `handlers.applyEvent` then `handlers.appendEvent` through `applyThenAppend` and asserts graph text and a single accepted event.
[ ] ``CoreEventDispatch persist apply does not copy Ev to leftover Change`` in `tests/Server.Tests/PersistApplyTests.fs` calls `CoreMailboxApi.postEvent` and asserts graph text, stored ops, and log entries through `CoreMailboxApi.graphAtEvent` and `CoreMailboxApi.getEventsSince`.
[ ] ``FileAgent applyEvent applies Ev Ops without leftover Change`` in `tests/Server.Tests/PersistApplyTests.fs` documents the same apply-then-append handler order for FileAgent as the DbAgent test.
[ ] ``CoreChangesDoor builds Ev at postEvent and persists its Graph Ops`` in `tests/Server.Tests/Issue41CoreMailboxTests.fs` posts through `CoreDoor.postEvents` and reads graph and history after acceptance.
[ ] ``CoreMailboxApi.postEvent appends an Ev that eventsSince returns`` in `tests/Server.Tests/CoreMailboxDoorTests.fs` posts one `Ev` and asserts the mailbox log contains it.
[ ] ``Failed write keeps the edit`` in `tests/Server.Tests/DbAgentFailureTests.fs` posts through `CoreDoor.postEvents` with a live database agent and asserts in-memory graph state after success; it does not read `graph.revision` or assert append-before-projection order.
[ ] ``StartActor persist Error does not keep Ev in mailbox log`` in `tests/Server.Tests/PersistHandlersRestoreTests.fs` wraps `appendEvent` to fail for `Order.StartActor` and asserts the actor body is absent from history; it does not assert SQL projection or live graph revision.
[ ] No test in `tests/` fails `Database.appendEvent` or `DbAgent.appendPersistedEvent` on a posted Change and asserts the SQL projection revision and live `GraphAtEvent` stay at the pre-post values.

### Copy-from

[ ] `stateOf` and `postBody` in `tests/Server.Tests/PersistApplyTests.fs` post one `Ev` through `CoreMailboxApi.postEvent` and read `GraphAtEvent` through `CoreMailboxApi.graphAtEvent`.
[ ] `admittedHostDb` in `tests/Server.Tests/TestBackend.fs` builds a mailbox host over `DbAgent.persist` for end-to-end posts with a real connection string.
[ ] `applyThenAppend` in `tests/Server.Tests/PersistApplyTests.fs` exercises `CoreMailboxAccess.applyEvent` and `appendEvent` in sequence on test handlers.
[ ] `Database.appendEvent` calls in `tests/Server.Tests/DbAgentStartupLogTests.fs` seed the `events` table directly with `requireDbConnStr` and `resetTestDatabase`.
[ ] `scalar` and `scalar<int>` queries on `graph.revision` in `tests/Server.Tests/DatabaseProjectionContractTests.fs` read SQL projection revision after a write.

### write-ticket

[ ] Source files this slice would change: `src/Server/Core/CoreEventDispatch.fs` to run event append before the projection commit while still running `prepare`, in-memory apply for confirmed ops, and `markAcceptedSpecials` after both succeed.
[ ] Source files this slice would change: `src/Server/Core/DbAgent.fs` to split in-memory `applyBatch` from `persistGraphProjection` so `appendPersistedEvent` can run between them and a failed append leaves `loaded.state` and committed SQL projection unchanged.
[ ] Source files this slice would change: `src/Server/Core/CoreMsg.fs` only if the reorder needs a new or split `CoreMailboxAccess` member because `applyEvent` today commits the projection inside `processPostEvents` before `persistNew` reaches `appendEvent`.
[ ] Tests this slice would add or change: one new test in `tests/Server.Tests/PersistApplyTests.fs` using `admittedHostDb`, `requireDbConnStr`, and `resetTestDatabase` posts one Change and asserts the `events` row exists while `SELECT revision FROM graph WHERE singleton = 1` still matches the pre-post revision, then after the post completes the revision matches the stored event id.
[ ] Tests this slice would add or change: one new test in the same file wraps `appendEvent` on a Db host built with a real connection string to return `Error`, posts one Change, and asserts `graph.revision`, live `CoreMailboxApi.graphAtEvent`, and `events` row count match the pre-post snapshot.
[ ] `withConfirmedOps`: the stored payload can differ from the prepared `Ev` because `DbAgent.applyOneEvent` runs `ChangeAmendment.applyPosted` during `applyBatch` before `commitPostChange`, places amended ops on `confirmations`, and `store` calls `withConfirmedOps` before `appendNew`.