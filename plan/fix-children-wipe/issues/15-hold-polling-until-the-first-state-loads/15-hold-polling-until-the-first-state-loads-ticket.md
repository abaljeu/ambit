# 15 — Hold polling until the first state loads

**Status**: build

One job: The Browser sends Poll, Save, and Load only after the first GraphAtEvent is loaded, and then at that GraphAtEvent's event id or a later event id. A Boot Poll or a Boot Save or Load otherwise asks the Server for every stored event. Decision 14 in [Fix children wipe](../../project.md) is the reason.

Type: bug-fixing

Blockers: none

## Inputs

### Working

[ ] `createRuntime` in `src/Client/App.fs` registers `document.addEventListener("visibilitychange", ...)`, then returns.
[ ] That listener calls `pollForRemoteChanges` when the document becomes visible.
[ ] `pollForRemoteChanges` in `src/Client/App.fs` dispatches `SysMsg PollTick`.
[ ] `startPolling` in `src/Client/App.fs` registers the interval and the focus listener. `Program.ensurePolling` calls it from `finishPaint` after `StateLoaded`.
[ ] `initialModel` in `src/Client/Program.fs` sets `eventId = EventId.zero` and `syncInfo = SyncInfo.initial`.
[ ] `loadFromState` in `src/Client/Program.fs` calls `showBootError` on HTTP failure, decode failure, and network failure. Those paths leave the model on `initialModel`.
[ ] `finishPaint` in `src/Client/Program.fs` dispatches `SysMsg (StateLoaded response)`, then calls `ensurePolling ()`, then `runBootPoll ()`.
[ ] `runBootPoll` in `src/Client/Program.fs` posts `currentPollRequest model.eventId model` after that `StateLoaded`.
[ ] `update` in `src/Client/Update.fs` on `SysMsg (StateLoaded response)` builds a new `VM` with `eventId = response.eventId` and `syncInfo = SyncInfo.initial |> SyncInfo.withServerReady response.isReady`.
[ ] `update` in `src/Client/Update.fs` on `SysMsg PollTick` calls `SyncPlanner.tryStartPoll model.eventId model.syncInfo`.
[ ] `tryStartPoll` in `src/Shared/SyncPlanner.fs` has type `EventId -> SyncInfo -> SyncInfo * Effect list`. On `Idle` with an empty pending list it returns `PollServer` for `eventId`, or for `catchUp` baseline event id when that baseline is present.
[ ] `SyncInfo` in `src/Shared/ViewModelSync.fs` has `isServerReady: bool`. `SyncInfo.initial` sets `isServerReady = false`. `withServerReady` copies the record and sets that field.
[ ] `StateResponse` in `src/Shared/ApiResponses.fs` is `{ graph: Graph; eventId: EventId; isReady: bool; seedLiveFocusIds: Set<NodeId> }`.
[ ] `currentPollRequest` in `src/Client/UpdateHelpers.fs` has type `EventId -> VM -> PollRequest` and stores that event id on the request.
[ ] `loadSaveCommandRequest` in `src/Client/UpdateHelpers.fs` passes `model.eventId` to `CommandRequest.actorStart`.
[ ] `saveOpFor` in `src/Client/UpdateSave.fs` has type `LoadSavePrePick -> VM -> VM * Effect list`. Plain Save, git Save, and desk Save call it. It emits `SubmitLoadSaveCommand`.
[ ] `loadOpFor` in `src/Client/UpdateWorkspaceLoad.fs` has type `LoadSavePrePick -> VM -> VM * Effect list`. Plain Load, git Load, and desk Load call it. It emits `SubmitLoadSaveCommand` through `loadSaveCommandRequest` or `loadRequestFor`. `loadRequestFor` sets `eventId = model.eventId`.
[ ] `dispatch` in `src/Client/App.fs` calls `renderCommandButtons` on each message, including messages before `StateLoaded`.
[ ] `eventsThroughSnapshot` in `src/Server/Api.fs` calls `CoreDoor.getEventsSince` when the snapshot event id is after the client event id.
[ ] `EventLog.since` in `src/Shared/EventLog.fs` keeps events whose event id is greater than `after`. `EventLog.all` is `since EventId.zero`.
[ ] An empty database graph is `Graph.create (), EventId.zero` in `src/Server/Database.fs`.
[ ] `emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` set `eventId = EventId.zero` and `syncInfo = SyncInfo.initial`.
[ ] ``Command surface keeps Load and Save pre-picks`` in `tests/Server.Tests/LoadSaveCommandClientTests.fs` runs Load and Save on `emptyModel` and expects `SubmitLoadSaveCommand`.
[ ] ``tryStartPoll emits PollServer when idle with empty queue`` in `tests/Shared.Tests/SyncPlannerTests.fs` calls `tryStartPoll` on `SyncInfo.initial` with `EventIdFixtures.storedId 5`.
[ ] `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Gambol.Client.Update.update` on a hand-built `VM`.
[ ] `tests/Server.Tests/DeskLoadParseStackTests.fs` calls `loadOp` and `loadOpFor` on `emptyModelAt`.

### Reference

[ ] [15 — Hold polling until the first state loads, write-ticket scope](../../reports/15-hold-polling-until-the-first-state-loads-scope.md).
[ ] [Size limit](../../../context/size-limit.md) allows 8 source files and 4 tests. This ticket changes 5 source files and adds 2 tests.
[ ] `GLOSSARY.md` names the event position **event id**. It names the `/state` payload **GraphAtEvent**. Poll, Load, and Save are the command names.

## Do not load

