# 14 — Store the event before the projection

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [14 — Store the event before the projection](14-review.md)

Check: fail: Server pid 4398 ended with MSBUILD MSB4166 and the log has no Passed, Failed, or Skipped count. The testhost hung in ``postEvent returns the stored start when that start stops at once``.

## 1. Change

[x] `CoreEventDispatch.makeFileStep` builds the `FileStep` record.
[x] `CoreEventDispatch.deliverFileStep` and `CoreEventDispatch.afterPersist` take that record.
[x] `CoreEventDispatch.afterPersist` calls `CoreEventDispatch.runFileStep`.
[x] The post path keeps the order Alan accepted on 2026-12-08 in ticket process step 19. The review Miss is that the projection write can start before the post task is complete. This refactor leaves that order.
[x] The timing test ``a post does not wait on the projection write`` stays removed.
[x] `dbTime`, `eventRecordedAt`, `graphRevision`, and `nodeDbTime` live in `tests/Server.Tests/TestBackend.fs`.
[x] `PersistApplyTests` and `DbAgentTests` call those helpers.
[x] ``a failed projection after the stored event advances the graph and next edit writes both`` is the test name. The `let` line in `tests/Server.Tests/PersistApplyTests.fs` is 100 characters.
[x] `Database.executeAppend` and `Database.stampPosted` still take five arguments.

## 2. Hard finding

[x] The review Hard line was `tests/Server.Tests/PersistApplyTests.fs` at 114 characters.
[x] That `let` line is now 100 characters.

## 3. Suite

[x] The focused filter `PersistApplyTests|DbAgentTests|CoreLoopNoticeTests|PersistThreadTests|CoreMailboxDoorTests|DatabaseProjectionContractTests` passed 107, failed 0, skipped 0.
[x] The suite command is `bash -c full_suite`, pid 4398. `full_suite` runs `dotnet test tests/Server.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1`, then `dotnet test tests/Shared.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1`.
[x] `scripts/check-test.sh 4398` printed `DONE` and `/tmp/ambit-full-suite-20261208-181428.log`.
[x] The log ends `MSBUILD : error MSB4166: Child node "4" exited prematurely.`
[x] The log has no Passed, Failed, or Skipped count. The log stops in the Server project.
[x] Before that exit, testhost pid 4527 was hung in ``postEvent returns the stored start when that start stops at once``. `CoreMailboxDoorTests.withHost` was in `CoreMailboxApi.dispose`. `PersistRequestStack.waitDeferred` waited while the persist thread stayed in `PersistRequestStack.takeUntilStop`.
[x] Threads 4794 and 4792 were blocked at 18:21 UTC. The 18:29 UTC dump of pid 4527 shows 4794 in `PersistRequestStack.waitDeferred` and 4792 in `PersistRequestStack.takeUntilStop`. `gambol_test` had no client query. The log stayed 991 bytes until the exit line. The run began at 18:14:28 UTC.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] `CoreEventDispatch.makeFileStep` is 5 lines.
[x] `CoreEventDispatch.afterPersist` is 4 lines.
[x] `CoreEventDispatch.deliverFileStep` is 7 lines.
