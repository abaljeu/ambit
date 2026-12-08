# 15 — Hold polling until the first state loads

**Status**: cancelled
2026-12-08 — Alan: obsolete; struck from the index.

One job: The Browser sends Poll, Save, and Load only after the first GraphAtEvent is loaded, and then at that GraphAtEvent's event id or a later event id. A Boot Poll or a Boot Save or Load otherwise asks the Server for every stored event. Decision 14 in [Fix children wipe](../../project.md) is the reason.

Type: bug-fixing

Blockers: none

## Inputs

### Working

[x] `createRuntime` in `src/Client/App.fs` registers `document.addEventListener("visibilitychange", ...)`, then returns.
[x] That listener calls `pollForRemoteChanges` when the document becomes visible.
[x] `pollForRemoteChanges` in `src/Client/App.fs` dispatches `SysMsg PollTick`.
[x] `startPolling` in `src/Client/App.fs` registers the interval and the focus listener. `Program.ensurePolling` calls it from `finishPaint` after `StateLoaded`.
[x] `initialModel` in `src/Client/Program.fs` sets `eventId = EventId.zero` and `syncInfo = SyncInfo.initial`.
[x] `loadFromState` in `src/Client/Program.fs` calls `showBootError` on HTTP failure, decode failure, and network failure. Those paths leave the model on `initialModel`.
[x] `finishPaint` in `src/Client/Program.fs` dispatches `SysMsg (StateLoaded response)`, then calls `ensurePolling ()`, then `runBootPoll ()`.
[x] `runBootPoll` in `src/Client/Program.fs` posts `currentPollRequest model.eventId model` after that `StateLoaded`.
[x] `update` in `src/Client/Update.fs` on `SysMsg (StateLoaded response)` builds a new `VM` with `eventId = response.eventId` and `syncInfo = SyncInfo.initial |> SyncInfo.withServerReady response.isReady`.
[x] `update` in `src/Client/Update.fs` on `SysMsg PollTick` calls `SyncPlanner.tryStartPoll model.eventId model.syncInfo`.
[x] `tryStartPoll` in `src/Shared/SyncPlanner.fs` has type `EventId -> SyncInfo -> SyncInfo * Effect list`. On `Idle` with an empty pending list it returns `PollServer` for `eventId`, or for `catchUp` baseline event id when that baseline is present.
[x] `SyncInfo` in `src/Shared/ViewModelSync.fs` has `isServerReady: bool`. `SyncInfo.initial` sets `isServerReady = false`. `withServerReady` copies the record and sets that field.
[x] `StateResponse` in `src/Shared/ApiResponses.fs` is `{ graph: Graph; eventId: EventId; isReady: bool; seedLiveFocusIds: Set<NodeId> }`.
[x] `currentPollRequest` in `src/Client/UpdateHelpers.fs` has type `EventId -> VM -> PollRequest` and stores that event id on the request.
[x] `loadSaveCommandRequest` in `src/Client/UpdateHelpers.fs` passes `model.eventId` to `CommandRequest.actorStart`.
[x] `saveOpFor` in `src/Client/UpdateSave.fs` has type `LoadSavePrePick -> VM -> VM * Effect list`. Plain Save, git Save, and desk Save call it. It emits `SubmitLoadSaveCommand`.
[x] `loadOpFor` in `src/Client/UpdateWorkspaceLoad.fs` has type `LoadSavePrePick -> VM -> VM * Effect list`. Plain Load, git Load, and desk Load call it. It emits `SubmitLoadSaveCommand` through `loadSaveCommandRequest` or `loadRequestFor`. `loadRequestFor` sets `eventId = model.eventId`.
[x] `dispatch` in `src/Client/App.fs` calls `renderCommandButtons` on each message, including messages before `StateLoaded`.
[x] `eventsThroughSnapshot` in `src/Server/Api.fs` calls `CoreDoor.getEventsSince` when the snapshot event id is after the client event id.
[x] `EventLog.since` in `src/Shared/EventLog.fs` keeps events whose event id is greater than `after`. `EventLog.all` is `since EventId.zero`.
[x] An empty database graph is `Graph.create (), EventId.zero` in `src/Server/Database.fs`.
[x] `emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` set `eventId = EventId.zero` and `syncInfo = SyncInfo.initial`.
[x] ``Command surface keeps Load and Save pre-picks`` in `tests/Server.Tests/LoadSaveCommandClientTests.fs` runs Load and Save on `emptyModel` and expects `SubmitLoadSaveCommand`.
[x] ``tryStartPoll emits PollServer when idle with empty queue`` in `tests/Shared.Tests/SyncPlannerTests.fs` calls `tryStartPoll` on `SyncInfo.initial` with `EventIdFixtures.storedId 5`.
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Gambol.Client.Update.update` on a hand-built `VM`.
[x] `tests/Server.Tests/DeskLoadParseStackTests.fs` calls `loadOp` and `loadOpFor` on `emptyModelAt`.

### Reference

[x] [15 — Hold polling until the first state loads, write-ticket scope](../../reports/15-hold-polling-until-the-first-state-loads-scope.md).
[x] [Size limit](../../../../context/size-limit.md) allows 8 source files and 4 tests. This ticket changes 5 source files and adds 2 tests.
[x] `GLOSSARY.md` names the event position **event id**. It names the `/state` payload **GraphAtEvent**. Poll, Load, and Save are the command names.

## Do not load

[x] Closed: `src/Client/App.fs`. The visibility listener stays and still dispatches `PollTick`.
[x] Closed: `src/Client/Program.fs`. `finishPaint`, `ensurePolling`, and `runBootPoll` stay.
[x] Closed: `src/Shared/SyncPlanner.fs`. `tryStartPoll` stays. The hold returns before that call.
[x] Closed: `src/Client/CommandDock.fs`. The updater hold covers the dock click.
[x] Closed: `deskLoadOp`, `stackLoad`, and `tryStartLoadFetch`. They run after a Load or a workspace push that already passed the hold.
[x] Closed: Run and Exec in `src/Client/Commands.fs`, Cancel in `src/Client/UpdateActorLive.fs`, and `applyAndPost` in `src/Client/UpdateHelpers.fs`.
[x] Closed: `src/Server/Api.fs`, `src/Shared/EventLog.fs`, and `src/Server/Database.fs`. The Server answer for event id 0 stays.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. When a scope report for the ticket already exists, apply this step only to the lines that Existing scope report in Cursor scope names.
2. [x] Expand `SyncInfo` in `src/Shared/ViewModelSync.fs` with `hasGraphAtEvent: bool`. `SyncInfo.initial` sets it false. Add `withGraphAtEvent : bool -> SyncInfo -> SyncInfo`.
3. [x] Expand `src/Client/UpdateHelpers.fs` with `graphAtEventLoaded : VM -> bool`. It reads `model.syncInfo.hasGraphAtEvent`.
4. [x] Change `StateLoaded` in `src/Client/Update.fs` so the installed `syncInfo` is `SyncInfo.initial |> SyncInfo.withServerReady response.isReady |> SyncInfo.withGraphAtEvent true`. The flag is true when `response.eventId` is `EventId.zero` and when `response.isReady` is false.
5. [x] Change `PollTick` in `src/Client/Update.fs` so a false `graphAtEventLoaded` returns the same model and an empty effect list. `syncState` stays `Idle`. A true flag keeps the `tryStartPoll` call.
6. [x] Change `saveOpFor` in `src/Client/UpdateSave.fs` so a false `graphAtEventLoaded` returns the same model and an empty effect list. That check is the first check in the function.
7. [x] Change `loadOpFor` in `src/Client/UpdateWorkspaceLoad.fs` so a false `graphAtEventLoaded` returns the same model and an empty effect list. That check is the first check in the function.
8. [x] Change `emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` so `syncInfo` is `{ SyncInfo.initial with hasGraphAtEvent = true }`. Add `beforeFirstState : Graph -> VM` equal to `emptyModel` with `syncInfo = SyncInfo.initial` and `eventId = EventId.zero`.
9. [x] Add the two tests named in Outputs.

## Outputs

[x] `src/Shared/ViewModelSync.fs`
[x] `src/Client/Update.fs`
[x] `src/Client/UpdateHelpers.fs`
[x] `src/Client/UpdateSave.fs`
[x] `src/Client/UpdateWorkspaceLoad.fs`
[x] `tests/Shared.Tests/VmTestHelpers.fs`
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` — add ``visibility resume before StateLoaded emits no PollServer``
[x] The visibility test calls `Update.update` with `SysMsg PollTick` on `beforeFirstState`. Effects are empty and the model is unchanged.
[x] The visibility test then applies `StateLoaded` with `graph = Graph.create ()`, `seedLiveFocusIds = Set.empty`, `eventId = EventIdFixtures.storedId 7`, and `isReady = false`, then `PollTick`. The effect is one `PollServer` whose event id is `storedId 7`.
[x] The visibility test applies `StateLoaded` with `graph = Graph.create ()`, `seedLiveFocusIds = Set.empty`, `eventId = EventId.zero`, and `isReady = false`, then `PollTick`. The effect is one `PollServer` whose event id is `EventId.zero`.
[x] `tests/Server.Tests/LoadSaveCommandClientTests.fs` — add ``Save and Load before StateLoaded emit no load-save command``
[x] The Save and Load test calls `saveOpFor` for Plain, Git, and Desk, and `loadOpFor` for Plain, Git, and Desk, on `beforeFirstState`. Each result is the same model and an empty effect list.
[x] The Save and Load test applies `StateLoaded` with `graph = Graph.create ()`, `seedLiveFocusIds = Set.empty`, `eventId = EventIdFixtures.storedId 7`, and `isReady = false`, then calls `saveOp` and `loadOp`. Each `SubmitLoadSaveCommand` has `start.eventId` equal to `storedId 7`.
[x] ``Command surface keeps Load and Save pre-picks`` and the Desk Load tests stay on `emptyModel` / `emptyModelAt` and still expect `SubmitLoadSaveCommand`.
[x] ``tryStartPoll emits PollServer when idle with empty queue`` stays. The hold sits in `PollTick`.

## Stop when

[x] Rewrite `15-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs and Outputs.
[ ] Stop when the hold treats `EventId.zero` as the sign that the first GraphAtEvent is absent.
[ ] Stop when the hold covers Run, Cancel, `deskLoadOp`, or `tryStartPoll`.
[ ] Stop when the edit contradicts Decision 14 in the project file.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``visibility resume before StateLoaded emits no PollServer``
  - `tests/Server.Tests`: ``Save and Load before StateLoaded emit no load-save command``
[x] All executed tests pass.
[x] Rewrite `15-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
