# 02 — The Grok Bot fake can poll forever after a reset

**Status:** done
**Type:** bug-fixing
**Blocked by:** None — can start immediately

## Context

[01 — The reset between Server tests can hang](../01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md) fixed the fake agent-runner stream in [Agent runner fake](../../../../../src/CloudAgents/AgentRunnerFake.fs). That stream now ends with `RunCancelled` when the fake is replaced or cleared, because a generation counter changes, and it ends after 30 seconds even when `MaxWaitMs` is `None`.

[Grok Bot fake](../../../../../src/CloudAgents/GrokBotFake.fs) still has the old flaw. It has two polling loops, `waitUntil` and `streamFake`, and it has no generation counter. A test that clears or replaces the Grok Bot fake while one of those loops is polling can leave the loop polling forever when `MaxWaitMs` is `None`.

## Confirmed mechanism

These points are confirmed by reading the code on staging.

- **The fake stream is not counted as in flight.** `streamUntilComplete` in [Grok Bot runner](../../../../../src/CloudAgents/GrokBotRunner.fs) calls `GrokBotFake.streamFake` directly when a fake handler is set. Only the live path wraps its call in `withFlight`. `trySet` and `trySetStream` refuse a change only while `inFlight` is above zero. So `GrokBotRunner.setFake None` succeeds while a fake stream is polling.
- **Clearing the fake empties its state.** A successful `trySet` with `None` replaces `handler` with the empty seam, which also drops the stream handler and the stored stream events. It also empties `results` and the `cancelled` set, and sets `cancelCount` to 0. A successful `trySet` with `Some` does the same. A successful `trySetStream` empties the stored stream events and keeps `results` and the `cancelled` set.
- **Both loops read only the cancelled set and the deadline.** Each pass of `waitUntil` and of `streamFake` checks `pastDeadline` and then `isCancelled`. `pastDeadline` returns false when `MaxWaitMs` is `None`. `isCancelled` reads the `cancelled` set. Neither loop compares a generation.
- **A mid-poll clear loses the cancel.** When a fake stream is polling and `setFake None` succeeds, the `cancelled` set is emptied. A cancel that arrived before the clear is lost. A later `GrokBotRunner.cancel` sees no fake handler and calls the live adapter, so `cancelFake` does not run. The stored events and results are gone too. With `MaxWaitMs = None`, both loops then sleep for `PollIntervalMs` and poll again forever.
- **A mid-poll stream replacement can also leave a loop polling.** After `setFakeStream`, the stored stream events are empty, and there is no generation to tell the loop that the fake changed. If no result arrives and no cancel arrives, and `MaxWaitMs` is `None`, the loop polls forever.
- **No generation counter exists.** `AgentRunnerFake` has `seamGeneration`. `GrokBotFake` has none.

Not confirmed:

- Whether a Grok Bot fake stream that polls forever has caused a reported hang. Ticket 01 — The reset between Server tests can hang reported a hang that named `AgentRunnerFake.waitFakeStream` on the stack. The flaw in `GrokBotFake` is confirmed by reading the code, and no run has reproduced it yet.
- Whether anything joins a thread that runs a Grok Bot fake stream. `ServerTestReset.resetBetweenTests` calls `ServerRunRegistry.stopAll`, and neither of them clears the Grok Bot fake. Tests clear it themselves, for example `clearGrokFake` in [Ask cancel harness](../../../../../tests/Server.Tests/AskCancelHarness.fs). The reset's waits are now bounded at 8 seconds, so a stuck Grok Bot fake stream would make the reset fail loudly after 8 seconds if the reset waits on it, and would keep its own thread polling either way.

## Rules

- **Replaced or reset fake ends the loops** — When the Grok Bot fake is replaced or cleared, both `waitUntil` and `streamFake` end with the cancelled result. Use the generation pattern from Ticket 01 — The reset between Server tests can hang: a successful `trySet` or `trySetStream` raises a generation counter, each loop remembers the generation it started with, and a difference ends the loop with `cancelledRun ()`.
- **Hard cap** — Both loops always end, even when `MaxWaitMs` is `None`. The proposed cap is 2 seconds. When the cap ends a loop, the loop returns `Error AgentError.Timeout`, the same result a passed `MaxWaitMs` gives today. A caller that passes `Some` keeps that limit.
- **Why 2 seconds** — The cap must be much shorter than the 8-second reset bound, so a stuck fake stream ends before the reset reaches its bound. The Grok Bot fake tests already wait at most 2 seconds for a signal or a thread to finish, and the poll interval is 10 or 50 milliseconds, so 2 seconds leaves a wide margin for a fake that answers. The product passes `MaxWaitMs = None` for the keep-open Grok Bot stream in [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) `completeGrok`. The cap must apply to the fake only, and the live adapter stays unchanged.
- **Test catches it** — A targeted test reproduces a clear of the Grok Bot fake while a fake stream is polling with `MaxWaitMs = None`. The test fails before the fix and passes after it.
- **Targeted tests only** — The build runs targeted tests only. It does not run the full test suite.
- **Product unchanged** — The live Grok Bot adapter and the Server's behavior outside tests stay the same.
- **Size** — This ticket changes at most about 10 distinct source files. Planning files do not count. The expected count is 2 or 3.

