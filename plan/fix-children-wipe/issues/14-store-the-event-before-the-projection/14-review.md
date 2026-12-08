Check: fail: ``DbAgent reload preserves node updateTime from projection`` reads the store while the projection write is still outstanding.

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is `origin/staging...HEAD` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3`, [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). The reviewed code is `704df7e4`.

One `applyEvent` call runs in this order:

- `CoreEventDispatch.persist` passes `store` into `CoreMailboxAccess.applyEvent`.
- `DbAgent.processPostEvents` builds the next graph in a local value.
- `DbAgent.storeThenPublish` calls that store step. The step is `CoreEventDispatch.withConfirmedOps`, then `CoreEventDispatch.commit`, then `Database.appendEvent` on its own connection.
- On store Ok, `DbAgent.publishStoredChange` assigns `loaded.state` and appends the `PendingProjection` to `projectionQueue`.
- `CoreEventDispatch.deliverFileStep` schedules the file step and returns the stored Event.
- `CoreMailboxLoop.replyPosted` schedules `writeProjection` and replies with the stored Event id.
- `CoreMailboxApi.postEvents` returns when its `eventsSince` read replies.
- `CoreMailboxLoop.finishFileSteps` then runs the file step, then `DbAgent.writeQueuedProjection`.
- A projection Error is appended to `errors.log` as `PROJECTION-WRITE`. `DbAgent.keepFailedProjection` keeps the record. The next `writeQueuedProjection` writes that record first.
- On store Error, `DbAgent.storeThenPublish` returns before `DbAgent.publishStoredChange`. `loaded.state` and the committed projection stay at the pre-post values.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The limit break is the Hard item. The measure list is bindings of 40 lines or under. The scan printed no file-size break. `src/Client/View.fs` `preserveEditCaret` and `savedEditCaret` are under 40 lines and sit outside the three-dot diff.
- **Hard.** `tests/Server.Tests/PersistApplyTests.fs` line 642 is 114 characters. [F# source](../../../../.agents/rules/fsharp-source.md) says 100 characters or less per line on source code. The Outputs name ``a failed projection after a stored event advances the graph and the next edit writes both projections`` is 101 characters. The `let` line keeps that name.

## 2. Spec

- **Write before the projection.** `DbAgent.writePersistedEvent` calls `Database.appendEvent` on its own connection. That write auto-commits. `DbAgent.writeQueuedProjection` calls `DbAgent.runProjection` after the store step has returned Ok and after the post reply.
- **Failed append.** `DbAgent.storeThenPublish` returns the store Error before `DbAgent.publishStoredChange`. `loaded.state` and the committed projection stay at the pre-post values.
- **Store lookup Error.** `CoreEventDispatch.commit` returns the `tryStored` Error before `CoreEventDispatch.appendNew`. `DbAgent.storeThenPublish` drops the local graph.
- **Projection Error.** `DbAgent.publishStoredChange` assigns `loaded.state` and queues the record. `DbAgent.writeQueuedProjection` logs `PROJECTION-WRITE` and `DbAgent.keepFailedProjection` keeps the record. The next write runs `DbAgent.runProjection` on that record before the new one. A second failure leaves the combined record pending.
- **File step.** `CoreMailboxLoop.replyPosted` uses `CoreEventDispatch.postEventDeferringFile`. The reply returns the stored Event. `CoreMailboxLoop.finishFileSteps` runs `CoreEventDispatch.runFileStep` on the following turn, after that turn's read replies. `DbAgent.logUnhandledException` appends a file-step Error to `errors.log` as `FILE-STEP` when the agent has a data directory.
- **Decision 13 — Store the event before the projection.** The append is the first durable write. `DbAgent.validatePostChange` and `FileAgent.validatePostChange` validate. `DbAgent.persistLiveChange` checks that the persist stack is bound. The live graph is assigned in `DbAgent.publishStoredChange` after the append returns Ok.
- **Unlimited event history.** The four spec stories stay on the startup and poll paths. The diff leaves `DbAgent.loadReconciled` and `DbAgent.eventsSince` on those paths.
- **Extra — prepared id and stored id.** `CoreEventDispatch.prepare` assigns `EventLog.nextId`. `DbAgent.applyOneEvent` stores that id on the graph. `CoreEventDispatch.appendNew` assigns `EventLog.nextId` again. The mailbox runs one post at a time, and the file step waits until after the post, so the two ids match on that path. ``a posted Change keeps the projection revision on the stored event id`` checks that match.
- **Extra — FileAgent accepted id.** `FileAgent.accepted` reads `loaded.state.Value.eventId` before `FileAgent.processPostEvents` assigns `newState`. That accepted id is the pre-post id. `DbAgent.acceptedFor` uses `pending.stateToStore.eventId`. `CoreMailboxLoop.replyPosted` replies with the stored Event id.
- **Unnamed — FileStep and LaterStep.** `CoreEventDispatch.FileStep` and `CoreMailboxEvents.LaterStep` are new internal types. The ticket names the file-step behavior and the deferred projection and leaves both types unnamed.

## 3. Arch

- No findings. Section 4 flow paths (`DbAgent.loadReconciled` startup and the Poll read) stay as written. The write order sits outside those flows.

## 4. Tests

- **Suite.** `scripts/check-test.sh 2939` printed `DONE` and `/tmp/ambit-full-suite-20261208-131519.log`. Server failed, so that script stopped before Shared. Shared then ran with `AMBIT_FULL_SUITE=1`.
- **Server.** Passed 815, failed 1, skipped 1, total 817. The failure is ``DbAgent reload preserves node updateTime from projection``. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** Passed 1952, failed 0, skipped 4, total 1956.
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` checks the error text, equal `eventId`, the child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` installs `orderGuardInstall`. The trigger rejects the `events` insert when `graph.revision` is at or past the new id. The test checks `graph.revision` equals the stored id, and that the Change row count rose by one.
- **Projection Error.** ``a failed projection after a stored event advances the graph and the next edit writes both projections`` checks Ok from the first post, the live graph at or past the stored id, `changedVersion` equal to that id, a `NodeUnpersisted` row for the File, an unchanged projection revision, and an empty `nodes` row. After the second post it checks Ok, both rows, and the write list `[first; second]`.
- **Store lookup Error.** ``a store Error before the append leaves nothing for the next edit to write`` checks the pre-post `eventId`, the first child absent from the live graph and from `nodes`, and the second child projected.
- **File-step Error.** ``a file step Error after a stored event still returns Ok`` makes `appendEvent` return Error for a Notice. The test checks Ok and the stored Event.
- **Deferred projection.** ``a post does not wait on the projection write`` holds `DbAgent.holdProjection`, checks the post is complete and `graph.revision` is still the pre-post value, then releases the write and checks the projection holds the Change.
- **Reload.** ``DbAgent reload preserves node updateTime from projection`` in `tests/Server.Tests/DbAgentTests.fs` fails. Detail is in Miss.
- **Helper.** `postBody`, `stateOf`, `eventsOf`, `addRootChild`, `appendRootChild`, `requireOk`, `execSql`, `scalar`, `projectionRevision`, `eventRowCount`, `changeRowCount`, `nodeStored`, `projectionWrites`, `hostWithAppend`, `hostWithFirstStoreLookup`, `fileUnderNewWorkspace`, `fixtureSql`, `orderGuardInstall`, and `projectionFailInstall` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedChanges`, and `admittedCredentials` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `host`, `getState`, and `encodeChangeBatch` live in `tests/Server.Tests/DbAgentTests.fs`.
- **Helper.** `DbAgent.holdProjection` lives in `src/Server/Core/DbAgent.fs`.
- **Helper.** `Database.getConnection` lives in `src/Server/Database.fs`.