[ ] Closed: `src/Client/App.fs`. The visibility listener stays and still dispatches `PollTick`.
[ ] Closed: `src/Client/Program.fs`. `finishPaint`, `ensurePolling`, and `runBootPoll` stay.
[ ] Closed: `src/Shared/SyncPlanner.fs`. `tryStartPoll` stays. The hold returns before that call.
[ ] Closed: `src/Client/CommandDock.fs`. The updater hold covers the dock click.
[ ] Closed: `deskLoadOp`, `stackLoad`, and `tryStartLoadFetch`. They run after a Load or a workspace push that already passed the hold.
[ ] Closed: Run and Exec in `src/Client/Commands.fs`, Cancel in `src/Client/UpdateActorLive.fs`, and `applyAndPost` in `src/Client/UpdateHelpers.fs`.
[ ] Closed: `src/Server/Api.fs`, `src/Shared/EventLog.fs`, and `src/Server/Database.fs`. The Server answer for event id 0 stays.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. When a scope report for the ticket already exists, apply this step only to the lines that Existing scope report in Cursor scope names.
2. [ ] Expand `SyncInfo` in `src/Shared/ViewModelSync.fs` with `hasGraphAtEvent: bool`. `SyncInfo.initial` sets it false. Add `withGraphAtEvent : bool -> SyncInfo -> SyncInfo`.
3. [ ] Expand `src/Client/UpdateHelpers.fs` with `graphAtEventLoaded : VM -> bool`. It reads `model.syncInfo.hasGraphAtEvent`.
4. [ ] Change `StateLoaded` in `src/Client/Update.fs` so the installed `syncInfo` is `SyncInfo.initial |> SyncInfo.withServerReady response.isReady |> SyncInfo.withGraphAtEvent true`. The flag is true when `response.eventId` is `EventId.zero` and when `response.isReady` is false.
5. [ ] Change `PollTick` in `src/Client/Update.fs` so a false `graphAtEventLoaded` returns the same model and an empty effect list. `syncState` stays `Idle`. A true flag keeps the `tryStartPoll` call.
6. [ ] Change `saveOpFor` in `src/Client/UpdateSave.fs` so a false `graphAtEventLoaded` returns the same model and an empty effect list. That check is the first check in the function.
7. [ ] Change `loadOpFor` in `src/Client/UpdateWorkspaceLoad.fs` so a false `graphAtEventLoaded` returns the same model and an empty effect list. That check is the first check in the function.
8. [ ] Change `emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` so `syncInfo` is `{ SyncInfo.initial with hasGraphAtEvent = true }`. Add `beforeFirstState : Graph -> VM` equal to `emptyModel` with `syncInfo = SyncInfo.initial` and `eventId = EventId.zero`.
9. [ ] Add the two tests named in Outputs.

## Outputs

[ ] `src/Shared/ViewModelSync.fs`
[ ] `src/Client/Update.fs`
[ ] `src/Client/UpdateHelpers.fs`
[ ] `src/Client/UpdateSave.fs`
[ ] `src/Client/UpdateWorkspaceLoad.fs`
[ ] `tests/Shared.Tests/VmTestHelpers.fs`
[ ] `tests/Server.Tests/BrowserResidencyClientTests.fs` — add ``visibility resume before StateLoaded emits no PollServer``
[ ] The visibility test calls `Update.update` with `SysMsg PollTick` on `beforeFirstState`. Effects are empty and the model is unchanged.
[ ] The visibility test then applies `StateLoaded` with `graph = Graph.create ()`, `seedLiveFocusIds = Set.empty`, `eventId = EventIdFixtures.storedId 7`, and `isReady = false`, then `PollTick`. The effect is one `PollServer` whose event id is `storedId 7`.
[ ] The visibility test applies `StateLoaded` with `graph = Graph.create ()`, `seedLiveFocusIds = Set.empty`, `eventId = EventId.zero`, and `isReady = false`, then `PollTick`. The effect is one `PollServer` whose event id is `EventId.zero`.
[ ] `tests/Server.Tests/LoadSaveCommandClientTests.fs` — add ``Save and Load before StateLoaded emit no load-save command``
[ ] The Save and Load test calls `saveOpFor` for Plain, Git, and Desk, and `loadOpFor` for Plain, Git, and Desk, on `beforeFirstState`. Each result is the same model and an empty effect list.
[ ] The Save and Load test applies `StateLoaded` with `graph = Graph.create ()`, `seedLiveFocusIds = Set.empty`, `eventId = EventIdFixtures.storedId 7`, and `isReady = false`, then calls `saveOp` and `loadOp`. Each `SubmitLoadSaveCommand` has `start.eventId` equal to `storedId 7`.
[ ] ``Command surface keeps Load and Save pre-picks`` and the Desk Load tests stay on `emptyModel` / `emptyModelAt` and still expect `SubmitLoadSaveCommand`.
[ ] ``tryStartPoll emits PollServer when idle with empty queue`` stays. The hold sits in `PollTick`.

## Stop when

[ ] Rewrite `15-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs and Outputs.
[ ] Stop when the hold treats `EventId.zero` as the sign that the first GraphAtEvent is absent.
[ ] Stop when the hold covers Run, Cancel, `deskLoadOp`, or `tryStartPoll`.
[ ] Stop when the edit contradicts Decision 14 in the project file.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``visibility resume before StateLoaded emits no PollServer``
  - `tests/Server.Tests`: ``Save and Load before StateLoaded emit no load-save command``
[ ] All executed tests pass.
[ ] Rewrite `15-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
