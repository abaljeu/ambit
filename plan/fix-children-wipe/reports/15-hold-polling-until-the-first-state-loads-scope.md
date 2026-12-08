# [15 — Hold polling until the first state loads](../issues/15-hold-polling-until-the-first-state-loads/15-hold-polling-until-the-first-state-loads-ticket.md) — write-ticket scope

### Signatures
- [ ] `src/Client/App.fs` — `let createRuntime (initialModel: VM) =`
- [ ] `src/Client/Program.fs` — `let rec private loadFromState () =`
- [ ] `src/Client/Program.fs` — `let private finishPaint (response: StateResponse) (localLog: Ev list) =`
- [ ] `src/Client/Program.fs` — `let private runBootPoll () =`
- [ ] `src/Client/Program.fs` — `let private ensurePolling () =`
- [ ] `src/Client/App.fs` — inside `createRuntime`, `let pollForRemoteChanges () =`
- [ ] `src/Client/App.fs` — inside `createRuntime`, `document.addEventListener("visibilitychange", fun _ -> ...)`
- [ ] `src/Client/App.fs` — inside `createRuntime`, `and runPollServer (eventId: EventId) : unit =`
- [ ] `src/Client/JsInterop.fs` — `let isDocumentHidden () : bool =`
- [ ] `src/Client/UpdateCodec.fs` — `let encodePollRequestBody (request: PollRequest) : string =`
- [ ] `src/Client/UpdateCodec.fs` — `let decodeStateResponse (text: string) : Result<StateResponse, string> =`
- [ ] `src/Shared/ApiResponses.fs` — `type StateResponse = { graph: Graph; eventId: Gambol.Shared.EventId; isReady: bool; seedLiveFocusIds: Set<NodeId> }`
- [ ] `src/Shared/ViewModel.fs` — `type SystemMsg = | StateLoaded of StateResponse | ... | PollTick | ...`
- [ ] `src/Shared/ViewModel.fs` — `type VM = { ... eventId: EventId ... syncInfo: SyncInfo ... }`
- [ ] `src/Shared/History.fs` — `type ActorStart = { zoomId: NodeId; focusId: NodeId; runDefinitionId: NodeId; graphIds: NodeId list; eventId: EventId }`
- [ ] `src/Shared/CommandRequest.fs` — `let actorStart (graph: Graph) (siteMap: SiteMap) (zoomId: NodeId) (focusId: NodeId) (runDefinitionId: NodeId) (eventId: EventId) : ActorStart =`
- [ ] `src/Client/UpdateHelpers.fs` — `let currentPollRequest (eventId: EventId) (model: VM) : PollRequest =`
- [ ] `src/Client/UpdateHelpers.fs` — `let loadSaveCommandRequest (operation: LoadSaveOperation) (prePick: LoadSavePrePick) (model: VM) : LoadSaveCommandRequest =`
- [ ] `src/Client/UpdateHelpers.fs` — `let tryStartLoadFetch (model: VM) : SyncInfo * Effect list =`
- [ ] `src/Shared/SyncPlanner.fs` — `let tryStartPoll (eventId: Gambol.Shared.EventId) (syncInfo: SyncInfo) : SyncInfo * Effect list =`
- [ ] `src/Client/Update.fs` — `let update (msg: Msg) (model: VM) : VM * Effect list =`
- [ ] `src/Client/UpdateSave.fs` — `let saveOpFor (prePick: LoadSavePrePick) (model: VM) : VM * Effect list =`
- [ ] `src/Client/UpdateWorkspaceLoad.fs` — `let loadOpFor (prePick: LoadSavePrePick) (model: VM) : VM * Effect list =`
- [ ] `src/Client/LoadSaveCommandClient.fs` — `let run dispatch plan request : unit =`
- [ ] `src/Shared/ViewModelSync.fs` — `type Effect = | PollServer of eventId: EventId | SubmitLoadSaveCommand of LoadSaveCommandRequest * WorkspaceUploadAction option | ...`
- [ ] `src/Server/Api.fs` — `let postPoll (handle: CoreChangesDoor) (buildEpochSec: int) (pageBuildEpochSec: int) (body: string) : Async<IResult> = async { ... }`

