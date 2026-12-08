Check: fail: the full suite stays on ``rebuildFromDocumentFiles aligns DB with on-disk document``.

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is `origin/staging...HEAD` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3`, [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). The reviewed code is `eda33f54`. The merge base is `b32f2a78`. The `origin/staging` tip is `ec093a69`.

One `applyEvent` call runs in this order:

- `CoreEventDispatch.persist` passes `store` into `CoreMailboxAccess.applyEvent`.
- `DbAgent.processPostEvents` builds the next graph in a local value.
- `DbAgent.storeThenPublish` calls that store step. The step is `CoreEventDispatch.withConfirmedOps`, then `CoreEventDispatch.commit`, then `Database.appendStampedEvent` on its own connection.
- On store Ok, `DbAgent.publishStoredChange` assigns `loaded.state` and appends the `PendingProjection` to `projectionQueue`.
- `CoreEventDispatch.deliverFileStep` schedules the file step and returns the stored Event.
- `CoreMailboxLoop.replyPosted` schedules `writeProjection` and replies with the stored Event id.
- `CoreMailboxApi.postEvents` returns when its `eventsSince` read replies.
- `CoreMailboxLoop.finishFileSteps` then runs the file step, then `DbAgent.writeQueuedProjection`.
- A projection Error is appended to `errors.log` as `PROJECTION-WRITE`. `DbAgent.keepFailedProjection` keeps the record. The next `writeQueuedProjection` writes that record first.
- On store Error, `DbAgent.storeThenPublish` returns before `DbAgent.publishStoredChange`. `loaded.state` and the committed projection stay at the pre-post values.
- In database mode `Database.stampPosted` reads the clock once. That reading stamps the nodes the ops touch. `append-event.sql` writes the same reading into `events.recorded_at`. `Database.stampReplayed` applies that column when a second Server replays the event.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The limit break is the Hard item. The measure list is bindings of 40 lines or under. The scan printed no file-size break. `src/Client/View.fs` `preserveEditCaret` and `savedEditCaret` are under 40 lines and sit outside the three-dot diff. `src/Server/Core/DbAgent.fs` is 800 lines.
- **Hard.** `tests/Server.Tests/PersistApplyTests.fs` ``a failed projection after a stored event advances the graph and the next edit writes both projections`` is 114 characters on the `let` line. [F# source](../../../../.agents/rules/fsharp-source.md) says 100 characters or less per line on source code. The Outputs name is 101 characters. The `let` line keeps that name.
- **Judgement.** Argument Count. [Smell baseline](../../../../plan/context/SMELLS.md) flags more than four positional arguments. `CoreEventDispatch.deliverFileStep` takes six. `CoreEventDispatch.afterPersist` takes five. `FileStep` already holds `context`, `skipFile`, `completed`, and `accepted`. `Database.executeAppend` takes five. `Database.stampPosted` takes five.
- **Judgement.** Duplicated Code. `dbTime` and `recordedAt` are the same two functions in `tests/Server.Tests/PersistApplyTests.fs` and `tests/Server.Tests/DbAgentTests.fs`. Each opens a connection, runs `SELECT recorded_at FROM events WHERE event_id = @id`, and rounds with `NodeUpdateTime.toDbPrecision`.

## 2. Spec

- **All history kept.** Startup still leaves rows at or before the checkpoint in the `events` table. `Database.clearEvents` stays on the recover path.
- **No history at startup.** `DbAgent.loadReconciled` still calls `DbAgentHistory.reconcileStartup`. The hot window stays the suffix after the checkpoint. `Database.stampReplayed` reads that suffix and stamps `updateTime` from `recorded_at`.
- **Old client catches up.** `DbAgent.eventsSince` still serves a Poll cursor from the hot window or the database.
- **Read on demand.** A cursor outside the hot window still reads the database through `DbAgentHistory.eventsSince`.
- **Decision 13 — Store the event before the projection.** `Database.appendStampedEvent` commits on its own connection inside the store step. `DbAgent.publishStoredChange` assigns `loaded.state` after that append returns Ok. `DbAgent.writeQueuedProjection` runs after the post reply. A store Error returns from `DbAgent.storeThenPublish` before `publishStoredChange`. The local graph is dropped. The live graph and the committed projection stay at the pre-post values.
- **Event time.** `Database.stampPosted` and `Database.appendStampedEvent` share one `Database.EventStamp` for the submission. `events-all.sql`, `events-after.sql`, and `event-by-submission.sql` select `recorded_at`. File mode leaves the stamp unset, so apply keeps the current time. The event payload has no time field. `schema.sql` already has `recorded_at`.
- **One stored Change.** ``a posted Change keeps the projection revision on the stored event id`` counts Change rows. That count rises by one. Notice rows stay out of the count. `graph.revision` equals the stored event id. The order-guard trigger rejects an `events` insert when `graph.revision` is already at or past the new id.
- **Extra — prepared id and stored id.** `CoreEventDispatch.prepare` assigns `EventLog.nextId`. `DbAgent.applyOneEvent` stores that id on the graph. `CoreEventDispatch.appendNew` assigns `EventLog.nextId` again. `persistNew` calls `catchUpNextId` before `prepare`, and the file step waits until after the post, so the two ids match on that path.
- **Extra — FileAgent accepted id.** `FileAgent.accepted` reads `loaded.state.Value.eventId` before `FileAgent.processPostEvents` assigns `newState`. That accepted id is the pre-post id. `DbAgent.acceptedFor` uses `pending.stateToStore.eventId`. `CoreMailboxLoop.replyPosted` replies with the stored Event id.
- **Extra — script mode.** `scripts/check-test.sh` changes from mode `100644` to mode `100755`. The ticket leaves that script unnamed.
- **Unnamed — EventStamp.** `Database.EventStamp` is a new public record with `submissionId` and `recordedAt`. The ticket names the `recorded_at` column and leaves the record unnamed.

## 3. Arch

- No findings. Section 4 flow paths stay as written. `DbAgent.loadReconciled` still loads the projection, the tip, and the suffix, then `EventLog.recoverOnInvalid`. The Poll read stays `DbAgent.eventsSince`. `Database.stampReplayed` runs after `DbAgentHistory.reconcileStartup`. The write order sits outside those flows.

## 4. Tests

- **Suite.** `scripts/check-test.sh 2921` prints `STILL_RUNNING` and `/tmp/ambit-full-suite-20261208-144221.log`. The log shows the build and one skip, ``Change.upload structure persistence preserves existing file mtime``. The runner's last retained stats are ExecutedTests 230, Passed 229, Skipped 1. The active test stays ``rebuildFromDocumentFiles aligns DB with on-disk document``.
- **Stall.** That test in `tests/Server.Tests/DbAgentTests.fs` calls `CoreDoor.postEvents`, then `PersistFilling.dispose` (`stopPersist`), then `settleRootPersisted`. `settleRootPersisted` calls `CoreMailboxApi.getEventsSince`. The read stays outstanding, so the 2 second `Assert.Fail` stays unreached. No Postgres backend is connected.
- **Reload.** The runner left ``DbAgent reload preserves node updateTime from projection`` while Passed was 220, and the next retained stats show Passed 224. That test returned before the stall.
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` checks the error text, equal `eventId`, the child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` installs `orderGuardInstall`. The test checks `graph.revision` equals the stored id, and that the Change row count rose by one.
- **Projection Error.** ``a failed projection after a stored event advances the graph and the next edit writes both projections`` checks Ok from the first post, the live graph at or past the stored id, `changedVersion` equal to that id, a `NodeUnpersisted` row for the File, an unchanged projection revision, and an empty `nodes` row. After the second post it checks Ok, both rows, and the write list `[first; second]`.
- **Store lookup Error.** ``a store Error before the append leaves nothing for the next edit to write`` checks the pre-post `eventId`, the first child absent from the live graph and from `nodes`, and the second child projected.
- **File-step Error.** ``a file step Error after a stored event still returns Ok`` makes `appendEvent` return Error for a Notice. The test checks Ok and the stored Event.
- **Deferred projection.** ``a post does not wait on the projection write`` holds `DbAgent.holdProjection`, checks the post is complete and `graph.revision` is still the pre-post value, then releases the write and checks the projection holds the Change.
- **Replay time.** ``a replayed node keeps its event time`` holds the projection write, starts a second Server, and checks the node's `updateTime` against `recorded_at`.
- **Reload time.** ``DbAgent reload preserves node updateTime from projection`` holds the projection write, checks a second Server, releases the write, checks the live graph and `graph.revision`, then checks a third Server. Both reloads compare `updateTime` with `recorded_at`.
- **Handlers.** `cannedHandlers` in `tests/Server.Tests/TestBackend.fs`, `applyPersisted` in `tests/Server.Tests/PersistThreadTests.fs`, and `accessors` in `tests/Server.Tests/CoreLoopNoticeTests.fs` take the store argument. `CoreMailboxLoop.failedPersist` takes it too.
- **Helper.** `postBody`, `stateOf`, `eventsOf`, `addRootChild`, `appendRootChild`, `requireOk`, `execSql`, `scalar`, `projectionRevision`, `eventRowCount`, `changeRowCount`, `nodeStored`, `projectionWrites`, `hostWithAppend`, `hostWithFirstStoreLookup`, `fileUnderNewWorkspace`, `fixtureSql`, `orderGuardInstall`, `projectionFailInstall`, `dbTime`, and `recordedAt` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedChanges`, `admittedCredentials`, and `testCaller` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `host`, `getState`, `getStateFrom`, `encodeChangeBatch`, `settleRootPersisted`, `dbTime`, `recordedAt`, `nodeTime`, and `graphRevision` live in `tests/Server.Tests/DbAgentTests.fs`.
- **Helper.** `DbAgent.holdProjection` lives in `src/Server/Core/DbAgent.fs`.
- **Helper.** `Database.getConnection` lives in `src/Server/Database.fs`.

