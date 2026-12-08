# Scope — [03 — Our cancel stops the live Cursor stream](../issues/03-our-cancel-stops-the-live-cursor-stream/03-our-cancel-stops-the-live-cursor-stream-ticket.md)

Staging code read on 2026-12-08. [03 — Our cancel stops the live Cursor stream](../issues/03-our-cancel-stops-the-live-cursor-stream/03-our-cancel-stops-the-live-cursor-stream-ticket.md) mechanisms match staging except where the **implement** section marks a gap.

### Signatures

[ ] `StreamArgs` in [Public types](../../../../src/CloudAgents/PublicTypes.fs) lines 64–68: `{ Config: RunnerConfig; AgentId: string; RunId: string; MaxWaitMs: int option }` — no cancellation field yet.
[ ] `AgentRunner.streamUntilComplete` in [Agent runner](../../../../src/CloudAgents/AgentRunner.fs) lines 122–130: `StreamArgs -> StreamFold<'a> -> Result<AgentResult * 'a, AgentError>` — routes to `AgentRunnerFake.streamFake` or `Internal.CursorAdapter.streamRun`.
[ ] `CursorAdapter.streamRun` in [Cursor adapter](../../../../src/CloudAgents/Internal/CursorAdapter.fs) lines 149–166: `StreamArgs -> StreamFold<'a> -> Result<AgentResult * 'a, AgentError>`.
[ ] `CursorHttp.streamRun` in [Cursor HTTP](../../../../src/CloudAgents/Internal/CursorHttp.fs) lines 614–640: `StreamArgs -> (string -> 's -> 's) -> 's -> Result<StreamBody, string> * 's`.
[ ] `CursorHttp.deadlineSource` lines 607–610: `int option -> CancellationTokenSource` — `CancelAfter` only when `Some`.
[ ] `CursorHttp.readSuccessBody` lines 592–605: `HttpResponseMessage -> CancellationToken -> ('s -> string -> 's) -> 's -> (Result<StreamBody, string> * 's)`.
[ ] `CursorHttp.nextSseReader` lines 543–552: `StreamReader * CancellationToken -> (string * (StreamReader * CancellationToken)) option` — uses `ReadLineAsync(token)`.
[ ] `RunAgentActor.complete` lines 303–320: `ActorInput -> ActorChanges -> StartArgs -> Async<CompleteOutcome>`.
[ ] `RunAgentActor.streamUntilDone` lines 278–288: `ActorInput -> ActorChanges -> StreamArgs -> Async<CompleteOutcome>`.
[ ] `RunAgentActor.runStream` lines 256–276: registers `Async.OnCancel onCancel`, `let! ct = Async.CancellationToken`, calls the stream delegate.
[ ] `RunAgentActor.requestCancel` lines 76–78: `RunnerConfig -> string -> string -> unit` — `Async.Start` of `AgentRunner.cancel`.
[ ] `CursorAdapter.endedCancelled` lines 126–134: `StreamArgs -> string -> bool`.
[ ] `CursorAdapter.streamStopped` lines 136–147: `StreamArgs -> StreamFold<'a> -> 'a -> string -> Result<'a, AgentError>`.
[ ] `AgentRunnerFake.streamFake` lines 306–314: `StreamArgs -> StreamFold<'a> -> Result<AgentResult * 'a, AgentError>`.
[ ] `streamForResult` in [Cloud Agents console](../../../../src/CloudAgents.Console/Program.fs) lines 185–197 — builds `StreamArgs` and calls `AgentRunner.streamUntilComplete`.
[ ] `CursorHttp.createClient` lines 15–23: `string -> HttpClient` — no `HttpClient.Timeout` assignment.

### Match sites

