Check: fail: `resettingTestName` misses the test name after the test method returns.

# 01 — The reset between Server tests can hang

Ticket: [[01-reset-between-server-tests-can-hang-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The reviewed range is `d69d2a05` against parent `f5ce9873`, 01 — The reset between Server tests can hang. `git merge --no-edit origin/staging` fast-forwarded this branch to `830c6c4f`, 14 — Store the event before the projection. The suite and the ticket tests ran on that tree. The review stays on `d69d2a05`. That commit is the one `830c6c4f` leaves untouched in `ServerRunRegistry`, `AgentRunner`, and `AgentRunnerFake`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` printed no line and exited 0. HEAD is `origin/staging` at `830c6c4f`, so that range is empty.
- **Ticket scan.** `python3 scripts/standards-scan.py --diff f5ce9873`, taken while HEAD was `d69d2a05`, printed measure-fs-size lines. `ServerRunRegistry.finishWorkers` is 33 lines. Each listed binding is 40 lines or under. The scan printed no long line and no file-size break. Exit 0.
- **Hard.** `ServerRunRegistry.raiseIfAny` in `src/Server/ServerRunRegistry.fs` raises `ResetBoundHit`. [F# source](../../../../../.agents/rules/fsharp-source.md) says "Don't throw Exceptions. Use Error types." The raise is the failure the test runner sees. A refactor that removes the raise changes that failure.
- **Judgement.** Duplicated Code. [Smell baseline](../../../../../plan/context/SMELLS.md). `ServerRunRegistry.finishWorkers` repeats one `run` shape six times. Each binding is a one-case chooser plus a wait label: `actor pool stop`, `parse unblock`, `parse join`, `mailbox shutdown`, `persist unblock`, `persist join`.
- **Core API.** The diff leaves EventId and the Core event serial.

## 2. Spec

- **Spec file.** `plan/test-reset-hang/spec.md` is absent. The ticket is the spec.
- **No endless reset.** `ServerRunRegistry.tryBounded` and `ServerRunRegistry.waitOne` wait `resetBoundMs` (8000). A timed-out task leaves the registry. `ServerRunRegistry.waitOutstanding` returns those hits. `AgentRunnerFake.pastDeadline` uses `fakeStreamCapMs` (30000) when `MaxWaitMs` is `None`. `AgentRunnerFake.interruption` ends the stream when `seamGeneration` differs.
- **Partial. Loud failure.** `ServerRunRegistry.resettingTestName` walks from the oldest frame. `ServerRunRegistry.testsMethodName` keeps a method whose assembly name ends with `.Tests`. `ServerRunRegistry.usableTestName` skips `.ctor`, `.cctor`, a name that contains `MoveNext`, and a name that starts with `<`. A call made while the test method is still on the stack returns that name. ``reset between tests names the test when a join hits its bound`` passes on that path. After the first await, the test method is absent. The remaining test-assembly frame is `MoveNext`, and `usableTestName` skips it. The walk then returns `unknown test`, or `Dispose` when `DrainWhenDisposedHandler.Dispose` in `tests/Server.Tests/TestBackend.fs` is the next `.Tests` method. `ServerRunRegistry.drainBackground` runs from that `Dispose`. A stack dump of an F# `task` shows the test method present before the first await and absent after `Task.Yield`, with `MoveNext` left. The test belongs in `tests/Server.Tests/ResetBetweenTestsHangTests.fs`: yield, call `stopAll` on a blocked parse join, and assert the message contains the test name.
- **Fake stream ends.** `AgentRunnerFake.trySet` and `AgentRunnerFake.trySetStream` increment `seamGeneration`. `AgentRunnerFake.fakeStillCurrent` fails after that, and `AgentRunnerFake.interruption` returns `RunCancelled`. A stream that keeps its generation ends at `fakeStreamCapMs`.
- **Cause recorded.** `01-build.md` states the cleared fake stream. `AgentRunner.streamUntilComplete` calls `AgentRunnerFake.streamFake` with no `withFlight`. The old `pastDeadline` stayed false for `MaxWaitMs` `None`. `AgentRunnerFake.trySet` clears `cancelled` on `setFake None`.
- **Product unchanged.** `ServerTestReset.resetBetweenTests` calls `stopAll`. `DrainWhenDisposedHandler.Dispose` calls `drainBackground`. `AgentRunner.streamUntilComplete` calls `CursorAdapter.streamRun` when the fake handler is empty.
- **Size.** The source files are `src/CloudAgents/AgentRunner.fs`, `src/CloudAgents/AgentRunnerFake.fs`, `src/Server/ServerRunRegistry.fs`, `tests/Server.Tests/ResetBetweenTestsHangTests.fs`, and `tests/Server.Tests/Gambol.Server.Tests.fsproj`.
- **Full suite.** The build left this item open. This review ran the suite on the merged tree. The result is in Tests.

## 3. Arch

- **Arch file.** `plan/test-reset-hang/arch.md` is absent. [Test reset hang map](../../map.md) section 3 names the scope: the reset between tests, the Server background work the reset stops and joins, and the fake agent-runner stream.
- **Paths.** The diff edits `ServerRunRegistry`, `AgentRunner`, `AgentRunnerFake`, and the new test. Those are the paths the ticket names.

## 4. Tests

- **Merged tree.** The runs below used `830c6c4f`.
- **Suite.** `scripts/check-test.sh 12548` printed `DONE` and `/tmp/ambit-full-suite-20261208-192414.log`.
- **Server.** `tests/Server.Tests` passed 825, failed 0, skipped 1. The skip is ``Change.upload structure persistence preserves existing file mtime``. Duration 3 m 44 s.
- **Shared.** `tests/Shared.Tests` passed 1953, failed 0, skipped 4. The skips are ``listForPush without git still returns walk``, ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, and ``planServerFilePresentOps transitions only matching absent files``. Duration 24 s.
- **Ticket tests.** `scripts/agent-test.sh --filter FullyQualifiedName~ResetBetweenTestsHangTests server` passed 2, failed 0. Duration 8 s.
- **Outputs.** ``reset between tests ends when a fake stream never completes`` waits until `AgentRunner.fakeStreamPollCount` moves, clears the fake, and asserts the stream thread joins within 2 seconds. It then registers that thread as the parse join and calls `resetTestDatabase`. ``reset between tests names the test when a join hits its bound`` registers a blocked parse join, calls `ServerRunRegistry.stopAll`, and asserts the message contains this test name and `parse join`.
- **Helper.** `requireDbConnStr` and `resetTestDatabase` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `AgentRunner.setFake`, `AgentRunner.fakeStreamPollCount`, and `AgentRunner.streamUntilComplete` live in `src/CloudAgents/AgentRunner.fs`.
- **Helper.** `ServerRunRegistry.registerParseJoin` and `ServerRunRegistry.stopAll` live in `src/Server/ServerRunRegistry.fs`.

## 5. Miss

- **Partial.** Loud failure, in `ServerRunRegistry.resettingTestName` (`usableTestName`, `testsMethodName`). After the test method returns, the message is `unknown test` or `Dispose`. The test belongs in `tests/Server.Tests/ResetBetweenTestsHangTests.fs`.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Accepted.** **Problem.** `GrokBotFake.pastDeadline` and `GrokBotFake.streamFake` in `src/CloudAgents/GrokBotFake.fs`. `pastDeadline` stays false when `MaxWaitMs` is `None`. `GrokBotRunner.streamUntilComplete` calls `streamFake` with no `withFlight`. `GrokBotFake.trySet` clears `cancelled` when the fake changes. **Fix.** Give `GrokBotFake` the same generation end and the same cap. This ticket leaves that file. **Weigh.** `RunAgentActor.completeGrok` passes `MaxWaitMs = None`. The file is outside `d69d2a05`.

## Fix brief

`resettingTestName` returns the test name when `stopAll` or `drainBackground` runs after the test method has returned. Read that name from the state-machine type when the method is `MoveNext`.

Read and change:

- `src/Server/ServerRunRegistry.fs`: `resettingTestName`, `usableTestName`, `testsMethodName`
- `tests/Server.Tests/ResetBetweenTestsHangTests.fs`: a test that yields, then calls `stopAll` on a blocked parse join, and asserts the message contains the test name

Read:

- `tests/Server.Tests/TestBackend.fs`: `DrainWhenDisposedHandler.Dispose`, `resetTestDatabase`
- `src/Server/ServerTestReset.fs`: `resetBetweenTests`

The test helpers for that change:

- `requireDbConnStr` and `resetTestDatabase` in `tests/Server.Tests/TestBackend.fs`
- `ServerRunRegistry.registerParseJoin` and `ServerRunRegistry.stopAll` in `src/Server/ServerRunRegistry.fs`
