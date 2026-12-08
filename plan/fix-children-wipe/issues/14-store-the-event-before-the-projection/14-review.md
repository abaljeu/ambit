Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is the squash [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674) at `830c6c4f` on `staging`. That commit's tree matches the reviewed head `342eb199`.

One `applyEvent` call stores the event, then publishes the graph. `CoreMailboxLoop.replyPosted` arms the file step and `DbAgent.writeQueuedProjection` after that store returns Ok, then replies with the stored Event id. A later mailbox turn runs the armed steps. Alan accepted that order on 2026-12-08. The ticket keeps it. `tests/Server.Tests/PersistApplyTests.fs` has no timing assert on the return.

Reset order comes from [01 — The reset between Server tests can hang](plan/test-reset-hang/issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md). `ServerRunRegistry.finishWorkers` stops the actor pool, unblocks and joins parse, shuts down the mailbox, then unblocks and joins persist.

`PersistRequestStack.create` registers `PersistRequestStack.stop` as the persist unblock. `stop` calls `waitDeferred`, then `CompleteAdding`. `waitDeferred` returns when the pending count is 0 or the gate is closed.

`CoreMailboxLoop.armMailbox` posts `CoreQueue.Shutdown`. `CoreMailboxLoop.shutdownTurn` runs `drainDeferred`, then `releaseDeferred`, then replies. `releaseDeferred` closes the gate. The mailbox stop returns after that reply. Persist unblock starts after that return, so `waitDeferred` sees the closed gate.

`drainDeferred` runs each queued step on the mailbox thread before the gate closes. A step can push a persist request while the persist thread is still taking. The persist join comes after that push.

`MailboxHost.dispose` calls the same shutdown, then `PersistRequestStack.stop`, on one thread. The gate closes before `waitDeferred`.

`AgentRunnerFake.waitFakeStream` is outside this change. Both tests in `tests/Server.Tests/ResetBetweenTestsHangTests.fs` passed.

## 1. Standards

