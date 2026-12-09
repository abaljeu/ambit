Check: pass

# 15 — Hold polling until the first state loads

Ticket: [15 — Hold polling until the first state loads](15-hold-polling-until-the-first-state-loads-ticket.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [15 — Hold polling until the first state loads](15-review.md)

## 1. Dispatch

[x] `update` in `src/Client/Update.fs` matches each `Msg` to one call.
[x] Each arm body is a private function in that same file.
[x] `update` is lines 684–718, 35 lines.
[x] `src/Client/Update.fs` is 718 lines.

## 2. Hold

[x] `pollTick` returns the same model and an empty effect list while `graphAtEventLoaded` is false.
[x] `stateLoaded` installs `SyncInfo.initial |> SyncInfo.withServerReady response.isReady |> SyncInfo.withGraphAtEvent true`.
[x] The flag is true when the GraphAtEvent event id is `EventId.zero`.
[x] The flag is true when `isReady` is false.
[x] `saveOpFor` and `loadOpFor` stay the first-check hold from the build.

## 3. Lengths

[x] `stateLoaded` is 30 lines (273–302).
[x] `pollWhileUploading` is 30 lines (434–463).
[x] `submitNetworkError` is 29 lines (318–346).
[x] `applyLoadPayload` is 28 lines (624–651).
[x] `loadDone` is 27 lines (652–678).
[x] `pollTick` is 10 lines (404–413).
[x] `SettledPoll` carries the poll response, the response event id, the ready model, and the Idle `SyncInfo` that the catch-up arms share.
[x] `withReceivedReady` is the ready-flag copy shared by `pollDone` and `loadDone`.

## 4. Suite

[x] `scripts/agent-test.sh --filter` on `tests/Server.Tests` passed 29, failed 0, skipped 0. Duration 295 ms.

The filter names

- `BrowserResidencyClientTests`
- `LoadSaveCommandClientTests`
- `SearchDialogTests`

## 5. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] The measure block lists `update` at 35 lines.
[x] Each new binding in that block is 40 lines or under.
