# 01 — The reset between Server tests can hang

**Status:** done
**Type:** bug-fixing
**Blocked by:** None — can start immediately

## Context

The Server test suite sometimes hangs in the reset between tests. In one full-suite run, the test ``production events door replies unknown actor`` in [Test actor command error tests](../../../../../tests/Server.Tests/TestActorCommandErrorTests.fs) stopped inside `ServerTestReset.resetBetweenTests`, and `AgentRunnerFake.waitFakeStream` was on the stack. Two other full runs of the same code passed that test, so the hang is intermittent. An earlier full run on another host also stalled in `ServerTestReset.resetBetweenTests` while the Parse thread join waited and `AgentRunnerFake.waitFakeStream` held thread-pool workers.

One guess is not yet checked: a fake agent-runner stream that an earlier test started sometimes never completes, and the reset between tests then waits for it forever. The build confirms or refutes this guess and finds the real cause.

## Rules

- **No endless reset** — The reset between tests cannot wait forever. Every wait it makes either finishes or ends after a bound.
- **Loud failure** — When a wait in the reset reaches its bound, the run fails with a message that names the wait. Example: `reset between tests timed out while waiting for parse join`. Alan decided on 2026-12-08 that the message does not name the test. The test runner already reports which test failed, and the stack walk was fragile. This settles the review Partial finding about naming.
- **Fake stream ends** — A fake agent-runner stream always ends: with a result, with a cancel, or with a timeout. It does not poll forever.
- **Cause recorded** — The build writes the cause it found in `01-build.md`. If the guess above is wrong, the build says what the real cause is.
- **Product unchanged** — The Server's behavior outside tests stays the same. The fix touches test support and the fake agent runner only, unless the cause is in product code. If it is, the build stops and reports before changing product code.
- **Size** — This ticket changes at most about 10 distinct source files. Planning files do not count.

## Where the code is

1. **The reset** — [Server test reset](../../../../../src/Server/ServerTestReset.fs) `resetBetweenTests` calls `ServerRunRegistry.stopAll`, then `DatabaseSetup.resetAgentCacheForTest`, then `Database.resetStoredTables`. `resetTestDatabase` in [Test backend](../../../../../tests/Server.Tests/TestBackend.fs) forwards to it. `createClientForDir` in the same file calls `resetTestDatabase`, and ``production events door replies unknown actor`` starts with `createClientForDir`.
2. **Stopping background work** — [Server run registry](../../../../../src/Server/ServerRunRegistry.fs) `stopAll` calls `drainBackground`, which calls `finishWorkers`, then stops the hosts and calls `waitOutstanding`. `finishWorkers` stops the Actor pool, unblocks and joins the Parse thread, shuts down the mailbox, and unblocks and joins the persist thread. `waitOutstanding` calls `task.Wait()` with no timeout on each tracked background task. `registerParseJoin` in [Parse thread](../../../../../src/Server/ParseThread.fs) and `registerPersistJoin` in [Persist thread](../../../../../src/Server/Core/PersistThread.fs) register joins that call `thread.Join()` with no timeout. The host stop registered in [Route registration](../../../../../src/Server/RouteRegistration.fs) calls `app.StopAsync().GetAwaiter().GetResult()`.
3. **The Actor pool** — `clearLive` in [Core Actor pool](../../../../../src/Server/Core/CoreActorPool.fs) is the pool stop. It cancels each live Actor's cancellation token. It does not wait for the Actor body to finish.
4. **The Parse thread** — The Parse thread loop in [Parse thread](../../../../../src/Server/ParseThread.fs) runs `parseOne` with `Async.RunSynchronously`. `parseOne` reads the Graph through the mailbox, and posts its ops through the core door to the mailbox.
5. **The fake stream** — [Agent runner fake](../../../../../src/CloudAgents/AgentRunnerFake.fs) `streamFake` calls `waitFakeStream`. `waitFakeStream` loops with `Thread.Sleep` until `streamFromStored` finds stored events or a stored result. It stops only when `interruption` finds a cancel or a passed deadline, and `pastDeadline` never reports a passed deadline when `MaxWaitMs` is `None`. [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) builds its stream arguments with `MaxWaitMs = None`. `AgentRunner.streamUntilComplete` in [Agent runner](../../../../../src/CloudAgents/AgentRunner.fs) calls `streamFake` when a fake handler is set, and that call is not counted in `inFlight`.
6. **Clearing the fake** — `trySet` in [Agent runner fake](../../../../../src/CloudAgents/AgentRunnerFake.fs) refuses to change the fake while `inFlight` is above zero. When it clears the fake, it empties the stored results, the stored stream events, and the cancelled set. `AgentRunner.cancel` goes to `cancelFake` only while a fake handler is set. `clearFake` in [Ask cancel harness](../../../../../tests/Server.Tests/AskCancelHarness.fs) clears the fake at the end of a test that set it.

Candidate paths for the build to check, none confirmed:

- The reset joins the Parse thread or a tracked task, and that work is waiting on the mailbox. The mailbox cannot answer because the thread pool has no free worker, and the busy workers are fake streams polling in `waitFakeStream`.
- A fake stream is still polling when a test clears the fake, which empties its stored events and the cancelled set. A later cancel does not reach `cancelFake`, because no fake handler is set any more. With `MaxWaitMs = None`, the stream then polls forever.

## What to build

Make the reset between tests unable to wait forever, and record the cause.

1. [x] **Find the cause** — Confirm or refute the guess that a fake agent-runner stream from an earlier test sometimes never completes and the reset waits for it. Find the real cause and write it in `01-build.md`, including the chain from `resetBetweenTests` to `waitFakeStream`.
2. [x] **Fake stream ends** — Make a fake agent-runner stream always end, so it cannot poll forever after the fake is cleared or after its Actor is cancelled.
3. [x] **Reset is bounded** — Make every wait in the reset between tests bounded. When a bound is reached, the reset fails with a message that names the wait. The message follows Loud failure.
4. [x] **Test** — Add a test that would have caught the hang. For example, a test leaves a fake stream that never completes, then runs the reset, and asserts that the reset finishes or fails loudly within a bound.
5. [ ] **Full suite** — Run the full Server test suite several times. Report how many runs finished and whether any run hung.

## See also

- [Test reset hang map](../../map.md)
- [Test reset hang project](../../project.md)
