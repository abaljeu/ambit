Check: pass

# 15 — Hold polling until the first state loads

Ticket: [[15-hold-polling-until-the-first-state-loads-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [15: Hold polling until the first state loads](https://github.com/abaljeu/ambit/pull/701). This review scores the dispatch refactor. The dispatch commit is [15: Flatten update into one call per message](https://github.com/abaljeu/ambit/commit/9deda4a01ca6baf410a90d3795f74b092c2b2f05). The record commit is [15: Record the update dispatch refactor](https://github.com/abaljeu/ambit/commit/157a8db19a884d2050952468f51b53af108702b7). [15: Document the hold until the first GraphAtEvent](https://github.com/abaljeu/ambit/commit/2d4527b9d8f6d60ea748ff45739a91d47dd3c6ce) documents that hold in `doc/current/browser.md`. The merge base with `origin/staging` is `324e02a0`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. Every measured binding is 40 lines or under.
- **update.** `update` in `src/Client/Update.fs` is lines 684-718, 35 lines. The earlier review measured that function at 348 lines. [F# source](../../../../../.agents/rules/fsharp-source.md) limits a function to 40 lines. This head meets that limit.
- **stateLoaded.** `stateLoaded` is lines 273-302, 30 lines.
- **pollWhileUploading.** `pollWhileUploading` is lines 434-463, 30 lines.
- **submitNetworkError.** `submitNetworkError` is lines 318-346, 29 lines.
- **applyLoadPayload.** `applyLoadPayload` is lines 624-651, 28 lines.
- **loadDone.** `loadDone` is lines 652-678, 27 lines.
- **pollTick.** `pollTick` is lines 404-413, 10 lines.
- **saveOpFor.** `saveOpFor` in `src/Client/UpdateSave.fs` is lines 74-90, 17 lines. The first check is `graphAtEventLoaded`.
- **loadOpFor.** `loadOpFor` in `src/Client/UpdateWorkspaceLoad.fs` is lines 176-206, 31 lines. The first check is `graphAtEventLoaded`.
- **File.** `src/Client/Update.fs` is 718 lines.
- **File.** `src/Client/UpdateHelpers.fs` is 508 lines.
- **File.** `src/Client/UpdateSave.fs` is 92 lines.
- **File.** `src/Client/UpdateWorkspaceLoad.fs` is 214 lines.
- **File.** `src/Shared/ViewModelSync.fs` is 133 lines.
- **Names.** Each new function in `src/Client/Update.fs` is `private`. `SettledPoll` is `type private`. `graphAtEventLoaded` and `withGraphAtEvent` are more than one word. `withGraphAtEvent` sits in `SyncInfo`, and that module has `[<RequireQualifiedAccess>]`.
- **Dispatch.** `update` matches each `Msg` to one call. Each `SystemMsg` arm is one call. The arm body is a private function in that same file.
- **Judgement.** No findings.

## 2. Spec

- **Hold until the first GraphAtEvent.** `pollTick` returns the same model and an empty effect list while `graphAtEventLoaded` is false. `syncState` stays `Idle` on that boot model. `saveOpFor` and `loadOpFor` use that same return as their first check. `SyncInfo.initial` sets `hasGraphAtEvent` false. `initialModel` in `src/Client/Program.fs` uses `SyncInfo.initial`.
- **Plain Save.** Plain Save shares `saveOpFor`.
- **Git Save.** Git Save shares `saveOpFor`.
- **Desk Save.** Desk Save shares `saveOpFor`.
- **Plain Load.** Plain Load shares `loadOpFor`.
- **Git Load.** Git Load shares `loadOpFor`.
- **Desk Load.** Desk Load shares `loadOpFor`.
- **Event id after that GraphAtEvent.** `stateLoaded` sets `eventId` from `response.eventId` and sets `hasGraphAtEvent` true through `SyncInfo.initial |> SyncInfo.withServerReady response.isReady |> SyncInfo.withGraphAtEvent true`. The flag is true when that event id is `EventId.zero`. The flag is true when `isReady` is false. `pollTick` then calls `SyncPlanner.tryStartPoll` with `model.eventId`. `loadSaveCommandRequest` and `loadRequestFor` store `model.eventId` on the command.
- **Boot Poll.** `finishPaint` in `src/Client/Program.fs` dispatches `StateLoaded`, then calls `runBootPoll`. `runBootPoll` reads `getModel().eventId` after that dispatch and posts that event id. `ensurePolling` starts on that same path, after `StateLoaded`.
- **Decision 14 — Hold Poll and Save and Load until the first GraphAtEvent.** After `StateLoaded`, the hold is off. Save then follows the existing checks. A desk Save after-step and a desk Load after-step run from the load-save command that already passed `saveOpFor` or `loadOpFor`.
- **Same arms.** Lines 1-247 of `src/Client/Update.fs` match [15: Hold Poll, Save, and Load until the first GraphAtEvent](https://github.com/abaljeu/ambit/commit/d3a8096151d545f0b442513412f8de3f5dea0c9e). Each later arm is that commit's match body in a private function.
- **withReceivedReady.** `withReceivedReady` is the `readyOpt` copy from `PollDone` and from `LoadDone`.
- **attachPersistFailure.** `attachPersistFailure` is the `finishPoll` copy from `PollDone`.
- **keepDataOutdated.** `keepDataOutdated` is the `DataOutdated` record copy.
- **SettledPoll response.** `SettledPoll.syncResponse` is the poll response from the settled `PollDone` arm.
- **SettledPoll event id.** `SettledPoll.responseEventId` is the response event id from that arm.
- **SettledPoll model.** `SettledPoll.readyModel` is the ready model from that arm.
- **SettledPoll sync.** `SettledPoll.idleSync` is `SyncInfo.withSyncState Idle readyModel.syncInfo` from that arm.
- **loadHasPendingLocal.** `loadHasPendingLocal` reads the same `readyModel` the old `hasPendingLocal` binding read.
- **RetrySubmit.** `RetrySubmit` returns `UpdateOps.retryPendingOp false model`.
- **All history kept.** This diff leaves the recover path that calls `Database.clearEvents` in place.
- **No history at startup.** This diff leaves the startup suffix load in place.
- **Old client catches up.** A Poll from event id N reads the hot window or the database. Before the first GraphAtEvent, `pollTick` returns an empty effect list. After that GraphAtEvent, Poll uses its event id, including `EventId.zero`.
- **Read on demand.** This diff leaves the database read for a cursor outside the hot window in place.

## 3. Arch

- No findings. Section 4 — Flow paths keeps Poll and Load on `Api.postPoll`, `Api.postLoad`, `Api.eventsThroughSnapshot`, and `CoreDoor.getEventsSince`. This diff leaves those paths in place. The dispatch stays in `update`.

## 4. Tests

- **Run.** `scripts/agent-test.sh --full` started pid 2970. `scripts/check-test.sh 2970` printed `DONE` and `/tmp/ambit-full-suite-20261208-225347.log`. The log ends `full suite finished`.
- **Server.** Passed 827, failed 0, skipped 1, total 828. Duration 3 m 31 s.
- **Shared.** Passed 1953, failed 0, skipped 4, total 1957. Duration 31 s.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared skip.** ``listForPush without git still returns walk``
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Visibility.** ``visibility resume before StateLoaded emits no PollServer`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Update.update` with `SysMsg PollTick` on `beforeFirstState`. Effects are empty, the model is the same model, and `syncState` is `Idle`. After `StateLoaded` at `EventIdFixtures.storedId 7` with `isReady` false, and after `StateLoaded` at `EventId.zero` with `isReady` false, the effect is one `PollServer` at that event id. Those calls run `pollTick` and `stateLoaded`.
- **Save and Load.** ``Save and Load before StateLoaded emit no load-save command`` in `tests/Server.Tests/LoadSaveCommandClientTests.fs` calls `saveOpFor` for Plain, Git, and Desk, and `loadOpFor` for Plain, Git, and Desk, on `beforeFirstState`. Each result is the same model and an empty effect list. After `StateLoaded` at `storedId 7` with `isReady` false, `saveOp` and `loadOp` each emit `SubmitLoadSaveCommand` whose `start.eventId` is `storedId 7`.
- **Command surface.** ``Command surface keeps Load and Save pre-picks`` runs on `emptyModel` and expects `SubmitLoadSaveCommand`. `emptyModel` and `emptyModelAt` set `hasGraphAtEvent` true.
- **tryStartPoll.** ``tryStartPoll emits PollServer when idle with empty queue`` calls `tryStartPoll` on `SyncInfo.initial`. The hold sits in `pollTick`.
- **StateLoaded in dotnet.** `stateLoaded` calls `ViewModel.firstGraphChild`. The `Update` binding `firstGraphChild` is removed, so a dotnet test applies `StateLoaded` without reading `currentFile`.
- **Helper.** `beforeFirstState` and `emptyModel` live in `tests/Shared.Tests/VmTestHelpers.fs`.
- **Helper.** `EventIdFixtures.storedId` lives in `tests/Shared.Tests/EventIdFixtures.fs`.
- **Helper.** `Graph.create` lives in `src/Shared/GraphOps.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

The pull request body has no Found elsewhere list.

- No findings.
