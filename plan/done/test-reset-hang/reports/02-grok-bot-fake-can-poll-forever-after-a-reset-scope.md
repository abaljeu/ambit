# Scope — [02 — The Grok Bot fake can poll forever after a reset](plan/test-reset-hang/issues/02-grok-bot-fake-can-poll-forever-after-a-reset/02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md)

Scope mode is `implement` for Project [Test reset hang](plan/test-reset-hang/project.md).

### Signatures

[ ] [Grok Bot stream args](src/CloudAgents/PublicTypes.fs) lines 103–107: `type GrokBotStreamArgs = { Config: GrokBotConfig; SessionId: string; PollIntervalMs: int; MaxWaitMs: int option }`.

[ ] [Stream fold](src/CloudAgents/PublicTypes.fs) lines 71–73: `type StreamFold<'a> = { Seed: 'a; OnEvent: 'a -> AgentStreamEvent -> 'a }`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 27–32: `let internal withFlight work` — `work` is inferred `unit -> 'a`; returns `'a` from `work ()`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 34–47: `let private trySet next` — `next` is `(GrokBotWakeArgs -> AgentStatus) option`; returns `bool`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 55–64: `let private trySetStream next` — `next` is `(GrokBotWakeArgs -> AgentStreamEvent list) option`; returns `bool`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 130–133: `let internal setFake (next: (GrokBotWakeArgs -> AgentStatus) option) : bool`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 135–138: `let internal setFakeStream (next: (GrokBotWakeArgs -> AgentStreamEvent list) option) : bool`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 161–163: `let private cancelledRun ()` — returns `Result<_, ApiError>` as `Error(ApiError("cancelled", "Grok Bot oneshot was cancelled"))`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 165–171: `let private pastDeadline (started: DateTime) maxWaitMs` — `maxWaitMs` is `int option`; returns `bool`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 127–128: `let private isCancelled sessionId` — returns `bool`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 173–186: `let private waitUntil (args: GrokBotStreamArgs) tryReady` — `tryReady` is `unit -> 'ready option`; returns `'ready` or `Result` error from the loop body.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 200–212: `let private finishFromStatus args state fold` — returns whatever `waitUntil` returns for that callback.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) lines 241–244: `let internal streamFake (args: GrokBotStreamArgs) (fold: StreamFold<'a>)` — returns `Result<AgentResult * 'a, AgentError>`.

[ ] [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) lines 5–8: `let setFake (handler: (GrokBotWakeArgs -> AgentStatus) option) : bool`.

[ ] [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) lines 11–14: `let setFakeStream (handler: (GrokBotWakeArgs -> AgentStreamEvent list) option) : bool`.

[ ] [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) lines 29–35: `let cancel (config: GrokBotConfig) (sessionId: string) : Result<unit, AgentError>`.

[ ] [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) lines 45–48: `let streamUntilComplete (args: GrokBotStreamArgs) (fold: StreamFold<'a>) : Result<AgentResult * 'a, AgentError>`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) lines 196–197: `let private fakeStreamCapMs = 30000`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) lines 240–241: `let private currentGeneration ()` — returns `int`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) lines 243–244: `let private fakeStillCurrent run` — `run` is `FakeRun`; returns `bool`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) lines 246–252: `let private interruption run` — returns `option` of stream stop pair or `None`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) lines 149–150: `let internal fakeStreamPollCount ()` — returns `int`.

[ ] [Agent runner](src/CloudAgents/AgentRunner.fs) lines 25–26: `let fakeStreamPollCount () = AgentRunnerFake.fakeStreamPollCount ()`.

[ ] [Run Agent Actor](src/Server/RunAgentActor.fs) lines 322–355: `let private completeGrok (grok: GrokBotBinding) (input: ActorInput) coreChanges document` — builds `GrokBotStreamArgs` with `PollIntervalMs = 50` and `MaxWaitMs = None` at lines 340–344.

### Match sites

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `trySet` lines 36–47: `match next with | None -> cancelPulse.Set()`; `if !inFlight > 0 then false`; else replace `handler`, clear `results`, `cancelled`, `cancelCount`, `cancelPulse.Reset()`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `trySetStream` lines 56–64: `if !inFlight > 0 then false`; else update `handler.Stream`, clear `Events`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `storeStream` lines 73–77: `List.tryPick` on `RunFinished`, `RunFailed`, `RunCancelled`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `waitUntil` loop lines 176–179: `pastDeadline` → `Error AgentError.Timeout`; `isCancelled` → `cancelledRun ()`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `waitUntil` loop lines 181–185: `match tryReady () with | Some ready -> ready | None -> Thread.Sleep args.PollIntervalMs; loop ()`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `finishFromStatus` callback lines 202–212: `Some(Finished result)` → `Some(Ok(result, state))`; `Some(Failed msg)` → `Some(Error(ApiError("failed", msg)))`; `Some Cancelled` → `Some(cancelledRun ())`; `Some Creating | Running | None` → `None`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `streamFake` loop lines 247–250: `pastDeadline` → `Error AgentError.Timeout`; `isCancelled` → `cancelledRun ()`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `streamFake` lines 252–260: `match eventAt` → `Choice1Of2 err`; `Choice2Of2 ev` → `stepFakeEvent` then `Some(Ok result)`, `Some(Error err)`, or recurse.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `stepFakeEvent` lines 191–196: `RunFinished` with empty text keeps `outcome`; non-empty `RunFinished` → `Some(Ok result)`; `RunFailed` → `Some(Error(ApiError("failed", msg)))`; `RunCancelled` → `Some(cancelledRun ())`.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `streamFake` lines 262–276: `tryGet` `Some(Finished _)` branches on `streamEventsReady`; `None` paths `Thread.Sleep args.PollIntervalMs`; other `tryGet` branches sleep and recurse.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `eventAt` lines 216–230: cancelled session → `Choice1Of2(cancelledRun ())`; `results` `Some Cancelled` / `Some(Failed msg)` → `Choice1Of2` errors.

