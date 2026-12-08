# 14 — Store the event before the projection

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [14 — Store the event before the projection](14-review.md)

STOP: full suite stuck in PersistRequestStack.waitDeferred during dispose of ``postEvent returns the stored start when that start stops at once``. Not AgentRunnerFake.waitFakeStream.

## 1. Change

[x] `makeFileStep` builds a `FileStep`.
[x] `deliverFileStep` takes that `FileStep`.
[x] `afterPersist` takes that `FileStep` and calls `runFileStep`.
[x] The post path returns the stored event with the acceptance.
[x] `TestBackend.eventRecordedAt`, `TestBackend.graphRevision`, and `TestBackend.nodeDbTime` are the shared readers. `dbTime` stays private in `tests/Server.Tests/TestBackend.fs`.
[x] `tests/Server.Tests/PersistApplyTests.fs` uses those readers. Its private copies are gone.
[x] `tests/Server.Tests/DbAgentTests.fs` uses those readers. Its private copies are gone.
[x] `Database.executeAppend` has five arguments.
[x] `Database.stampPosted` has five arguments.

## 2. Hard finding

[x] The review Hard finding is the `let` line of the failed-projection test in `tests/Server.Tests/PersistApplyTests.fs`.
[x] That `let` line is ``a failed projection after the stored event advances the graph and next edit writes both``.
[x] That `let` line is 100 characters.
[x] The ticket and `14-build.md` use that name.

## 3. Suite

[x] The focused filter `PersistApplyTests|DbAgentTests|CoreLoopNoticeTests|PersistThreadTests|CoreMailboxDoorTests|DatabaseProjectionContractTests` passed 107, failed 0, skipped 0.
[x] The full suite is running. Parent pid 4398 is `bash -c full_suite`. Child pid 4403 is `dotnet test`. Child pids 4429, 4430, and 4431 are MSBuild. Child pid 4514 is vstest. Child pid 4527 is testhost.
[x] The log `/tmp/ambit-full-suite-20261208-181428.log` is 991 bytes. Its mtime is 2026-12-08 18:14:31 UTC.
[x] `pg_stat_activity` on `gambol_test` shows server background processes. It shows no client query.
[x] The live test is ``postEvent returns the stored start when that start stops at once`` in `tests/Server.Tests/CoreMailboxDoorTests.fs`. `dumpobjgcrefs` on the live `withHost` box names that body.
[x] `CoreMailboxDoorTests.withHost` is inside `finally` on `CoreMailboxApi.dispose`.
[x] Two `dotnet-stack report -p 4527` samples name the same frames. The suite pids stay running.

Test thread, OS thread `0x12ba`, LWP 4794:

```
System.Threading.Monitor.Wait
Gambol.Server.PersistRequestStack.waitDeferred
Gambol.Server.PersistRequestStack.stop
Gambol.Server.FileAgentModule.startPersist
Gambol.Server.FileAgentModule.createWithDependencies
Gambol.Server.MailboxHostModule.dispose
Gambol.Server.CoreMailboxApi.dispose
Gambol.Server.Tests.CoreMailboxDoorTests.withHost
```

Persist thread `gambol-persist`, OS thread `0x12b8`, LWP 4792:

```
System.Threading.Monitor.Wait
System.Collections.Concurrent.BlockingCollection.Take
Gambol.Server.PersistRequestStack.takeUntilStop
Gambol.Server.FileAgentModule.join
Gambol.Server.PersistThread.loop
```

`dotnet-stack` produced those names. `gdb -batch -ex "thread apply all bt" -p 4527` then `detach` produced native `libcoreclr` frames. A search of the managed stacks for `AgentRunnerFake.waitFakeStream` returns no frame.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
