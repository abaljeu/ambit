# 15 — Hold polling until the first state loads build

Ticket: [15 — Hold polling until the first state loads](15-hold-polling-until-the-first-state-loads-ticket.md)

## Hold

`SyncInfo` in `src/Shared/ViewModelSync.fs` has `hasGraphAtEvent`. `SyncInfo.initial` sets that field false. `SyncInfo.withGraphAtEvent` copies the record and sets that field.

`graphAtEventLoaded` in `src/Client/UpdateHelpers.fs` reads `model.syncInfo.hasGraphAtEvent`.

`StateLoaded` in `src/Client/Update.fs` installs `SyncInfo.initial |> SyncInfo.withServerReady response.isReady |> SyncInfo.withGraphAtEvent true`. The flag is true when the GraphAtEvent event id is `EventId.zero`. The flag is true when `isReady` is false.

`PollTick` returns that same model and an empty effect list while `graphAtEventLoaded` is false. `syncState` stays `Idle`. A true flag calls `SyncPlanner.tryStartPoll`.

`saveOpFor` in `src/Client/UpdateSave.fs` returns that same model and an empty effect list while `graphAtEventLoaded` is false. That check is the first check. Plain Save, git Save, and desk Save share `saveOpFor`.

`loadOpFor` in `src/Client/UpdateWorkspaceLoad.fs` returns that same model and an empty effect list while `graphAtEventLoaded` is false. That check is the first check. Plain Load, git Load, and desk Load share `loadOpFor`.

`StateLoaded` calls `ViewModel.firstGraphChild`. The `Update` module binding `firstGraphChild` is removed. A read of an `Update` module value initializes `currentFile`, and `currentFile` reads the browser window. The direct call lets a dotnet test apply `StateLoaded`.

## Tests

`emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` set `hasGraphAtEvent` true. `beforeFirstState` equals `emptyModel` with `syncInfo = SyncInfo.initial` and `eventId = EventId.zero`.

``visibility resume before StateLoaded emits no PollServer`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Update.update` with `SysMsg PollTick` on `beforeFirstState`. Effects are empty and the model is the same model. After `StateLoaded` at `storedId 7`, and after `StateLoaded` at `EventId.zero`, the effect is one `PollServer` at that event id.

``Save and Load before StateLoaded emit no load-save command`` in `tests/Server.Tests/LoadSaveCommandClientTests.fs` calls `saveOpFor` for Plain, Git, and Desk, and `loadOpFor` for Plain, Git, and Desk, on `beforeFirstState`. Each result is the same model and an empty effect list. After `StateLoaded` at `storedId 7`, `saveOp` and `loadOp` each emit `SubmitLoadSaveCommand` whose `start.eventId` is `storedId 7`.

## Check

This build runs `scripts/agent-test.sh --filter` for the two tests the ticket names.

- ``visibility resume before StateLoaded emits no PollServer`` passed 1, failed 0, skipped 0.
- ``Save and Load before StateLoaded emit no load-save command`` passed 1, failed 0, skipped 0.

Check: pass
