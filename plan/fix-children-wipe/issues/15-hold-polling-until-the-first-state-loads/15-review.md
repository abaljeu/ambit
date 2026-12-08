Check: pass

# 15 — Hold polling until the first state loads

Ticket: [[15-hold-polling-until-the-first-state-loads-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [15: Hold polling until the first state loads](https://github.com/abaljeu/ambit/pull/701). The head is [15: Hold Poll, Save, and Load until the first GraphAtEvent](https://github.com/abaljeu/ambit/commit/d3a8096151d545f0b442513412f8de3f5dea0c9e). The merge base with `origin/staging` is `324e02a0`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The printed measure lines are `graphAtEventLoaded` at 3 lines and `withGraphAtEvent` at 3 lines.
- **Hard.** [F# source](../../../../.agents/rules/fsharp-source.md) limits a function to 40 lines. `update` in `src/Client/Update.fs` is lines 248-595, 348 lines. This diff adds the `PollTick` hold and the `StateLoaded` flag inside that function. The refactor round shortens `update` and keeps that hold and that flag.
- **Lengths.** `saveOpFor` in `src/Client/UpdateSave.fs` is 18 lines. `loadOpFor` in `src/Client/UpdateWorkspaceLoad.fs` is 32 lines. `src/Client/Update.fs` is 595 lines. `src/Client/UpdateHelpers.fs` is 508 lines. `src/Client/UpdateSave.fs` is 92 lines. `src/Client/UpdateWorkspaceLoad.fs` is 214 lines. `src/Shared/ViewModelSync.fs` is 133 lines.
- **Names.** `graphAtEventLoaded` and `withGraphAtEvent` are more than one word. `withGraphAtEvent` sits in `SyncInfo`, and that module has `[<RequireQualifiedAccess>]`.
- **Judgement.** No findings.

## 2. Spec

- **Hold until the first GraphAtEvent.** `PollTick` in `update` returns the same model and an empty effect list while `graphAtEventLoaded` is false. `syncState` stays `Idle` on that boot model. `saveOpFor` and `loadOpFor` use that same return as their first check. Plain Save, git Save, and desk Save share `saveOpFor`. Plain Load, git Load, and desk Load share `loadOpFor`. `SyncInfo.initial` sets `hasGraphAtEvent` false. `initialModel` in `src/Client/Program.fs` uses `SyncInfo.initial`.
- **Event id after that GraphAtEvent.** `StateLoaded` sets `eventId` from `response.eventId` and sets `hasGraphAtEvent` true through `SyncInfo.withGraphAtEvent true`. The flag is true when that event id is `EventId.zero`. The flag is true when `isReady` is false. `PollTick` then calls `SyncPlanner.tryStartPoll` with `model.eventId`. `loadSaveCommandRequest` and `loadRequestFor` store `model.eventId` on the command.
- **Boot Poll.** `finishPaint` in `src/Client/Program.fs` dispatches `StateLoaded`, then calls `runBootPoll`. `runBootPoll` reads `getModel().eventId` after that dispatch and posts that event id. `startPolling` starts in `ensurePolling` on that same path, after `StateLoaded`.
- **Decision 14 — Hold Poll and Save and Load until the first GraphAtEvent.** After `StateLoaded`, the hold is off. Save then follows the existing checks. A desk Save after-step and a desk Load after-step run from the load-save command that already passed `saveOpFor` or `loadOpFor`.
- **All history kept.** This diff leaves the recover path that calls `Database.clearEvents` in place.
- **No history at startup.** This diff leaves the startup suffix load in place.
- **Old client catches up.** A Poll from event id N still reads the hot window or the database. Before the first GraphAtEvent, `PollTick` returns an empty effect list. After that GraphAtEvent, Poll uses its event id, including `EventId.zero`.
- **Read on demand.** This diff leaves the database read for a cursor outside the hot window in place.

## 3. Arch

- No findings. Section 4 — Flow paths keeps Poll and Load on `Api.postPoll`, `Api.postLoad`, `Api.eventsThroughSnapshot`, and `CoreDoor.getEventsSince`. This diff leaves those paths in place.

## 4. Tests

- **Run.** `scripts/check-test.sh 2938` printed `DONE` and `/tmp/ambit-full-suite-20261208-221956.log`. The log ends `full suite finished`.
- **Server.** Passed 827, failed 0, skipped 1, total 828. Duration 3 m 55 s.
- **Shared.** Passed 1953, failed 0, skipped 4, total 1957. Duration 25 s.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared skip.** ``listForPush without git still returns walk``
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Visibility.** ``visibility resume before StateLoaded emits no PollServer`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Update.update` with `SysMsg PollTick` on `beforeFirstState`. Effects are empty, the model is the same model, and `syncState` is `Idle`. After `StateLoaded` at `EventIdFixtures.storedId 7` with `isReady` false, and after `StateLoaded` at `EventId.zero` with `isReady` false, the effect is one `PollServer` at that event id.
- **Save and Load.** ``Save and Load before StateLoaded emit no load-save command`` in `tests/Server.Tests/LoadSaveCommandClientTests.fs` calls `saveOpFor` for Plain, Git, and Desk, and `loadOpFor` for Plain, Git, and Desk, on `beforeFirstState`. Each result is the same model and an empty effect list. After `StateLoaded` at `storedId 7` with `isReady` false, `saveOp` and `loadOp` each emit `SubmitLoadSaveCommand` whose `start.eventId` is `storedId 7`.
- **Command surface.** ``Command surface keeps Load and Save pre-picks`` still runs on `emptyModel` and still expects `SubmitLoadSaveCommand`. `emptyModel` and `emptyModelAt` set `hasGraphAtEvent` true.
- **tryStartPoll.** ``tryStartPoll emits PollServer when idle with empty queue`` still calls `tryStartPoll` on `SyncInfo.initial`. The hold sits in `PollTick`.
- **StateLoaded in dotnet.** `StateLoaded` calls `ViewModel.firstGraphChild`. The `Update` binding `firstGraphChild` is removed, so a dotnet test applies `StateLoaded` without reading `currentFile`.
- **Helper.** `beforeFirstState` and `emptyModel` live in `tests/Shared.Tests/VmTestHelpers.fs`.
- **Helper.** `EventIdFixtures.storedId` lives in `tests/Shared.Tests/EventIdFixtures.fs`.
- **Helper.** `Graph.create` lives in `src/Shared/GraphOps.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

The pull request body has no Found elsewhere list.

- No findings.