[ ] `StreamArgs` record type: [Public types](../../../../src/CloudAgents/PublicTypes.fs) line 64, module `Gambol.CloudAgents`.
[ ] Construction — `RunAgentActor.complete` lines 313–317 in `runComplete` / `complete`.
[ ] Construction — `streamForResult` lines 187–191 in [Cloud Agents console](../../../../src/CloudAgents.Console/Program.fs).
[ ] Construction — `AgentRunnerTests` ``streamUntilComplete is the completion path`` lines 36–40 in [Agent runner tests](../../../../tests/CloudAgents.Tests/AgentRunnerTests.fs).
[ ] Construction — `AgentRunnerFakeTests.streamOnce` lines 53–57 and `streamArgs` lines 72–76, inline lines 216–220 in [Agent runner fake tests](../../../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).
[ ] Construction — `ResetBetweenTestsHangTests` ``reset between tests ends when a fake stream never completes`` lines 39–43 in [Reset between tests hang tests](../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs).
[ ] `streamFake` reads `args.MaxWaitMs` only — [Agent runner fake](../../../../src/CloudAgents/AgentRunnerFake.fs) lines 307–311 in `streamFake`.
[ ] Live stream call chain: `AgentRunner.streamUntilComplete` → `CursorAdapter.streamRun` → `CursorHttp.streamRun` when `AgentRunnerFake.statusHandler ()` is `None` ([Agent runner](../../../../src/CloudAgents/AgentRunner.fs) lines 126–130).
[ ] `CursorHttp.streamRun` `with ex` branch lines 636–640: `deadline.IsCancellationRequested` → `Error "timeout", state`; else `Error $"Request failed: {ex.Message}", state`.
[ ] SSE terminal `Error "cancelled"` string from live read: `applyStreamMessage` / `CancelledRun` → `StreamStop "cancelled"` lines 509, 518–519 in [Cursor HTTP](../../../../src/CloudAgents/Internal/CursorHttp.fs); `outcomeResult` lines 531–534.
[ ] `CursorAdapter.streamRun` error path line 159: `streamStopped args fold state msg` on `CursorHttp.streamRun` `Error msg`.
[ ] `endedCancelled` match on `msg` lines 127–134 — `"cancelled"` true; `"timeout"` and `"unauthorized"` false; other strings may call `pollStatus`.
[ ] `RunAgentActor.failedFromStream` lines 113–118 — `ApiError("cancelled", _)` → `CompleteCancelled`.
[ ] `RunAgentActor.runStream` `onCancel` for Cursor: `streamUntilDone` lines 286–287 → `requestCancel`.
[ ] Pool cancel: `CoreActorPool.runDrop` line 107 `row.cancel.Cancel()`; `clearLive` lines 412–414 `Map.iter (fun _ row -> row.cancel.Cancel())` in [Core actor pool](../../../../src/Server/Core/CoreActorPool.fs).
[ ] Actor start with pool token: `Async.Start(runReturned coreChanges row work, row.cancel.Token)` lines 304–306 in `schedule` path same file.
[ ] `CursorHttp.cancelRun` 409 → `Error "run_not_cancellable"` lines 660–661; `CursorAdapter.cancelRun` lines 114–115 → `Ok NotCancellable`.
[ ] `RunAgentActor.logCancel` lines 68–73 — ignores `Ok NotCancellable` and `Ok CancelRequested`; logs other errors.

### Existing tests

[ ] [Cursor HTTP JSON tests](../../../../tests/CloudAgents.Tests/CursorHttpJsonTests.fs) — `interpretSseDocument stops cancelled on a CANCELLED status` lines 115–128 expects `Error "cancelled"` from parsed SSE only, not HTTP stream I/O.
[ ] Same file — `interpretSseDocument stops cancelled on a CANCELLED result` lines 131–138 — same scope.
[ ] Same file — no test calls `CursorHttp.streamRun` or opens a local HTTP listener.
[ ] [Agent runner tests](../../../../tests/CloudAgents.Tests/AgentRunnerTests.fs) — ``streamUntilComplete is the completion path`` lines 35–46 builds `StreamArgs` with `MaxWaitMs = Some 500` on the live path (`withFlight` + real HTTP) and accepts `Error Timeout` or other errors.
[ ] [Agent runner fake tests](../../../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs) — ``fake stream honors MaxWaitMs with RunFailed timeout`` lines 359–377 expects `AgentError.Timeout` and fold event `RunFailed "timeout"`.
[ ] Same file — ``hanging fake stream waits until cancel`` and ``partial fake stream waits until cancel`` use `AgentRunner.cancel` and assert `Error(ApiError("cancelled", _))` on the fake path, not `CursorHttp.streamRun`.
[ ] [Reset between tests hang tests](../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs) — ``reset between tests ends when a fake stream never completes`` uses fake `streamUntilComplete` with `MaxWaitMs = None`, not live Cursor HTTP.
[ ] [Grok Bot oneshot tests](../../../../tests/CloudAgents.Tests/GrokBotOneshotTests.fs) — cancel/timeout patterns on `GrokBotStreamArgs`, not `StreamArgs`.
[ ] `scripts/agent-test.sh` with no args runs `run_mapped`: maps changed `src/*.fs` stems to `*Tests.fs` and runs `dotnet test <project> --filter FullyQualifiedName~<stem>` per [Agent runner tests](../../../../tests/CloudAgents.Tests) or [Server tests](../../../../tests/Server.Tests) project ([agent-test.sh](../../../../scripts/agent-test.sh) lines 89–149).
[ ] `scripts/agent-test.sh --filter <expr>` runs only `tests/Server.Tests` and `tests/Shared.Tests`, not Cloud Agents ([agent-test.sh](../../../../scripts/agent-test.sh) lines 162–171).
[ ] Targeted Cloud Agents run shape: `dotnet test tests/CloudAgents.Tests --filter '<expr>'` from repo root.
[ ] [Cloud Agents test project](../../../../tests/CloudAgents.Tests/Gambol.CloudAgents.Tests.fsproj) compile order lines 9–18 — `CursorHttpJsonTests.fs` at line 14; a new test file needs a new `<Compile Include="..."/>` line.
[ ] [Server test project](../../../../tests/Server.Tests/Gambol.Server.Tests.fsproj) includes `ResetBetweenTestsHangTests.fs` at line 107.