- **Hard.** `src/Server/Core/DbAgent.fs` grew from 695 lines to 801. [F# source](.agents/rules/fsharp-source.md) allows 800 lines or less. This change increased the file past that limit. The refactor round splits the file and keeps the same behavior.
- **Scan.** `python3 scripts/standards-scan.py --diff 830c6c4f^` exited 1 on that file-size line. Added lines have no line over 100 characters, no tab, and no `mutable` keyword. The measure list is bindings of 40 lines or under.
- **Judgement.** Argument Count. [Smell baseline](plan/context/SMELLS.md) flags more than four positional arguments. `Database.executeAppend` takes `connectionString`, `eventId`, `submissionId`, `json`, and `recordedAt`. `Database.stampPosted` takes `connectionString`, `stamp`, `event`, `ops`, and `state`.

## 2. Spec

- **All history kept.** `Database.clearEvents` stays on the recover path. The `events` table keeps rows at or before the checkpoint.
- **No history at startup.** `DbAgent.loadReconciled` still calls `DbAgentHistory.reconcileStartup`. The hot window stays the suffix after the checkpoint. `Database.stampReplayed` reads that suffix and stamps `updateTime` from `recorded_at`.
- **Old client catches up.** `DbAgent.eventsSince` still serves a Poll cursor from the hot window or the database.
- **Read on demand.** A cursor outside the hot window still reads the database through `DbAgentHistory.eventsSince`.
- **Decision 13 — Store the event before the projection.** `Database.appendStampedEvent` commits on its own connection inside the store step. `DbAgent.publishStoredChange` assigns `loaded.state` after that append returns Ok. A store Error returns from `DbAgent.storeThenPublish` before `publishStoredChange`. The live graph and the committed projection stay at the pre-post values.
- **Event time.** `Database.stampPosted` and `Database.appendStampedEvent` share one `Database.EventStamp` for the submission. `events-all.sql`, `events-after.sql`, and `event-by-submission.sql` select `recorded_at`. File mode leaves the stamp unset, so apply keeps the current time. The event payload has no time field.
- **Post returns after the store.** Process steps 16, 18, and 19. `CoreMailboxLoop.replyPosted` replies with the stored Event id. `CoreMailboxLoop.finishFileSteps` on a later turn runs the file step and `DbAgent.writeQueuedProjection`. Alan accepted the inspection of that order on 2026-12-08. ``a replayed node keeps its event time`` reads `posting.Result` after the projection hold has been entered and before the release. That test passed.
- **One stored Change.** ``a posted Change keeps the projection revision on the stored event id`` counts Change rows. That count rises by one. `graph.revision` equals the stored event id.
- **Extra — FileAgent acceptance id.** `FileAgent.accepted` reads `loaded.state.Value.eventId` before `FileAgent.processPostEvents` assigns `newState`. That id is the pre-post id. `DbAgent.acceptedFor` uses `pending.stateToStore.eventId`. `CoreMailboxLoop.replyPosted` replies with the stored Event id.
- **Extra — script mode.** `scripts/check-test.sh` changes from mode `100644` to mode `100755`. The ticket leaves that script unnamed.
- **Unnamed — EventStamp.** `Database.EventStamp` is a new public record with `submissionId` and `recordedAt`. The ticket names the `recorded_at` column and leaves the record unnamed.

## 3. Arch

- No findings. Section 4 startup and poll paths stay as written. `Database.stampReplayed` runs after `DbAgentHistory.reconcileStartup`. The write order sits outside those flows.

## 4. Tests

- **Run.** `scripts/agent-test.sh --filter` for `ResetBetweenTestsHangTests` and the tests this ticket names, plus ``postEvent returns the stored start when that start stops at once`` and ``rebuildFromDocumentFiles aligns DB with on-disk document``. Passed 11, Failed 0, Skipped 0. Duration 10 seconds. Log: `/tmp/ticket-14-tests.log`.
- **Reset.** ``reset between tests ends when a fake stream never completes`` and ``reset between tests names the test when a join hits its bound`` in `tests/Server.Tests/ResetBetweenTestsHangTests.fs` both passed. The fake stream ended. The bounded join named its test.
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` checks the error text, equal `eventId`, the child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` checks `graph.revision` equals the stored id, and that the Change row count rose by one.
- **Projection Error.** ``a failed projection after the stored event advances the graph and next edit writes both`` checks Ok from the first post, the live graph, the File flag, and both projection rows after the second post.
- **Store lookup Error.** ``a store Error before the append leaves nothing for the next edit to write`` checks the pre-post `eventId`, the first child absent, and the second child projected.
- **File-step Error.** ``a file step Error after a stored event still returns Ok`` checks Ok and the stored Event.
- **Replay time.** ``a replayed node keeps its event time`` holds the projection write, starts a second Server, and checks the node's `updateTime` against `recorded_at`.
- **Reload time.** ``DbAgent reload preserves node updateTime from projection`` in `tests/Server.Tests/DbAgentTests.fs` holds the projection write, checks a second Server, releases the write, and checks a third Server.
- **Stop path.** ``postEvent returns the stored start when that start stops at once`` in `tests/Server.Tests/CoreMailboxDoorTests.fs` and ``rebuildFromDocumentFiles aligns DB with on-disk document`` in `tests/Server.Tests/DbAgentTests.fs` both passed. Both reach `PersistRequestStack.stop`.
- **Helper.** `postBody`, `stateOf`, `addRootChild`, `requireOk`, and `fileUnderNewWorkspace` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedCredentials`, `eventRecordedAt`, and `nodeDbTime` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `DbAgent.holdProjection` lives in `src/Server/Core/DbAgent.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** [F# source](.agents/rules/fsharp-source.md) names `Map.toList graph.nodes` as a scan to avoid. The line is outside this ticket's write order. This ticket leaves the line.
