# 01 — The reset between Server tests can hang — implement scope

Scope for ticket [01 — The reset between Server tests can hang](../issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md). Mode: implement.

### Signatures

[ ] **Server test reset `resetBetweenTests`** — `Gambol.Server.ServerTestReset.resetBetweenTests : string -> Task<unit>` in [ServerTestReset.fs](../../src/Server/ServerTestReset.fs).

[ ] **Test backend `resetTestDatabase`** — `Gambol.Server.Tests.TestBackend.resetTestDatabase : string -> Task<unit>` forwards to `ServerTestReset.resetBetweenTests` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **Test backend `createClientForDir`** — `Gambol.Server.Tests.TestBackend.createClientForDir : string -> HttpClient` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **Test backend `createClientForDirWithoutCookie`** — `Gambol.Server.Tests.TestBackend.createClientForDirWithoutCookie : string -> HttpClient` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **Test backend `DrainWhenDisposedHandler.Dispose`** — calls `ServerRunRegistry.drainBackground ()` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **Server run registry `ServerRunStop`** — `[<RequireQualifiedAccess>] type internal ServerRunStop = | Host of (unit -> unit) | ParseUnblock of (unit -> unit) | ParseJoin of (unit -> unit) | PersistUnblock of (unit -> unit) | PersistJoin of (unit -> unit) | Pool of (unit -> unit) | Mailbox of (unit -> unit)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **Server run registry registration** — `register`, `registerHost`, `registerParseUnblock`, `registerParseJoin`, `registerPersistUnblock`, `registerPersistJoin`, `registerPool`, `registerMailbox`, `track : Task -> unit`, `notePersistQueued`, `notePersistFinished`, `persistPendingCount`, `drainBackground`, `stopAll`, `afterSlice` in module `ServerRunRegistry` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **Server run registry `waitOutstanding`** — `private waitOutstanding : unit -> unit` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **Server run registry `finishWorkers`** — `private finishWorkers : ServerRunStop list -> unit` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **Parse thread `ParseThreadDeps`** — record with `dataDir`, `consumer`, `push`, `getGraph`, `postOps`, `markUnparsed`, `finishParse` in [ParseThread.fs](../../src/Server/ParseThread.fs).

[ ] **Parse thread `start` / `startPacedParse` / `bootCore`** — `start : ParseThreadDeps -> unit`, `startPacedParse : ParseThreadDeps -> (unit -> unit) -> unit`, `bootCore : CoreBoot -> CoreRuntime` in [ParseThread.fs](../../src/Server/ParseThread.fs).

[ ] **Parse thread `parseOne` / `loop`** — `private parseOne : InnerDeps -> NodeId -> Async<unit>`, `private loop : InnerDeps -> (unit -> unit) -> unit` in [ParseThread.fs](../../src/Server/ParseThread.fs).

[ ] **Persist thread `PersistThreadDeps`** — record with `currentState`, `take`, `persistNode`, `postNotice` in [PersistThread.fs](../../src/Server/Core/PersistThread.fs).

[ ] **Persist thread `startPacedPersist` / `start`** — `startPacedPersist : PersistThreadDeps -> (unit -> unit) -> unit -> unit`, `start : PersistThreadDeps -> unit -> unit` in [PersistThread.fs](../../src/Server/Core/PersistThread.fs).

[ ] **Core actor pool `CoreActorPool`** — record including `cancelLiveActors : unit -> unit` in [CoreActorPool.fs](../../src/Server/Core/CoreActorPool.fs).

[ ] **Core actor pool `clearLive`** — `private clearLive : unit -> unit` registered via `ServerRunRegistry.registerPool clearLive` in `newPool` in [CoreActorPool.fs](../../src/Server/Core/CoreActorPool.fs).

[ ] **Route registration host stop** — `registerRunningHost : AmbitApp -> unit` registers `ServerRunRegistry.registerHost` closure in [RouteRegistration.fs](../../src/Server/RouteRegistration.fs).

[ ] **CloudAgents `StreamArgs`** — `{ Config: RunnerConfig; AgentId: string; RunId: string; MaxWaitMs: int option }` in [PublicTypes.fs](../../src/CloudAgents/PublicTypes.fs).

[ ] **CloudAgents `StreamFold`** — `{ Seed: 'a; OnEvent: 'a -> AgentStreamEvent -> 'a }` in [PublicTypes.fs](../../src/CloudAgents/PublicTypes.fs).

[ ] **CloudAgents `StartArgs`** — `{ Config; Prompt; Repos; Options }` in [PublicTypes.fs](../../src/CloudAgents/PublicTypes.fs).

[ ] **Agent runner public API** — `setFake`, `setFakeStream`, `waitForCancel`, `fakeCancelCount`, `start`, `poll`, `cancel`, `waitUntilComplete`, `streamUntilComplete` in module `AgentRunner` in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs).