### Match sites
- [ ] `src/Client/Program.fs` `Program` module entry calls `createRuntime initialModel` then later `loadFromState ()` at module load.
- [ ] `src/Client/App.fs` `createRuntime` registers `document.addEventListener("visibilitychange", ...)` before `createRuntime` returns.
- [ ] `src/Client/App.fs` visibility handler calls `recordActivity false` and `pollForRemoteChanges ()` when the document becomes visible.
- [ ] `src/Client/App.fs` `pollForRemoteChanges` dispatches `SysMsg PollTick` when `shouldPoll` is true.
- [ ] `src/Client/Update.fs` `update` matches `SysMsg PollTick` and calls `SyncPlanner.tryStartPoll model.eventId model.syncInfo`.
- [ ] `src/Client/App.fs` `runEffect` matches `PollServer eventId` and calls `runPollServer eventId`.
- [ ] `src/Client/App.fs` `runPollServer` POSTs `encodePollRequestBody (currentPollRequest eventId model)` to `/$"{currentFile}/poll"`.
- [ ] `src/Client/Program.fs` `loadFromState` `fetchGet` success path calls `finishPaint response []`.
- [ ] `src/Client/Program.fs` `finishPaint` dispatches `SysMsg (StateLoaded response)` then `ensurePolling ()` then `runBootPoll ()`.
- [ ] `src/Client/App.fs` `dispatch` special-cases `SysMsg (StateLoaded _)` for `restoreSessionState`, `mergePendingAfterLoad`, and full `View.render`.
- [ ] `src/Client/Update.fs` `update` matches `SysMsg (StateLoaded response)` and sets `eventId = response.eventId` from the server's GraphAtEvent snapshot.
- [ ] `src/Client/CommandDock.fs` `renderCommandButtons` runs on every `dispatch` and builds dock buttons that call command `run` handlers on click.
- [ ] `src/Client/Commands.fs` `commandRegistry` maps Load and Save to `loadOp` / `saveOp` (and git/desk variants).
- [ ] `src/Client/UpdateSave.fs` `saveOpFor` emits `SubmitLoadSaveCommand (loadSaveCommandRequest LoadSaveOperation.Save prePick model, None)`.
- [ ] `src/Client/UpdateWorkspaceLoad.fs` `loadOpFor` emits `SubmitLoadSaveCommand` with `loadSaveCommandRequest` or a `loadRequestFor` `start` record carrying `eventId = model.eventId`.
- [ ] `src/Client/App.fs` `runEffect` matches `SubmitLoadSaveCommand` and calls `LoadSaveCommandClient.run dispatch plan request`.
- [ ] `src/Shared/RunLaunch.fs` `queueStart` posts `EventBody.ActorStart request` where `request.eventId` came from `CommandRequest.actorStart` / the caller's `model.eventId`.
- [ ] `src/Server/Api.fs` `postPoll` decodes `PollRequest` and calls `eventsThroughSnapshot handle request.eventId answer.state.eventId`.
- [ ] `src/Server/Api.fs` `eventsThroughSnapshot` calls `CoreDoor.getEventsSince handle after` when the snapshot event id is after the client cursor.
- [ ] `src/Server/Core/CoreMailboxLoop.fs` `runQuery` handles `Query.EventsSince (after, reply)` via `replyEventsSince context after`.
- [ ] `src/Server/Core/CoreMailboxLoop.fs` `replyEventsSince` uses `EventLog.since after log` when `EventLog.coversCursor after log`.
- [ ] `src/Shared/EventLog.fs` `EventLog.since after` keeps events with `EventId.value event.id > EventId.value after`, so event id `EventId.zero` returns every stored event in the hot log.

### Existing tests
- [ ] No test in `tests/` names `visibilitychange`, `loadFromState`, client boot `StateLoaded`, Poll with event id 0 before first state, or early Save/Load before state; searched `tests/Shared.Tests/` and `tests/Server.Tests/` with those terms.
- [ ] `tests/Shared.Tests/SyncPlannerTests.fs` ``tryStartPoll emits PollServer when idle with empty queue`` checks `PollServer` carries the `model.eventId` argument when that argument is `EventIdFixtures.storedId 5`, not a pre-state zero case.
- [ ] `tests/Server.Tests/BrowserResidencyClientTests.fs` ``Poll answer chains the next Included residency Want`` drives `Update.update` with `SysMsg (PollDone ...)` on a hand-built `VM` and asserts a follow-on `PollServer` effect.
- [ ] `tests/Server.Tests/LoadSaveCommandClientTests.fs` ``Command surface keeps Load and Save pre-picks`` runs command updaters on `VmTestHelpers.emptyModel` (which has `eventId = EventId.zero`) and expects `SubmitLoadSaveCommand` today without a state gate.
- [ ] `tests/Shared.Tests/SerializationTests.fs` ``StateResponse round-trip preserves startup readiness`` round-trips a `StateResponse` including `eventId`.
- [ ] `tests/Server.Tests/ApiGetStateTests.fs` exercises GET `/{file}/state` decode and does not cover client boot Poll gating.

### Copy-from
- [ ] `src/Client/Program.fs` `finishPaint` already orders work so `SysMsg (StateLoaded response)` runs before `ensurePolling ()` and `runBootPoll ()`, which is the boot sequence that should own the first Poll cursor.
- [ ] `src/Client/StatusView.fs` `renderSyncStatus` treats `not model.syncInfo.isServerReady` as startup chrome (`"Starting up…"`) but does not block Poll or Load/Save network calls.
- [ ] `tests/Shared.Tests/VmTestHelpers.fs` `emptyModel` / `emptyModelAt` build a client `VM` with `eventId = EventId.zero` for pure `Update.update` and command tests (no browser).
- [ ] `tests/Server.Tests/LoadSaveCommandClientTests.fs` `LoadSaveCommandClient.runWith` plus injected `Dependencies.post` records HTTP and decoded `LoadSaveCommandRequest` bodies without a browser.
- [ ] `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Gambol.Client.Update.update` directly as the client unit-test seam for sync messages and effects.
- [ ] `tests/Shared.Tests/EventIdFixtures.fs` `storedId count` builds a non-zero stored `EventId` for test snapshots.
- [ ] `tests/Shared.Tests/BootCacheTests.fs` `recordFor` builds boot-cache records from a `StateResponse` that can carry a non-zero `eventId`.