## Where the code is

1. **The two loops** — [Grok Bot fake](../../../../../src/CloudAgents/GrokBotFake.fs) `waitUntil` checks `pastDeadline` and `isCancelled`, and otherwise sleeps `args.PollIntervalMs` and loops. `streamFake` does the same in its own loop, and it calls `finishFromStatus`, which calls `waitUntil`. `pastDeadline` returns false for `MaxWaitMs` of `None`.
2. **Clearing and replacing** — `trySet` in the same file backs `setFake`. `trySetStream` backs `setFakeStream`. The details are in Confirmed mechanism above.
3. **The public face** — [Grok Bot runner](../../../../../src/CloudAgents/GrokBotRunner.fs) exposes `setFake`, `setFakeStream`, `cancel`, and `streamUntilComplete`. It calls `streamFake` outside `withFlight`.
4. **The pattern to follow** — [Agent runner fake](../../../../../src/CloudAgents/AgentRunnerFake.fs) `seamGeneration`, `currentGeneration`, `fakeStillCurrent`, `interruption`, and `fakeStreamCapMs` are the pattern from Ticket 01 — The reset between Server tests can hang.
5. **The test to follow** — ``reset between tests ends when a fake stream never completes`` in [Reset between tests hang tests](../../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs) uses `AgentRunner.fakeStreamPollCount` to wait until the stream is polling, then clears the fake and requires the stream thread to finish inside 2 seconds.
6. **Existing Grok Bot tests** — [Grok Bot oneshot tests](../../../../../tests/CloudAgents.Tests/GrokBotOneshotTests.fs) has ``empty Done keeps listening for a later inbound chunk`` and ``live cancel mid inbound is cancelled not Finish``, which stream with `MaxWaitMs = None`.

## What to build

Make both Grok Bot fake loops end when the fake is replaced or cleared, and make them unable to poll forever.

1. [x] **Generation** — Add a generation counter to [Grok Bot fake](../../../../../src/CloudAgents/GrokBotFake.fs). A successful `trySet` or `trySetStream` raises it. Each of `waitUntil` and `streamFake` remembers the generation at its start and ends with `cancelledRun ()` when the generation differs.
2. [x] **Hard cap** — When `MaxWaitMs` is `None`, both loops use a cap of 2 seconds. When the cap passes, the loop returns `Error AgentError.Timeout`. A passed `Some` value stays that limit.
3. [x] **Test** — Add a targeted test that starts a fake Grok Bot stream with `MaxWaitMs = None` and no stored result, waits until the stream is polling, clears the fake with `GrokBotRunner.setFake None`, and requires the stream thread to end with the cancelled result well inside the 2-second cap, for example within 500 milliseconds, so that the cap alone cannot make the test pass. Show that the test fails before the fix and passes after it. A poll counter, like `fakeStreamPollCount` in Ticket 01 — The reset between Server tests can hang, is one way to know the stream is polling.
4. [x] **Existing tests** — Run the existing Grok Bot tests with a targeted filter and report the result. If the 2-second cap breaks a keep-open test that expects to listen longer, report it and do not raise the cap without Alan.

## Expected source files

- [Grok Bot fake](../../../../../src/CloudAgents/GrokBotFake.fs): the generation counter and the cap.
- A test file for the new test, for example [Grok Bot oneshot tests](../../../../../tests/CloudAgents.Tests/GrokBotOneshotTests.fs) or a new test file. A new test file also adds one line to its project file.
- [Grok Bot runner](../../../../../src/CloudAgents/GrokBotRunner.fs): only if the test needs a public poll counter.

## See also

- [01 — The reset between Server tests can hang](../01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md)
- [Test reset hang map](../../map.md)
- [Test reset hang project](../../project.md)