[ ] **Agent runner fake `FakeRun`** — `private type FakeRun = { Ids: string * string; Started: DateTime; MaxWaitMs: int option }` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **Agent runner fake internals** — `withFlight`, `setFake`, `setFakeStream`, `waitForCancel`, `startFake`, `pollFake`, `cancelFake`, `streamFake`, `waitFakeStream`, `pastDeadline`, `interruption`, `trySet`, `trySetStream` in module `AgentRunnerFake` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **Run agent actor stream path** — `private streamUntilDone`, `private complete`, `private runStream`, `private requestCancel` in [RunAgentActor.fs](../../src/Server/RunAgentActor.fs).

[ ] **Ask cancel harness helpers** — `clearFake` (private), `withFake`, `withFakeStream`, `hangUntilCancel`, `waitFakeCancelled`, `clearGrokFake`, `withGrokFake`, `withGrokFakeStream`, `hangUntilGrokCancel`, `waitGrokFakeCancelled` in [AskCancelHarness.fs](../../tests/Server.Tests/AskCancelHarness.fs).

[ ] **Database setup `resetAgentCacheForTest`** — `let resetAgentCacheForTest () = ()` in [DatabaseSetup.fs](../../src/Server/DatabaseSetup.fs).

[ ] **Database `resetStoredTables`** — `let resetStoredTables (connectionString: string) : Task<unit>` in [Database.fs](../../src/Server/Database.fs).

[ ] **Core mailbox bounded change work** — `runBounded : int -> (unit -> Result<'a, string>) -> Result<'a, string>` with `ChangeProcessingTimeoutMs = 8000` in [CoreMailboxEvents.fs](../../src/Server/Core/CoreMailboxEvents.fs).

### Match sites

[ ] **Server test reset calls `stopAll`** — `ServerTestReset.resetBetweenTests` calls `ServerRunRegistry.stopAll ()` in [ServerTestReset.fs](../../src/Server/ServerTestReset.fs).

[ ] **Test backend forwards reset** — `TestBackend.resetTestDatabase` calls `ServerTestReset.resetBetweenTests connStr` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **`createClientForDirWithoutCookie` calls reset** — synchronous `resetTestDatabase connStr |> GetAwaiter().GetResult()` before `WebApplicationFactory` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **`createClientForDir` calls `createClientForDirWithoutCookie`** — then `withDevelopmentCookie` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **`createClientForDirWithAuth` calls reset** — same `resetTestDatabase` pattern as `createClientForDirWithoutCookie` in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **`stopAll` sequence** — `stopAll` calls `drainBackground ()`, `takeStops ()`, host `run`, then `waitOutstanding ()` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`drainBackground` partition** — `takeStops` partitions `ServerRunStop.Host` from other stops, calls `finishWorkers` on non-hosts, `restoreHosts` on hosts in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`finishWorkers` pool match** — `run (function ServerRunStop.Pool stop -> Some stop | _ -> None)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`finishWorkers` parse unblock match** — `run (function ServerRunStop.ParseUnblock stop -> Some stop | _ -> None)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`finishWorkers` parse join match** — `run (function ServerRunStop.ParseJoin stop -> Some stop | _ -> None)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`finishWorkers` mailbox match** — `run (function ServerRunStop.Mailbox stop -> Some stop | _ -> None)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`finishWorkers` persist unblock match** — `run (function ServerRunStop.PersistUnblock stop -> Some stop | _ -> None)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`finishWorkers` persist join match** — `run (function ServerRunStop.PersistJoin stop -> Some stop | _ -> None)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`stopAll` host match** — `run (function ServerRunStop.Host stop -> Some stop | _ -> None)` in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **`waitOutstanding` task wait** — filters incomplete tasks, `task.Wait()` per task, recurses in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs).