### Copy-from

[ ] Linked cancellation: no `CancellationTokenSource.CreateLinkedTokenSource` in the repo today — implement as ticket describes inside `streamRun`.
[ ] Run cancel on fake stream: `AgentRunnerFake.interruption` lines 246–252 in [Agent runner fake](../../../../src/CloudAgents/AgentRunnerFake.fs) — `isCancelled` / generation → `RunCancelled` and `ApiError("cancelled", ...)`.
[ ] Fake timeout: same `interruption` branch `pastDeadline` → `RunFailed "timeout"` and `AgentError.Timeout` — mirrors desired live timeout vs cancel split.
[ ] `AgentRunnerFakeTests` ``hanging fake stream waits until cancel`` lines 157–196 — worker `Thread`, `AgentRunner.cancel`, `worker.Join 2000`, assert `ApiError("cancelled", _)` — copy timing shape for the new live-stream test (substitute `CancellationTokenSource` cancel for `AgentRunner.cancel`).
[ ] `GrokBotOneshotTests.streamUntilCancel` lines 101–109 — `MaxWaitMs = None` stream on a worker thread with bounded `Join` — same thread/cancel pattern.
[ ] Local HTTP listener: no existing Cloud Agents test starts `HttpListener` or a hanging SSE body; Grok Bot fakes use `setFake` handlers, not a TCP server.
[ ] Assert `Error "cancelled"` string: [Cursor HTTP JSON tests](../../../../tests/CloudAgents.Tests/CursorHttpJsonTests.fs) lines 126–127 on `interpretSseDocument`.
[ ] Assert `ApiError("cancelled", _)`: [Agent runner fake tests](../../../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs) lines 174–175 via `AgentRunner.streamUntilComplete` through adapter.
[ ] Assert timeout: fake test lines 371–374 `Error AgentError.Timeout` and `RunFailed "timeout"`; live HTTP would see `CursorHttp` `Error "timeout"` then adapter `fromHttpError` → `AgentError.Timeout` ([Cursor adapter](../../../../src/CloudAgents/Internal/CursorAdapter.fs) lines 46–47).

### implement