[ ] [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `streamUntilComplete` lines 49–53: `match GrokBotFake.statusHandler () with | Some _ -> GrokBotFake.streamFake args fold | None -> GrokBotFake.withFlight (fun () -> GrokBotAdapter.streamRun args fold)`.

[ ] [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `cancel` lines 33–35: `match statusHandler with | Some _ -> GrokBotFake.cancelFake sessionId | None -> GrokBotAdapter.cancel`.

[ ] Caller [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `setFake` — product: none; test-only: [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs), [Actors deliver door tests](tests/Server.Tests/ActorsDeliverDoorTests.fs), [Agent Grok Bot stream tests](tests/Server.Tests/AgentGrokBotStreamTests.fs), [Ask cancel harness](tests/Server.Tests/AskCancelHarness.fs).

[ ] Caller [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `setFakeStream` — product: none; test-only: [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs), [Ask cancel harness](tests/Server.Tests/AskCancelHarness.fs).

[ ] Caller [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `trySet` — only `setFake` in the same module (line 133).

[ ] Caller [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `trySetStream` — only `setFakeStream` in the same module (line 138).

[ ] Caller [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `waitUntil` — only `finishFromStatus` (line 201).

[ ] Caller [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `streamFake` — only [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `streamUntilComplete` fake branch (line 50).

[ ] Caller [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `streamUntilComplete` — product: [Run Agent Actor](src/Server/RunAgentActor.fs) `completeGrok` (lines 352–354); test-only: [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs), [Actors deliver door tests](tests/Server.Tests/ActorsDeliverDoorTests.fs).

[ ] Caller [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `cancel` — product: [Run Agent Actor](src/Server/RunAgentActor.fs) `requestGrokCancel` (line 81); test-only: [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs).

[ ] Caller [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `setFake` / `setFakeStream` — only [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) public forwards.

### Existing tests

[ ] [Reset between tests hang tests](tests/Server.Tests/ResetBetweenTestsHangTests.fs) ``reset between tests ends when a fake stream never completes`` — uses [Agent runner](src/CloudAgents/AgentRunner.fs) fake with `MaxWaitMs = None`, `fakeStreamPollCount`, `setFake None`, `Join 2000`; checks reset runs after stream thread ends.

[ ] [Reset between tests hang tests](tests/Server.Tests/ResetBetweenTestsHangTests.fs) ``reset between tests names the test when a join hits its bound`` — blocked parse join; expects timeout message text; not a Grok Bot stream test.

[ ] [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs) ``empty Done does not complete streamUntilComplete`` — live deliver path; `MaxWaitMs = Some 200`; expects `Error AgentError.Timeout`.

[ ] [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs) ``empty Done keeps listening for a later inbound chunk`` — `MaxWaitMs = None`; expects later chunk and cancel; uses `sawTwo.WaitOne 2000` and `worker.Join 2000`.

[ ] [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs) ``live cancel mid inbound is cancelled not Finish`` — streams via helper with `MaxWaitMs = None`; uses `sawText.WaitOne 2000` and `worker.Join 2000`; expects `Error(ApiError("cancelled", _))` through `recordCancelOutcome`.

[ ] [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs) ``fake oneshot emits AssistantText then RunFinished`` — fake stream; default `streamArgs` uses `MaxWaitMs = Some 2000`.

[ ] [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs) ``cancel mid-stream yields cancelled not Finish`` — fake handler; `streamArgs` `MaxWaitMs = Some 2000`; `sawText.WaitOne 2000` and `worker.Join 2000`.

### Copy-from

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) `seamGeneration` ref (line 24) and bump in `trySet` (line 50) and `trySetStream` (line 69) on successful set.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) `currentGeneration` (lines 240–241) reads `!seamGeneration` under `gate`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) `fakeStillCurrent` (lines 243–244) compares `run.Generation` to `!seamGeneration`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) `interruption` (lines 246–252) returns `Some(RunCancelled, cancelledError)` when `isCancelled` or not `fakeStillCurrent`; `Some(RunFailed "timeout", AgentError.Timeout)` when `pastDeadline`; else `None`.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) `pastDeadline` (lines 199–206) uses `fakeStreamCapMs` when `maxWaitMs` is `None`, and `Some max` when passed.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) `streamFake` (lines 306–311) captures `Generation = currentGeneration ()` in `FakeRun` at loop start.

[ ] [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) `waitFakeStream` (lines 254–263) calls `interruption` each pass; on `None` increments `pollCount` (line 261), sleeps `fakePollMs` (10), recurses.

[ ] [Agent runner](src/CloudAgents/AgentRunner.fs) `fakeStreamPollCount` (lines 25–26) exposes poll count for tests — pattern for a Grok Bot runner counter if the new test needs it.

### implement

[ ] [02 — The Grok Bot fake can poll forever after a reset](plan/test-reset-hang/issues/02-grok-bot-fake-can-poll-forever-after-a-reset/02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md) Rule item Generation — code has no generation counter in [Grok Bot fake](src/CloudAgents/GrokBotFake.fs); `trySet` and `trySetStream` do not bump one.

[ ] Ticket Rule item Hard cap — [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) `pastDeadline` (lines 166–167) returns `false` when `MaxWaitMs` is `None`; ticket wants fake-only cap of 2 seconds and `Error AgentError.Timeout` when the cap passes.

[ ] Ticket Rule item Hard cap — [Agent runner fake](src/CloudAgents/AgentRunnerFake.fs) uses `fakeStreamCapMs = 30000` for the prior [01 — The reset between Server tests can hang](plan/test-reset-hang/issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md) pattern; this ticket caps Grok Bot fake at 2 seconds instead.

[ ] Ticket Rule item Product unchanged — [Run Agent Actor](src/Server/RunAgentActor.fs) `completeGrok` already passes `MaxWaitMs = None` (line 344); live [Grok Bot adapter](src/CloudAgents/Internal/GrokBotAdapter.fs) must stay unchanged.

[ ] Ticket What to build item Test — no test today clears [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) fake during a polling `MaxWaitMs = None` stream and asserts `cancelledRun` outcome.

[ ] New test public seam — [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) `setFake` and `streamUntilComplete` match [Reset between tests hang tests](tests/Server.Tests/ResetBetweenTestsHangTests.fs) pattern with [Agent runner](src/CloudAgents/AgentRunner.fs) APIs.

[ ] New test poll observation — [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) has no `fakeStreamPollCount` today; add a counter in [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) on poll sleeps in `waitUntil` / `streamFake` and expose it from the runner like [Agent runner](src/CloudAgents/AgentRunner.fs), unless another public signal suffices.

[ ] Recommended new test file — [Grok Bot oneshot tests](tests/CloudAgents.Tests/GrokBotOneshotTests.fs) (357 lines); a new file would add a project line and count toward the ticket size limit.

[ ] TDD rule — a test uses no timeout, sleep, or spin-wait unless the spec names that time; [02 — The Grok Bot fake can poll forever after a reset](plan/test-reset-hang/issues/02-grok-bot-fake-can-poll-forever-after-a-reset/02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md) names a 2-second cap and an example bound of 500 milliseconds for the stream thread to end.

[ ] Reset-between-tests pattern — `baseline = fakeStreamPollCount ()`; spin until count increases with `Thread.Sleep 10` and up to 2000 ms remaining; `setFake None`; `streamThread.Join 2000`; Grok Bot variant should also assert stream result is `Error(ApiError("cancelled", "Grok Bot oneshot was cancelled"))` not only join success.

[ ] Ticket example timing — after clear, require the worker to finish well inside the 2-second cap, for example `Join 500`, so passing via cap alone is insufficient once generation ends the loop promptly.

[ ] Grok Bot `MaxWaitMs = None` test ``empty Done keeps listening for a later inbound chunk`` — quoted waits: `sawTwo.WaitOne 2000`, `worker.Join 2000`; events arrive quickly after start; a 2-second fake cap likely does not change the assertion unless the run stalls; flag: waits sit at the 2-second bound.

[ ] Grok Bot `MaxWaitMs = None` test ``live cancel mid inbound is cancelled not Finish`` — quoted waits: `sawText.WaitOne 2000`, `worker.Join 2000`; fast deliver then cancel; cap likely does not change assertion; flag: waits sit at the 2-second bound.

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) line count is 277; [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) is 53; both are under the 800-line source file rule cited in the ticket Size section.

[ ] Ticket Size section — at most 8 source files and 4 test files for the slice; this ticket expects 2 or 3 source files plus one test file touch.

### Working

[ ] [Grok Bot fake](src/CloudAgents/GrokBotFake.fs) has no `seamGeneration` or poll counter — confirmed.

[ ] Fake `streamUntilComplete` bypasses `withFlight` — confirmed at [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) line 50.

[ ] `completeGrok` passes `MaxWaitMs = None` — confirmed at [Run Agent Actor](src/Server/RunAgentActor.fs) lines 340–344.

[ ] [Grok Bot runner](src/CloudAgents/GrokBotRunner.fs) public poll counter — open until implement adds one.

[ ] Whether a stuck Grok Bot fake stream caused a reported hang — open per ticket Not confirmed list.