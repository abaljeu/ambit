# 01 — The reset between Server tests can hang build

Ticket: [01 — The reset between Server tests can hang](01-reset-between-server-tests-can-hang-ticket.md)

## Cause

[ ] The confirmed cause is a cleared fake stream that keeps polling.
[ ] [Agent runner](../../../../src/CloudAgents/AgentRunner.fs) `streamUntilComplete` calls [Agent runner fake](../../../../src/CloudAgents/AgentRunnerFake.fs) `streamFake` with no `withFlight` while a fake handler is set.
[ ] `streamFake` calls `waitFakeStream`.
[ ] `waitFakeStream` sleeps and calls itself while `interruption` is empty.
[ ] `pastDeadline` was false for `MaxWaitMs` of `None`. [Run agent actor](../../../../src/Server/RunAgentActor.fs) `complete` passes `MaxWaitMs = None`.
[ ] `trySet` accepts `setFake None` while that stream runs, because `inFlight` stays 0. The clear empties the cancelled set, the stored events, and the handler.
[ ] A later `AgentRunner.cancel` sees an empty handler and calls the live cancel, so `cancelFake` does not run.
[ ] The red test ``reset between tests ends when a fake stream never completes`` failed after 2 seconds with `fake stream still polling after the fake was cleared`.
[ ] A separate probe started 32 of those polls, then `Task.Run` finished inside 3 seconds (the fact passed in 43 ms). A free worker was still available. That probe was removed after the run.
[ ] [Server test reset](../../../../src/Server/ServerTestReset.fs) `resetBetweenTests` calls [Server run registry](../../../../src/Server/ServerRunRegistry.fs) `stopAll`.
[ ] `stopAll` reaches `finishWorkers`, and the parse join called `thread.Join()` with no timeout. `waitOutstanding` called `task.Wait()` with no timeout.
[ ] The reported hang had that parse join waiting while `waitFakeStream` held thread-pool workers. The parse thread does not call `waitFakeStream`. The join waits for as long as the parse thread has not returned.

## Change

[ ] This build edits `testsMethodName` in `ServerRunRegistry.fs`: 11 insertions, 1 deletion.
[ ] [Reset between tests hang tests](../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs): 28 insertions. New test ``reset between tests names the test after the test method returns``.
[ ] Source file count for this build: 2. Planning files are outside that count.
[ ] The refactor step still owns `raiseIfAny` and the repeated stop code in `finishWorkers`.

## Bounds

[ ] `fakeStreamCapMs` is 30000. `pastDeadline` uses it when `MaxWaitMs` is `None`. A passed `Some` value stays that limit.
[ ] A successful `trySet` or `trySetStream` bumps `seamGeneration`. `interruption` ends the stream with `RunCancelled` when the generation differs.
[ ] `resetBoundMs` is 8000. Each pool stop, parse unblock, parse join, mailbox shutdown, persist unblock, persist join, host stop, and background task uses that bound.
[ ] The failure text is `reset between tests timed out in '<test>' while waiting for <what>`.
[ ] The `<what>` labels are `actor pool stop`, `parse unblock`, `parse join`, `mailbox shutdown`, `persist unblock`, `persist join`, `host stop`, and `background task`.
[ ] The `<test>` text is the outermost usable method whose assembly name ends with `.Tests`.
[ ] `usableTestName` still rejects `.ctor`, `.cctor`, a name that contains `MoveNext`, and a name that starts with `<`.
[ ] When the method name contains `MoveNext`, `nameBeforeAt` takes the declaring type's text before the last `@`. `usableTestName` must accept that text.
[ ] A stack dump of an F# `task` before the first await has the test method and `MoveNext`. The method is the older frame, so the method name wins.
[ ] After `Task.Yield`, the `.Tests` frame is `MoveNext` on `reset between tests names the test after the test method returns@91`.
[ ] The state machine type name is the function that contains the `task` expression, then `@`, then the line. A helper that contains the expression supplies the helper's name, and the stack then has no separate test name.
[ ] After that state machine has returned, the stack cannot name the test. The walk uses the next usable `.Tests` method, so `Dispose` stays the name when `DrainWhenDisposedHandler.Dispose` is that frame.

## Tests

[ ] ``reset between tests ends when a fake stream never completes`` leaves a fake stream with `MaxWaitMs` of `None`, waits until `fakeStreamPollCount` moves, clears the fake, and requires the stream thread to finish inside 2 seconds. It then registers that thread as the parse join and calls `resetTestDatabase`.
[ ] ``reset between tests names the test when a join hits its bound`` registers a parse join that blocks, calls `stopAll`, and requires the message to name this test and `parse join`.
[ ] ``reset between tests names the test after the test method returns`` yields, registers a parse join that blocks, calls `stopAll`, and requires the timeout sentence to name this test and `parse join`.

## Runs

[ ] Red run of ``reset between tests names the test after the test method returns``: Failed 1. Message: `reset between tests timed out in 'unknown test' while waiting for parse join`. Duration 8 seconds.
[ ] Green run of `ResetBetweenTestsHangTests`: Passed 3, Failed 0. Duration 16 seconds. Command: `scripts/agent-test.sh --filter FullyQualifiedName~ResetBetweenTestsHangTests server`.
[ ] The ticket's Full suite item stays open.

## Check

Check: pass
