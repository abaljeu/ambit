# 16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy
**Status**: try
One job: The Browser skips Wanted ids that a decoded Server reply left Absent so 100-id windows drain to completion without stalling (clearing that skip set on non-Notice Server Events), starts a `Poll` immediately on view and Load transitions whenever `currentWant` is non-empty, and installs fill-only Want answers even while `Loading`, `Uploading`, or `DataOutdated`. [Browser residency spec](plan/browser-residency/spec.md) Solution 3 **Auto wants**, [24 — Absent Nodes always fill](plan/client-never-fails/issues/24-absent-nodes-always-fill/24-absent-nodes-always-fill-ticket.md), and story paths 20 **Wants on Poll**, 21 **Edges in the answer**, and 27 **Growth while I work** in [Browser residency architecture](plan/browser-residency/arch.md) are the reason.

Type: coding
Blockers: [14 — Carry each Node's child list on search replies and boot cache truncation](plan/browser-residency/issues/14-carry-child-list-on-search-and-boot-cache/14-carry-child-list-on-search-and-boot-cache-ticket.md), [15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want](plan/browser-residency/issues/15-walk-zoomroot-owners-and-four-levels/15-walk-zoomroot-owners-and-four-levels-ticket.md)

## Inputs

### Working

[x] `SyncInfo` and `SyncInfo.initial` in `src/Shared/ViewModelSync.fs` (lines 28–52) hold Browser sync state; all external test and client record constructions use `{ SyncInfo.initial with ... }` or `{ model.syncInfo with ... }`.
[x] `UpdateHelpers.currentWant` in `src/Client/UpdateHelpers.fs` (lines 50–51) computes `Want.compose model.graph model.siteMap model.zoomRoot` for `currentPollRequest` and `currentChangeRequest`.
[x] `Update.continueAutoWant` (lines 45–58), `applySubmitResponse` (lines 227–258), `pollDone` (lines 626–645), `pollWhileUploading` (lines 461–491), `submitPendingAfterNotices` (lines 173–190), `applyPollDataOutdated` (lines 195–226), and `Update.update` (lines 737–772) in `src/Client/Update.fs`: `continueAutoWant` stalls if all 100 requested ids returned empty; `ApplyOp`, `BootGraphApplied`, `LoadDone`, and `CommandDone` wait up to 5,000 ms for `PollTick`; and `Loading`, `Uploading`, and empty-event `DataOutdated` drop fill-only Want answers.
[x] `SyncPlanner.tryStartPoll` in `src/Shared/SyncPlanner.fs` (lines 129–142) emits `[ PollServer pollEventId ]` when `syncState = Idle` and `pending` is empty, and `SyncAnswer.apply` in `src/Client/SyncAnswer.fs` (lines 13–17) installs fill-only `response.nodes` and `response.childMap` without altering `eventId` or `pending`.

### Reference

[x] `GLOSSARY.md` terms Browser, Server, Node, Absent, Resident, Want, Poll, Load, Event, Notice, Sync

## Do not load

[x] Changing `Effect.PollServer` or `SysMsg.PollDone` union case signatures.
[x] `App.startPolling` 5,000 ms timer interval in `src/Client/App.fs`, or auto-starting a Poll on `SysMsg (StateLoaded _)` or on failed or empty `SysMsg (PollDone _)`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Add `unansweredWantIds: Set<NodeId>` (initialized to `Set.empty`) and helpers `SyncInfo.withUnansweredWantIds` and `SyncInfo.clearUnansweredWantIds` on `SyncInfo` in `src/Shared/ViewModelSync.fs`, and update `UpdateHelpers.currentWant` in `src/Client/UpdateHelpers.fs` to call `Want.composeExcluding model.syncInfo.unansweredWantIds`.
3. [x] Add pure Want-answer and auto-want helpers in `src/Client/SyncAnswer.fs` (`hasWantPayload`, `eventsHaveNonNotice`, `reconcileUnanswered`, `continueAutoWant`, `finishWantReply`, `startAutoWantIfIdle`, `installFillOnly`, `clearUnansweredIfNonNotice`) so `src/Client/Update.fs` stays under 800 lines.
4. [x] In `src/Client/Update.fs`, on decoded `PollDone` (`responseEventId.IsSome`) and applied `SubmitResponse`, clear `unansweredWantIds` when `events` contains any non-Notice `Event`, otherwise add any id from pre-apply `currentWant` that remains Absent in the post-apply `graph` (removing any id now in `graph.nodes`), and allow `continueAutoWant` to chain the next Poll whenever either an answer was installed or newly unanswered ids advanced the window while `currentWant` remains non-empty.
5. [x] Pipe the `ApplyOp`, `SysMsg (BootGraphApplied _)`, `SysMsg (LoadDone _)`, and `SysMsg (CommandDone _)` arms of `Update.update` through `SyncAnswer.startAutoWantIfIdle` (clearing `unansweredWantIds` when `LoadDone` or `CommandDone` delivers non-Notice Events).
6. [x] Change `pollDone` (`Loading` arm), `pollWhileUploading` (non-event arm), `applyPollDataOutdated` (blocked-pending and empty-events arms), and `submitPendingAfterNotices` in `src/Client/Update.fs` so any non-empty Want answer on `syncResponse` is installed via `SyncAnswer.installFillOnly` and `withSiteMapAfterServerSync` while preserving each arm's `SyncState` (and chaining `continueAutoWant` when `applyPollDataOutdated` settles to `Idle` on empty `events`).
7. [x] Add tests in `tests/Server.Tests/BrowserResidencyClientTests.fs` covering unanswered-id paging, non-Notice Event reset, immediate `PollServer` on unfold, server Find pick, `LoadDone`, and `CommandDone`, and fill-only Want installation during `Loading`, `Uploading`, and `DataOutdated`. Write `16-build.md`.

## Outputs

[x] `src/Shared/ViewModelSync.fs` — `unansweredWantIds` field and helpers on `SyncInfo`.
[x] `src/Client/UpdateHelpers.fs` — `currentWant` passes `model.syncInfo.unansweredWantIds` to `Want.composeExcluding`.
[x] `src/Client/SyncAnswer.fs` — `hasWantPayload`, `eventsHaveNonNotice`, `reconcileUnanswered`, `continueAutoWant`, `finishWantReply`, `startAutoWantIfIdle`, `installFillOnly`, and `clearUnansweredIfNonNotice`.
[x] `src/Client/Update.fs` — tracks unanswered ids across decoded `PollDone` and applied `SubmitResponse`, clears on non-Notice Events, chains the next 100-id window, starts `PollServer` on view and Load transitions via `startAutoWantIfIdle`, and installs fill-only Want answers across `Loading`, `Uploading`, and `DataOutdated`.
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` — ``PollDone pages past unanswered Absent ids to fetch later visible placeholders`` (`server`), ``non-Notice Server Event clears unansweredWantIds so newly created Node can be wanted`` (`server`), ``unfolding a row with Absent children immediately starts PollServer`` (`server`), ``picking a server Find hit immediately starts PollServer for its Absent children`` (`server`), ``LoadDone and CommandDone immediately start PollServer when currentWant is non-empty`` (`server`), and ``PollDone installs fill-only Want answers while Loading Uploading or DataOutdated`` (`server`).
[x] `16-build.md` with the build result and targeted test counts.

## Stop when

[x] Rewrite `16-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `server`: ``PollDone pages past unanswered Absent ids to fetch later visible placeholders``
  - `server`: ``non-Notice Server Event clears unansweredWantIds so newly created Node can be wanted``
  - `server`: ``unfolding a row with Absent children immediately starts PollServer``
  - `server`: ``picking a server Find hit immediately starts PollServer for its Absent children``
  - `server`: ``LoadDone and CommandDone immediately start PollServer when currentWant is non-empty``
  - `server`: ``PollDone installs fill-only Want answers while Loading Uploading or DataOutdated``
[x] All executed tests pass.
[x] Rewrite `16-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