## 5. Miss

- **Hung test.** ``rebuildFromDocumentFiles aligns DB with on-disk document`` in `tests/Server.Tests/DbAgentTests.fs`. `CoreMailboxLoop.replyPosted` replies with the stored Event, and `CoreMailboxLoop.dispatchItem` calls `finishFileSteps` after that reply. `CoreMailboxApi.postEvents` completes on that reply. The test then calls `stopPersist` and `settleRootPersisted`. `settleRootPersisted` calls `CoreMailboxApi.getEventsSince`. That read stays outstanding. The full suite stays on this test. Passed stays 229.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** F# source names `Map.toList graph.nodes` as a scan to avoid. The line is outside this diff. This ticket leaves the line.

## Fix brief

Make ``rebuildFromDocumentFiles aligns DB with on-disk document`` return. The post reply and `finishFileSteps` share one mailbox turn. `stopPersist` joins the persist thread. `getEventsSince` waits for a later turn. The read has to complete, and the 2 second settle check has to run.

Read:

- `tests/Server.Tests/DbAgentTests.fs`: ``rebuildFromDocumentFiles aligns DB with on-disk document``, `settleRootPersisted`
- `src/Server/Core/CoreMailboxApi.fs`: `postEvents`, `postEvent`, `getEventsSince`
- `src/Server/Core/CoreMailboxLoop.fs`: `replyPosted`, `dispatchItem`, `finishFileSteps`
- `src/Server/Core/MailboxHost.fs`: `postForReplies`, `postMailboxAndAsyncReply`
- `src/Server/Core/DbAgent.fs`: `createLoaded` `stopPersist`, `publishStoredChange`, `writeQueuedProjection`
- `src/Server/Core/PersistThread.fs`: `startPacedPersist`, `postWhenBound`
- `src/Server/Core/PersistRequestStack.fs`: `stop`, `takeUntilStop`

The test helpers for that change:

- `host`, `encodeChangeBatch`, `settleRootPersisted`, and `getStateFrom` in `tests/Server.Tests/DbAgentTests.fs`
- `admittedChanges`, `requireDbConnStr`, and `resetTestDatabase` in `tests/Server.Tests/TestBackend.fs`