[ ] **Parse stack registers `ParseUnblock`** — `ServerRunRegistry.registerParseUnblock requestStop` in `ParseStack.create` in [ParseStack.fs](../../src/Server/ParseStack.fs).

[ ] **Parse thread registers `ParseJoin`** — `ServerRunRegistry.registerParseJoin join` where `join` calls `thread.Join()` in `startInner` in [ParseThread.fs](../../src/Server/ParseThread.fs).

[ ] **Parse thread `bootCore` starts parse** — `startInner` with `ServerRunRegistry.afterSlice` pace in [ParseThread.fs](../../src/Server/ParseThread.fs).

[ ] **Parse thread consumer match** — `loop` matches `deps.consumer ()` with `None` exit or `Some fileId` then `parseOne |> Async.RunSynchronously` in [ParseThread.fs](../../src/Server/ParseThread.fs).

[ ] **Persist request stack registers `PersistUnblock`** — `registerPersistUnblock (fun () -> stop stack)` in `PersistRequestStack.create` in [PersistRequestStack.fs](../../src/Server/Core/PersistRequestStack.fs).

[ ] **Persist thread registers `PersistJoin`** — `registerPersistJoin join` where `join` calls `thread.Join()` in `startPacedPersist` in [PersistThread.fs](../../src/Server/Core/PersistThread.fs).

[ ] **File agent starts paced persist** — `PersistThread.startPacedPersist` caller in [FileAgent.fs](../../src/Server/Core/FileAgent.fs).

[ ] **Db agent starts paced persist** — `PersistThread.startPacedPersist` caller in [DbAgent.fs](../../src/Server/Core/DbAgent.fs).

[ ] **Core actor pool registers pool stop** — `ServerRunRegistry.registerPool clearLive` in `newPool` in [CoreActorPool.fs](../../src/Server/Core/CoreActorPool.fs).

[ ] **`clearLive` cancels live rows** — `Map.iter (fun _ row -> row.cancel.Cancel())` after clearing maps in [CoreActorPool.fs](../../src/Server/Core/CoreActorPool.fs).

[ ] **Core mailbox registers shutdown** — `ServerRunRegistry.registerMailbox shutdown` in `armMailbox` in [CoreMailboxLoop.fs](../../src/Server/Core/CoreMailboxLoop.fs).

[ ] **Core mailbox shutdown posts** — `mailbox.PostAndReply CoreQueue.Shutdown` inside registered shutdown in [CoreMailboxLoop.fs](../../src/Server/Core/CoreMailboxLoop.fs).

[ ] **Core mailbox startup tracks task** — `ServerRunRegistry.track task` on prelude `Task.Run` in `runUntil` in [CoreMailboxLoop.fs](../../src/Server/Core/CoreMailboxLoop.fs).

[ ] **Core mailbox events tracks bounded work** — `ServerRunRegistry.track task` in `runBounded` in [CoreMailboxEvents.fs](../../src/Server/Core/CoreMailboxEvents.fs).

[ ] **Route registration registers host** — `registerRunningHost` calls `registerHost` with `app.StopAsync().GetAwaiter().GetResult()` in [RouteRegistration.fs](../../src/Server/RouteRegistration.fs).

[ ] **`AgentRunner.streamUntilComplete` fake branch** — `match AgentRunnerFake.statusHandler () with | Some _ -> AgentRunnerFake.streamFake args fold` (no `withFlight`) in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs).

[ ] **`AgentRunner.streamUntilComplete` live branch** — `| None -> AgentRunnerFake.withFlight (fun () -> Internal.CursorAdapter.streamRun args fold)` in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs).

[ ] **`AgentRunner.cancel` fake branch** — `| Some _ -> AgentRunnerFake.cancelFake agentId runId` in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs).