[ ] **Gap — `StreamArgs` field:** staging has four fields only; ticket adds `CancelToken` (or equivalent) on [Public types](../../../../src/CloudAgents/PublicTypes.fs) line 64.
[ ] **Gap — linked token in `streamRun`:** staging passes `deadline.Token` from `deadlineSource args.MaxWaitMs` only ([Cursor HTTP](../../../../src/CloudAgents/Internal/CursorHttp.fs) lines 619, 628, 635); no run token input.
[ ] **Gap — `with` handler:** staging returns `Error "timeout"` when `deadline.IsCancellationRequested` (lines 637–638); staging never returns `Error "cancelled"` from an exception when only the run token fires — cancel today comes from SSE `CANCELLED` parsing (lines 509, 613 comment).
[ ] **Gap — Actor token in args:** `complete` builds `StreamArgs` without `Async.CancellationToken` ([Run agent actor](../../../../src/Server/RunAgentActor.fs) lines 313–317); `runStream` already reads `Async.CancellationToken` at lines 266–273 but does not pass it into `StreamArgs`.
[ ] **Gap — other builders:** console, tests, and fakes must pass `CancellationToken.None` per ticket — none of the six construction sites set a cancel token today.
[ ] **Gap — `baseUrl` seam:** `let private baseUrl = "https://api.cursor.com/v1"` line 13 in [Cursor HTTP](../../../../src/CloudAgents/Internal/CursorHttp.fs); no public or internal setter; smallest seam is a mutable ref or internal function used only inside `CursorHttp.fs` for stream URL composition line 623 (and optionally cancel URL if the test hits cancel — new test needs stream GET only).
[ ] **Gap — new test:** no test blocks a live read with headers then silent body; implement per [03 — Our cancel stops the live Cursor stream](../issues/03-our-cancel-stops-the-live-cursor-stream/03-our-cancel-stops-the-live-cursor-stream-ticket.md) process step 4.
[ ] **New test seam — observe:** call `CursorHttp.streamRun` from a test module with `open Gambol.CloudAgents.Internal` (same as [Cursor HTTP JSON tests](../../../../tests/CloudAgents.Tests/CursorHttpJsonTests.fs)); point `baseUrl` at `http://127.0.0.1:<port>/v1`; `MaxWaitMs = None`; hold run `CancellationTokenSource`; cancel after headers; assert `fst` is `Error "cancelled"` within ~500 ms; wrap test in an outer timeout (e.g. 2 s) so pre-fix hangs fail fast.
[ ] **Alternate seam — observe:** `AgentRunner.streamUntilComplete` with fake unset asserts `Error(ApiError("cancelled", _))` through `endedCancelled` / `streamStopped` without changing adapter — requires the same local server and `baseUrl` hook.
[ ] **`complete` and `Async.CancellationToken`:** `complete` is `async { ... }` inside `runBody` → `actorFn` → `Async.Start(..., row.cancel.Token)` ([Run agent actor](../../../../src/Server/RunAgentActor.fs) lines 303–319, 381–399, 420–434; [Core actor pool](../../../../src/Server/Core/CoreActorPool.fs) lines 304–306) — `let! ct = Async.CancellationToken` in `complete` is valid.
[ ] **`streamRun` with-block today:** on exception, `deadline.IsCancellationRequested` → `Error "timeout", state`; else `Error $"Request failed: {ex.Message}", state` — lines 636–640; not `Error "request failed"` as a fixed string.
[ ] **`CursorAdapter` cancel mapping:** `endedCancelled` true for `msg = "cancelled"` → `streamStopped` emits `RunCancelled` and `Error cancelledRun` (`ApiError("cancelled", "Agent run was cancelled")`) lines 142–144; `"timeout"` is not cancelled and becomes `AgentError.Timeout` via `fromHttpError` line 46–47.
[ ] **`RunAgentActor.failedFromStream`:** `ApiError("cancelled", _)` → `CompleteCancelled` lines 116–117.
[ ] **File lengths (800-line guard):** [Cursor HTTP](../../../../src/CloudAgents/Internal/CursorHttp.fs) 667 lines; [Run agent actor](../../../../src/Server/RunAgentActor.fs) 446; [Cursor adapter](../../../../src/CloudAgents/Internal/CursorAdapter.fs) 166; [Public types](../../../../src/CloudAgents/PublicTypes.fs) 113 — room below 800.
[ ] **Public style:** `StreamArgs` lives in namespace `Gambol.CloudAgents` without module wrapper; `[<RequireQualifiedAccess>]` applies to `AgentMessage` only ([Public types](../../../../src/CloudAgents/PublicTypes.fs) line 110); test modules use `Gambol.CloudAgents.Tests.<MultiWord>` and backtick fact names.
[ ] **Ticket line drift:** `CursorHttp.cancelRun` starts at line 643 on staging (ticket cites 642 for the cancel POST block); `streamRun` entry line 614 matches.
[ ] **Ticket claim held — pool cancel:** `runDrop` and `clearLive` cancel `row.cancel` — confirmed.
[ ] **Ticket claim held — `MaxWaitMs = None` in product:** `complete` and console `streamForResult` use `None` — lines 317 and 191 respectively.
[ ] **Ticket claim held — `streamFake` unchanged scope:** receives `StreamArgs`, does not construct it — [Agent runner fake](../../../../src/CloudAgents/AgentRunnerFake.fs) line 306.
[ ] **Wrong / unverified in ticket (not code contradictions):** silent-connection reproduction and default `HttpClient` 100 s body-read timeout remain suspected, not proven in repo tests.
[ ] **Targeted test invocation for this slice:** after edits, `dotnet test tests/CloudAgents.Tests --filter 'FullyQualifiedName~<NewOrExtendedTestClass>'` plus `dotnet test tests/Server.Tests --filter 'FullyQualifiedName~ResetBetweenTestsHangTests'`; optionally `scripts/agent-test.sh` with no args when those files differ from `origin/staging`.