### write-ticket
- [ ] `src/Shared/ViewModelSync.fs` — add `hasGraphAtEvent: bool` to `SyncInfo`, false in `SyncInfo.initial`, and `withGraphAtEvent`.
- [ ] `src/Client/Update.fs` — `StateLoaded` sets `hasGraphAtEvent` true. `PollTick` returns the same model and an empty effect list while the flag is false.
- [ ] `src/Client/UpdateHelpers.fs` — add `graphAtEventLoaded` reading that flag.
- [ ] `src/Client/UpdateSave.fs` — `saveOpFor` returns the same model and an empty effect list while `graphAtEventLoaded` is false. Plain Save, git Save, and desk Save share that function.
- [ ] `src/Client/UpdateWorkspaceLoad.fs` — `loadOpFor` returns the same model and an empty effect list while `graphAtEventLoaded` is false. Plain Load, git Load, and desk Load share that function.
- [ ] `tests/Shared.Tests/VmTestHelpers.fs` — `emptyModel` and `emptyModelAt` set `hasGraphAtEvent` true. Add `beforeFirstState` with `SyncInfo.initial` so the new tests start from the boot model.
- [ ] `tests/Server.Tests/BrowserResidencyClientTests.fs` — add ``visibility resume before StateLoaded emits no PollServer``. The seam is `Update.update` on `SysMsg PollTick`, the message `pollForRemoteChanges` dispatches. Before `StateLoaded`, effects are empty. After `StateLoaded`, `PollServer` carries that GraphAtEvent's event id, including `EventId.zero`.
- [ ] `tests/Server.Tests/LoadSaveCommandClientTests.fs` — add ``Save and Load before StateLoaded emit no load-save command``. Before `StateLoaded`, `saveOpFor` and `loadOpFor` emit no `SubmitLoadSaveCommand`. After `StateLoaded`, the command's `start.eventId` is that GraphAtEvent's event id.
- [ ] Distinct source file count: 5 (`ViewModelSync.fs`, `Update.fs`, `UpdateHelpers.fs`, `UpdateSave.fs`, `UpdateWorkspaceLoad.fs`).
- [ ] Test count added: 2. `VmTestHelpers.fs` is a fixture change so existing Load and Save tests stay on a loaded model.
- [ ] Size limit: 8 source files and 4 tests — inside the limit. Hard cap 10 source files — inside the cap.

### Notes
- [ ] Today's Poll at event id 0: `initialModel` sets `eventId = EventId.zero` and `syncInfo = SyncInfo.initial`. `pollForRemoteChanges` dispatches `PollTick`. `Update.update` calls `SyncPlanner.tryStartPoll model.eventId`. That passes `EventId.zero` to `PollServer` before any `StateLoaded`.
- [ ] Today's Load and Save `ActorStart` at event id 0: `loadSaveCommandRequest` and `loadRequestFor` pass `model.eventId` into `CommandRequest.actorStart`. The command dock renders on `dispatch` before `StateLoaded`.
- [ ] Failed GET `/state`: `loadFromState` calls `showBootError` and does not dispatch `StateLoaded`. `createRuntime` has already registered the `visibilitychange` listener, so a later visible tab still runs `pollForRemoteChanges`.
- [ ] `EventId.zero` is a legal event id after `StateLoaded`. An empty database graph is `(Graph.create (), EventId.zero)` in `src/Server/Database.fs`. A hold on `EventId.zero` would refuse that loaded cursor. `isServerReady` is `StateResponse.isReady`, not "StateLoaded has run".
- [ ] The visibility listener in `App.createRuntime` stays. It still dispatches `PollTick`. The hold is in `Update.update` on that message, so the interval and the focus listener share it. `startPolling` runs from `finishPaint` after `StateLoaded`. `runBootPoll` posts after that same `StateLoaded` and stays.
- [ ] `SyncPlanner.tryStartPoll` stays. The hold returns before that call.
- [ ] Closed for this slice: Run and Exec in `Commands.fs`, Cancel in `UpdateActorLive.fs`, `applyAndPost`, `deskLoadOp`, `stackLoad`, and `tryStartLoadFetch`.
- [ ] User story 3 (**Old client catches up**) in `plan/fix-children-wipe/spec.md` is Poll from N. The boot hold is Decision 14 in `plan/fix-children-wipe/project.md`.