[ ] **`streamFake` calls `waitFakeStream`** — `match waitFakeStream run with` then `emitFakeStream` or `stopWith` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`waitFakeStream` interruption match** — `match interruption run with | Some stop -> Error stop | None ->` poll loop in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`interruption` cancel match** — `if isCancelled run.Ids` returns `RunCancelled` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`interruption` deadline match** — `elif pastDeadline run.Started run.MaxWaitMs` returns `RunFailed "timeout"` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`pastDeadline` on `None` max** — `match maxWaitMs with | None -> false` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`trySet` in-flight guard** — `if !inFlight > 0 then false` else clears `handler`, `results`, `cancelled`, `streamEnded` when setting in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`trySet` clears cancel pulse on None** — `match next with | None -> cancelPulse.Set()` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`trySetStream` in-flight guard** — refuses when `!inFlight > 0` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **`startFake` queues pool work** — `ThreadPool.QueueUserWorkItem` wrapping `withFlight` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **Run agent actor builds `StreamArgs` with no max** — `MaxWaitMs = None` in `complete` before `streamUntilDone` in [RunAgentActor.fs](../../src/Server/RunAgentActor.fs).

[ ] **Run agent actor streams via `AgentRunner.streamUntilComplete`** — `streamUntilDone` passes `fun fold -> AgentRunner.streamUntilComplete args fold` to `runStream` in [RunAgentActor.fs](../../src/Server/RunAgentActor.fs).

[ ] **Run agent actor cancel on async cancel** — `requestCancel` calls `AgentRunner.cancel` when fake handler is set in [RunAgentActor.fs](../../src/Server/RunAgentActor.fs).

[ ] **Actor schedule starts async body** — `CoreActorPool.runSchedule` uses `Async.Start(runReturned ..., row.cancel.Token)` in [CoreActorPool.fs](../../src/Server/Core/CoreActorPool.fs).

[ ] **Ask cancel harness `withFake` finally** — `clearFake ()` after test body in [AskCancelHarness.fs](../../tests/Server.Tests/AskCancelHarness.fs).

[ ] **Ask cancel harness `clearFake` caller** — spins on `AgentRunner.setFake None` up to two seconds in [AskCancelHarness.fs](../../tests/Server.Tests/AskCancelHarness.fs).

[ ] **Production events door test client** — ``production events door replies unknown actor`` calls `createClientForDir (newTempDir ())` in [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs).

[ ] **Test actor hello `withHost` reset** — `ServerTestReset.resetBetweenTests (requireDbConnStr ())` before host creation in [TestActorHelloTests.fs](../../tests/Server.Tests/TestActorHelloTests.fs).

### Existing tests

[ ] **Agent runner fake `setFake Some routes start and stream without HTTP`** — file [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); checks fake `start` and `streamUntilComplete` with `MaxWaitMs = Some 2000` return expected text.

[ ] **Agent runner fake `setFake None restores CursorAdapter reject`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); after clear, live `start` returns `AuthenticationFailed` for missing key.

[ ] **Agent runner fake `setFake yields Failed unauthorized named Cursor`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); failed status surfaces as `ApiError("failed", msg)`.

[ ] **Agent runner fake `setFake refuses while a handler is in flight`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); `setFake None` returns false while `startFake` worker runs.

[ ] **Agent runner fake `hanging fake stream waits until cancel`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); status handler blocks on `waitForCancel 8000`; stream thread ends on cancel.

[ ] **Agent runner fake `streamUntilComplete emits fake stream events`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); full stream sequence with `MaxWaitMs = None`.

[ ] **Agent runner fake `fake stream delivers deltas one at a time`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); incremental fold with `MaxWaitMs = None`.

[ ] **Agent runner fake `fake stream error delivers RunFailed to the fold`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).

[ ] **Agent runner fake `fake stream cancel mid-stream delivers RunCancelled`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).

[ ] **Agent runner fake `fake cancel mid-stream is requested once then not cancellable`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).

[ ] **Agent runner fake `fake cancel after stream finished is not cancellable`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).

[ ] **Agent runner fake `fake cancel after poll Finished is not cancellable`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).

[ ] **Agent runner fake `fake stream honors MaxWaitMs with RunFailed timeout`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); `MaxWaitMs = Some 100` yields `AgentError.Timeout` and fold saw `RunFailed "timeout"`.

[ ] **Agent runner fake `partial fake stream waits until cancel`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs); stream with only `AssistantText` and no terminal event ends on cancel.

[ ] **Agent runner fake `setFake handler yields Failed not Finished`** — [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).

[ ] **Agent runner `streamUntilComplete is the completion path`** — [AgentRunnerTests.fs](../../tests/CloudAgents.Tests/AgentRunnerTests.fs); live path with fake key and `MaxWaitMs = Some 500` accepts timeout or error.