## 5. Miss

- **Failing test.** ``DbAgent reload preserves node updateTime from projection`` in `tests/Server.Tests/DbAgentTests.fs`. `getState` calls `admittedHostDb`, which calls `CoreMailbox.host`, so the post and the read use two mailboxes. `CoreMailboxApi.postEvents` returns when `eventsSince` replies. `CoreMailboxLoop.finishFileSteps` runs `DbAgent.writeQueuedProjection` after that reply. `DbAgent.create` for the second Server loads through `DbAgent.loadReconciled` and `DbAgentHistory.reconcileStartup` while that write is still outstanding. `EventLog.recoverOnInvalid` replays the Change. `Op.apply` handles `Op.NewNode` with `Node.Create`, and that sets `updateTime` from `NodeUpdateTime.now()`. The suite expected `2026-12-08T13:16:00.0844890Z` and read `2026-12-08T13:16:00.1049100Z`. A second run expected `2026-12-08T13:27:10.1281090Z` and read `2026-12-08T13:27:10.2392610Z`.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** F# source names `Map.toList graph.nodes` as a scan to avoid. The line is outside this diff. This ticket leaves the line.

## Fix brief

Change `tests/Server.Tests/DbAgentTests.fs` ``DbAgent reload preserves node updateTime from projection``. Keep one `MailboxHost` from `admittedHostDb` for the post and the following `graphAtEvent`. Call `DbAgent.create` for the second Server after that `graphAtEvent` returns. `CoreMailboxLoop.finishFileSteps` on that host runs `DbAgent.writeQueuedProjection` before the next message, so the load reads the committed `updateTime`. Leave the projection write after the post reply. ``a post does not wait on the projection write`` stays.

Read:

- `tests/Server.Tests/DbAgentTests.fs`: `host`, `getState`, ``DbAgent reload preserves node updateTime from projection``
- `tests/Server.Tests/TestBackend.fs`: `admittedHostDb`, `admittedChanges`
- `src/Server/Core/CoreMailboxApi.fs`: `postEvents`, `acceptedFromIds`
- `src/Server/Core/CoreMailboxLoop.fs`: `replyPosted`, `finishFileSteps`, `dispatchItem`
- `src/Server/Core/DbAgent.fs`: `publishStoredChange`, `writeQueuedProjection`, `loadReconciled`
- `src/Server/Core/DbAgentHistory.fs`: `reconcileStartup`
- `src/Shared/EventLog.fs`: `recoverOnInvalid`
- `src/Shared/History.fs`: `Op.apply` for `Op.NewNode`

The test helpers for that change:

- `host`, `getState`, and `encodeChangeBatch` in `tests/Server.Tests/DbAgentTests.fs`
- `admittedHostDb`, `admittedChanges`, `requireDbConnStr`, and `resetTestDatabase` in `tests/Server.Tests/TestBackend.fs`
