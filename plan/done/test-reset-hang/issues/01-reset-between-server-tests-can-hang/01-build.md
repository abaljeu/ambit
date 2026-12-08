# 01 — The reset between Server tests can hang build

Ticket: [01 — The reset between Server tests can hang](01-reset-between-server-tests-can-hang-ticket.md)

## Cause

[ ] The confirmed cause is a cleared fake stream that keeps polling.
[ ] [Agent runner](../../../../../src/CloudAgents/AgentRunner.fs) `streamUntilComplete` calls [Agent runner fake](../../../../../src/CloudAgents/AgentRunnerFake.fs) `streamFake` with no `withFlight` while a fake handler is set.
[ ] `streamFake` calls `waitFakeStream`.
[ ] `waitFakeStream` sleeps and calls itself while `interruption` is empty.
[ ] `pastDeadline` was false for `MaxWaitMs` of `None`. [Run agent actor](../../../../../src/Server/RunAgentActor.fs) `complete` passes `MaxWaitMs = None`.
[ ] `trySet` accepts `setFake None` while that stream runs, because `inFlight` stays 0. The clear empties the cancelled set, the stored events, and the handler.
[ ] A later `AgentRunner.cancel` sees an empty handler and calls the live cancel, so `cancelFake` does not run.
[ ] The red test ``reset between tests ends when a fake stream never completes`` failed after 2 seconds with `fake stream still polling after the fake was cleared`.
[ ] A separate probe started 32 of those polls, then `Task.Run` finished inside 3 seconds (the fact passed in 43 ms). A free worker was still available. That probe was removed after the run.
[ ] [Server test reset](../../../../../src/Server/ServerTestReset.fs) `resetBetweenTests` calls [Server run registry](../../../../../src/Server/ServerRunRegistry.fs) `stopAll`.
[ ] `stopAll` reaches `finishWorkers`, and the parse join called `thread.Join()` with no timeout. `waitOutstanding` called `task.Wait()` with no timeout.
[ ] The reported hang had that parse join waiting while `waitFakeStream` held thread-pool workers. The parse thread does not call `waitFakeStream`. The join waits for as long as the parse thread has not returned.

## Change

[ ] Agent runner fake: 30 insertions, 9 deletions.
[ ] Agent runner: 3 insertions. Public `fakeStreamPollCount`.
[ ] Server run registry: 146 insertions, 34 deletions.
[ ] [Reset between tests hang tests](../../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs): new file, 85 lines.
[ ] [Server test project](../../../../../tests/Server.Tests/Gambol.Server.Tests.fsproj): 1 insertion.
[ ] Source file count: 5. Planning files are outside that count.

## Bounds

[ ] `fakeStreamCapMs` is 30000. `pastDeadline` uses it when `MaxWaitMs` is `None`. A passed `Some` value stays that limit.
[ ] A successful `trySet` or `trySetStream` bumps `seamGeneration`. `interruption` ends the stream with `RunCancelled` when the generation differs.
[ ] `resetBoundMs` is 8000. Each pool stop, parse unblock, parse join, mailbox shutdown, persist unblock, persist join, host stop, and background task uses that bound.
[ ] The failure text is `reset between tests timed out in '<test>' while waiting for <what>`.
[ ] The `<what>` labels are `actor pool stop`, `parse unblock`, `parse join`, `mailbox shutdown`, `persist unblock`, `persist join`, `host stop`, and `background task`.
[ ] The `<test>` text is the outermost method on the stack whose assembly name ends with `.Tests`.

## Tests

[ ] ``reset between tests ends when a fake stream never completes`` leaves a fake stream with `MaxWaitMs` of `None`, waits until `fakeStreamPollCount` moves, clears the fake, and requires the stream thread to finish inside 2 seconds. It then registers that thread as the parse join and calls `resetTestDatabase`.
[ ] ``reset between tests names the test when a join hits its bound`` registers a parse join that blocks, calls `stopAll`, and requires the message to name this test and `parse join`.

## Runs

[ ] Red run of ``reset between tests ends when a fake stream never completes``: Failed 1. Message: `fake stream still polling after the fake was cleared`. Duration 2 seconds.
[ ] Probe `probe pool still runs while cleared fake streams poll`: Passed 1. Duration 43 ms. Removed after the run.
[ ] Green run of `ResetBetweenTestsHangTests`: Passed 2, Failed 0. Duration 8 seconds.
[ ] `scripts/agent-test.sh` with no arguments: [CloudAgents tests](../../../../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs) passed 18. `ResetBetweenTestsHangTests` passed 2. Failed 0.
[ ] One full suite started as pid 4936 and log `/tmp/ambit-full-suite-20261208-190440.log`. It was stopped during startup. It has no pass, fail, or hang result.
[ ] No other full-suite run was started.

## Check

Check: fail: the full suite was not run.