[ ] **Test actor command error `production events door replies unknown actor`** — [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs); HTTP `createClientForDir`, posts unknown `?` command, expects 400 with `unknown actor` and no lifecycle rows.

[ ] **Test actor command error `TestActor non-hello command fails without Owned child`** — [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs); in-process host, not reset path.

[ ] **Test actor command error `TestActor non-hello preserves Focus Children and posts no Change`** — [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs).

[ ] **Test actor command error `TestActor ?test hello posts Owned hello and succeeds`** — [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs).

[ ] **Test actor command error `?test Run refuses a blank authority before ActorOrder`** — [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs).

[ ] **Test actor command error `?test Run admits the caller and queues ActorOrder`** — [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs).

[ ] **Test actor command error `postPlacedOrder of an absent ClientRequestActor replies unknown actor`** — [TestActorCommandErrorTests.fs](../../tests/Server.Tests/TestActorCommandErrorTests.fs).

[ ] **Test actor hello `withHost` preamble** — [TestActorHelloTests.fs](../../tests/Server.Tests/TestActorHelloTests.fs); calls `ServerTestReset.resetBetweenTests` before each test host; no assertion on reset duration or failure mode.

[ ] **Agent actor stream `fake stream deltas add Focus children without text-edit`** — [AgentActorStreamTests.fs](../../tests/Server.Tests/AgentActorStreamTests.fs); uses `withFakeStream` from Ask cancel harness.

[ ] **Agent actor stream `next open angle commits Focus child before next tag closes`** — [AgentActorStreamTests.fs](../../tests/Server.Tests/AgentActorStreamTests.fs).

[ ] **Agent actor stream `cancel mid-stream drops live and keeps streamed children`** — [AgentActorStreamTests.fs](../../tests/Server.Tests/AgentActorStreamTests.fs); uses `hangUntilCancel` and `withFakeStream`.

[ ] **Cancel by focus `posted Cancel cancels a hanging Focus by NodeId`** — [CancelByFocusTests.fs](../../tests/Server.Tests/CancelByFocusTests.fs); `withFake` + `hangUntilCancel`.

[ ] **Reset hang regression test** — no test in `tests/Server.Tests` or `tests/CloudAgents.Tests` leaves a non-terminating fake stream and then calls `resetTestDatabase` or `resetBetweenTests` with a completion or loud-failure assertion.

[ ] **Build cause file `01-build.md`** — no file at `plan/test-reset-hang/issues/01-reset-between-server-tests-can-hang/01-build.md` on this checkout.

### Copy-from

[ ] **Ask cancel harness `clearFake`** — function `clearFake` in [AskCancelHarness.fs](../../tests/Server.Tests/AskCancelHarness.fs); spins up to two seconds until `AgentRunner.setFake None` succeeds.

[ ] **CloudAgents tests `clearFake`** — same two-second bounded spin in [AgentRunnerFakeTests.fs](../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs).

[ ] **Ask cancel harness `waitUntil`** — `waitUntil remainingMs` polls every 10 ms until check succeeds or budget exhausted in [AskCancelHarness.fs](../../tests/Server.Tests/AskCancelHarness.fs).

[ ] **Test backend `waitForNotices`** — two-second timeout poll loop in [TestBackend.fs](../../tests/Server.Tests/TestBackend.fs).

[ ] **Agent runner fake `waitForCancel`** — `cancelPulse.WaitOne(timeoutMs)` in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **Agent runner `waitUntilComplete`** — `waitLive` with `pastDeadline` and `Thread.Sleep pollIntervalMs` loop in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs).

[ ] **Core mailbox `runBounded`** — `Task.WaitAny` with `ChangeProcessingTimeoutMs` and tracked task in [CoreMailboxEvents.fs](../../src/Server/Core/CoreMailboxEvents.fs).

[ ] **Change endpoint resilience `timeout`** — `pending.WaitAsync(TimeSpan.FromSeconds(2.0))` wrapper in [ChangeEndpointResilienceTests.fs](../../tests/Server.Tests/ChangeEndpointResilienceTests.fs).

[ ] **Agent runner fake deadline path** — `pastDeadline` + `interruption` + `emitFakeStream` empty-queue branch already ends stream with `RunFailed "timeout"` when `MaxWaitMs` is `Some` (proved by ``fake stream honors MaxWaitMs with RunFailed timeout``).

### implement

