# 16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy build

Ticket: [16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy](16-responsive-unanswered-safe-want-poll-loop-ticket.md)

## Index

`SyncInfo` (`src/Shared/ViewModelSync.fs`) adds `unansweredWantIds: Set<NodeId>` (initialized to `Set.empty`), `withUnansweredWantIds`, and `clearUnansweredWantIds`. `UpdateHelpers.currentWant` (`src/Client/UpdateHelpers.fs`) calls `Want.composeExcluding model.syncInfo.unansweredWantIds`. `SyncAnswer` (`src/Client/SyncAnswer.fs`) adds `hasWantPayload`, `eventsHaveNonNotice`, `clearUnansweredIfNonNotice`, `reconcileUnanswered`, `continueAutoWant`, `finishWantReply`, `startAutoWantIfIdle`, and `installFillOnly`. `Update` (`src/Client/Update.fs`) tracks unanswered ids across decoded `PollDone` (`responseEventId.IsSome`) and applied `SubmitResponse`, clears them on non-Notice Server Events (including `LoadDone` and `CommandDone`), pipes `ApplyOp`, `BootGraphApplied`, `LoadDone`, and `CommandDone` through `SyncAnswer.startAutoWantIfIdle`, and installs fill-only Want answers while preserving `SyncState` across `Loading`, `Uploading`, and `DataOutdated` (also calling `withSiteMapAfterServerSync` in `submitPendingAfterNotices`).

## Tests

- Red check before `SyncAnswer.fs` / `Update.fs` edits: all 6 named tests failed on assertions (`unansweredWantIds` empty on `PollDone` paging and non-Notice Event tests, `syncState = Idle` instead of `Polling` on unfold / Find pick / `LoadDone` + `CommandDone`, and `absentId` missing during `Loading` / `Uploading` / `DataOutdated`).
- `scripts/agent-test.sh --filter` (`server`): ``PollDone pages past unanswered Absent ids to fetch later visible placeholders``, ``non-Notice Server Event clears unansweredWantIds so newly created Node can be wanted``, ``unfolding a row with Absent children immediately starts PollServer``, ``picking a server Find hit immediately starts PollServer for its Absent children``, ``LoadDone and CommandDone immediately start PollServer when currentWant is non-empty``, and ``PollDone installs fill-only Want answers while Loading Uploading or DataOutdated`` passed 6, failed 0 (437 ms).
- `scripts/agent-test.sh`: `tests/Server.Tests` passed 22, skipped 0, failed 0 (683 ms; `BrowserResidencyClientTests`).

Source files changed: 4 (`src/Shared/ViewModelSync.fs`, `src/Client/UpdateHelpers.fs`, `src/Client/SyncAnswer.fs`, `src/Client/Update.fs`). Test files changed: 1 (`tests/Server.Tests/BrowserResidencyClientTests.fs`). Named tests added: 6.

## Check

Check: pass
