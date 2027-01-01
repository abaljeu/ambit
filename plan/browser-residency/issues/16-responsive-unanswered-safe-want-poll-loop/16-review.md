# 16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy

Ticket: [[16-responsive-unanswered-safe-want-poll-loop-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is the 16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy working-tree diff on branch `16-want-poll-loop` against `origin/staging` (`48511c3`).

`SyncInfo` (`src/Shared/ViewModelSync.fs`) adds `unansweredWantIds`, `withUnansweredWantIds`, and `clearUnansweredWantIds`. `UpdateHelpers.currentWant` (`src/Client/UpdateHelpers.fs`) calls `Want.composeExcluding model.syncInfo.unansweredWantIds`. `SyncAnswer` (`src/Client/SyncAnswer.fs`) holds pure Want-answer and auto-want helpers (`hasWantPayload`, `eventsHaveNonNotice`, `clearUnansweredIfNonNotice`, `reconcileUnanswered`, `continueAutoWant`, `finishWantReply`, `startAutoWantIfIdle`, `installFillOnly`) so `src/Client/Update.fs` stays under 800 lines while tracking unanswered ids across decoded `PollDone` (`responseEventId.IsSome`) and applied `SubmitResponse`, clearing them on non-Notice Server Events (including `LoadDone` and `CommandDone`), starting `PollServer` immediately on `ApplyOp`, `BootGraphApplied`, `LoadDone`, and `CommandDone`, and installing fill-only Want answers during `Loading`, `Uploading`, and `DataOutdated`.

## 1. Standards

- **Judgement** — Duplicate import: `src/Client/Update.fs` repeats `open Gambol.Shared` on lines 3 and 4 (pre-existing). Remove in refactor.
- **Hard** — `.agents/rules/fsharp-source.md` line length (`<= 100` chars): `python3 scripts/standards-scan.py` flagged `tests/Server.Tests/BrowserResidencyClientTests.fs` lines 910 (103), 1019 (101), and 1028 (103). Wrap those three lines in refactor.
- `python3 scripts/standards-scan.py` reported zero findings across all `src/` files: no `MUTABLE`, no line over 100 characters, no function over 40 lines, and no glossary phrase hit.
- Source file sizes remain under 800 lines: `ViewModelSync.fs` (142), `UpdateHelpers.fs` (612), `SyncAnswer.fs` (120), `Update.fs` (772).
- New and updated functions stay concise: `hasWantPayload` (4), `eventsHaveNonNotice` (7), `clearUnansweredIfNonNotice` (11), `reconcileUnanswered` (26), `startPollWhenWanted` (7), `continueAutoWant` (13), `finishWantReply` (9), `installFillOnly` (9), `downloadPolledOps` (5), `withUnansweredWantIds` (3), `clearUnansweredWantIds` (3).

## 2. Spec

- No findings.
- Solution 3 **Auto wants** and 24 — Absent Nodes always fill hold: unanswered ids are recorded only on decoded Server replies (`responseEventId.IsSome` or applied `SubmitResponse`), cleared on any non-Notice Server Event (never advancing an extra Poll solely because of a non-Notice Event), and fill-only Want answers install across `Loading`, `Uploading`, and `DataOutdated` while preserving each arm's `SyncState`.
- Failed Polls (`responseEventId = None`) neither mark ids unanswered nor chain a retry Poll.
- `StateLoaded` and `App.startPolling` (5,000 ms) remain untouched; `Effect.PollServer` and `SysMsg.PollDone` union signatures remain unchanged.

## 3. Arch

- No findings.
- Story paths 20 **Wants on Poll**, 21 **Edges in the answer**, and 27 **Growth while I work** hold: view changes (`ApplyOp`), `BootGraphApplied`, `LoadDone`, and `CommandDone` immediately start `PollServer` whenever `graphAtEventLoaded` is true and `currentWant` is non-empty, and `SyncAnswer.fs` concentrates Want-answer logic without pushing `Update.fs` past 800 lines.

## 4. Tests

- `scripts/check-test.sh 374100` printed `DONE` and `/tmp/ambit-full-suite-20261231-203128.log`. The log ends `full suite finished`.
- `tests/Server.Tests` passed 866, skipped 1, failed 0 (Duration: 1 m 50 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 2006, skipped 4, failed 0 (Duration: 34 s). The skips are ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``, ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, and ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``.
- All 6 named tests passed in targeted runs (see [16 — Build](16-build.md)) and check what Outputs specifies.
- Helpers `requireOk`, `findInstanceId`, `modelFor`, `loggedNotice`, `changeEvent`, `pollAnswerFor`, `emptySyncResponse`, `hasPollServer`, `hasPollServerAt`, and `addLinearChain` live in [BrowserResidencyClientTests](../../../../tests/Server.Tests/BrowserResidencyClientTests.fs).
- Helper `buildSiteMapFrom` lives in [ViewModelSiteMap](../../../../src/Shared/ViewModelSiteMap.fs).
- Helper `EventIdFixtures.storedId` lives in [EventIdFixtures](../../../../tests/Shared.Tests/EventIdFixtures.fs).
- Helper `UpdateOps.toggleFoldOp` lives in [UpdateOps](../../../../src/Client/UpdateOps.fs).
- Helpers `SearchDialog.resetSearchResults`, `applyServerReply`, and `runSearchSelectionOp` live in [SearchDialog](../../../../src/Client/SearchDialog.fs).

## 5. Miss

- No findings.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.