[ ] **Rule — No endless reset** — ticket requires every reset wait to finish or hit a bound; today `thread.Join()`, `task.Wait()`, and `app.StopAsync().GetAwaiter().GetResult()` in the reset chain have no timeout in [ServerRunRegistry.fs](../../src/Server/ServerRunRegistry.fs), [ParseThread.fs](../../src/Server/ParseThread.fs), [PersistThread.fs](../../src/Server/Core/PersistThread.fs), and [RouteRegistration.fs](../../src/Server/RouteRegistration.fs).

[ ] **Rule — Loud failure** — ticket requires a named test and wait target on bound expiry; today `resetBetweenTests` returns `Task<unit>` and propagates only ordinary exceptions, with no reset-specific failure message in [ServerTestReset.fs](../../src/Server/ServerTestReset.fs).

[ ] **Rule — Fake stream ends** — ticket requires every fake stream to end by result, cancel, or timeout; today `waitFakeStream` recurses with `Thread.Sleep fakePollMs` when `streamFromStored` is `None` and `interruption` is `None`, which can continue forever when `MaxWaitMs` is `None` and ids are not cancelled in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **Rule — Cause recorded** — ticket requires cause in `01-build.md`; that file is absent under `plan/test-reset-hang/issues/01-reset-between-server-tests-can-hang/` on this checkout.

[ ] **Rule — Product unchanged** — ticket limits edits to test support and fake runner unless cause is product code; no implementer change yet on this checkout.

[ ] **What-to-build — Find the cause** — ticket requires documented chain from `resetBetweenTests` to `waitFakeStream` in `01-build.md`; no such document exists yet.

[ ] **What-to-build — Fake stream ends** — ticket requires code change so cleared-fake or cancelled-actor streams cannot poll forever; code still allows unbounded `waitFakeStream` / `emitFakeStream` polling when stored events and terminal results are absent and `MaxWaitMs` is `None`.

[ ] **What-to-build — Reset is bounded** — ticket requires bounded waits and loud failure in reset; `ServerTestReset.resetBetweenTests` still only calls unbounded `ServerRunRegistry.stopAll ()` before cache and DB clears.

[ ] **What-to-build — Test** — ticket requires a new test that runs reset after a non-completing fake stream; no such test exists; nearest patterns are CloudAgents cancel tests and `clearFake` spin, not `resetTestDatabase`.

[ ] **What-to-build — Full suite** — ticket requires multi-run suite report; no `01-build.md` or scope-era artifact records run counts on this checkout.

[ ] **Named new test — observe via `resetTestDatabase` / `resetBetweenTests`** — a regression test can call public `Gambol.Server.Tests.TestBackend.resetTestDatabase` or `Gambol.Server.ServerTestReset.resetBetweenTests` after starting a fake stream that does not store terminal events; success is completing or failing within a test-side time bound without hanging the test process.

[ ] **Named new test — observe via fake runner seam** — the same test can set `AgentRunner.setFake` / `setFakeStream` (public in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs)) to hold a stream open, then assert reset outcome; cancel/timeout behavior remains visible through `AgentRunner.cancel` and `AgentRunner.fakeCancelCount` only while `statusHandler` is `Some`.

[ ] **Ticket claim — `streamUntilComplete` not in `inFlight`** — matches code: fake path calls `streamFake` without `withFlight` while `startFake` uses `withFlight` on the thread pool in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs) and [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **Ticket claim — Run agent `MaxWaitMs = None`** — matches `RunAgentActor.complete` stream args in [RunAgentActor.fs](../../src/Server/RunAgentActor.fs).

[ ] **Ticket claim — `trySet` clears cancelled set on clear** — matches `trySet` resetting `cancelled := Set.empty` when `inFlight` is zero in [AgentRunnerFake.fs](../../src/CloudAgents/AgentRunnerFake.fs).

[ ] **Ticket claim — `clearLive` does not join actor bodies** — matches `clearLive` only calling `row.cancel.Cancel()` in [CoreActorPool.fs](../../src/Server/Core/CoreActorPool.fs).

[ ] **Ticket claim — `AgentRunner.cancel` uses `cancelFake` only with fake handler** — matches `match AgentRunnerFake.statusHandler () with | Some _ -> cancelFake | None -> CursorAdapter` in [AgentRunner.fs](../../src/CloudAgents/AgentRunner.fs).