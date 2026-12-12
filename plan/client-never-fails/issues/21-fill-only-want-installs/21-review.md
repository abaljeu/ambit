Check: pass

# 21 — Fill-only Want installs

Ticket: [[21-fill-only-want-installs-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is the branch `cursor/fill-only-want-installs-c36d` against `origin/staging`, pull request [21 — Fill-only Want installs](https://github.com/abaljeu/ambit/pull/714).

`ResidentProjection.installWantAnswer` keeps a Header already in `graph.nodes` and a child list already in `graph.childMap`, including `[]`. It adds a Header or a child list only where that key is absent. `UpdateHelpers.currentWant` calls `Want.compose`. `Want.composeWhenServerReady` and `Want.parsedWithoutChildren` are gone. `SyncLogic.rewindPendingBeforeWant` and `SyncLogic.hasWantPayload` are gone. `SyncLogic.applySyncResponse` still folds the event tail first and calls `SyncLogic.reapplyLeftoverPending` when `undidPending` is true. `SyncLogic.consumeCatchUpPoll` still rewinds to the baseline, replays the Poll events, and reapplies leftover pending.

## 1. Standards

- `python3 scripts/standards-scan.py --diff origin/staging` exits 0 and prints no line.
- `ResidentProjection.installWantAnswer` is lines 207–226, 20 lines. The local `fillAbsent` is lines 212–214, 3 lines.
- `SyncLogic.graphAfterWant` is lines 184–195, 12 lines. `SyncLogic.applySyncResponse` is lines 241–256, 16 lines. `SyncLogic.reapplyLeftoverPending` is lines 222–234, 13 lines. `SyncLogic.consumeCatchUpPoll` is lines 483–501, 19 lines.
- `Want.compose` is lines 32–39, 8 lines. `UpdateHelpers.currentWant` is lines 50–52, 3 lines.
- `src/Shared/Want.fs` is 39 lines. `src/Shared/ResidentProjection.fs` is 523 lines. `src/Shared/SyncLogic.fs` is 624 lines. `src/Client/UpdateHelpers.fs` is 508 lines. Each stays under 800 lines.
- **Judgement** — Duplicated Code. `helloSibZoom` in `tests/Server.Tests/BrowserResidencyClientTests.fs` repeats `zoomHelloSib` in `tests/Shared.Tests/SplitOriginTraceTests.fs`. The Enter ops in ``PollDone keeps the Enter row selected when a Want answer is stale`` repeat `middleSplitOps` in that same file, then add `Op.SetText`.
- **Judgement** — Mysterious Name. ``installWantAnswer refuses a dangling edge on a held child list`` in `tests/Shared.Tests/WantTests.fs` fails the test when `ResidentProjection.installWantAnswer` returns `Error`. The parent from `ModelBuilder.createNodes` already has child list `[]`, and the fact expects that held list to stay.

## 2. Spec

- One job, cursor stays. ``PollDone keeps the Enter row selected when a Want answer is stale`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Update.update` with `SysMsg (PollDone ...)`. `Update.pollDone` reaches `Update.applyUnstatedPoll`, which calls `SyncLogic.applySyncResponse`. The stale child list for the zoom is dropped because that list is held. The Enter row stays in `Graph.children`. `UpdateHelpers.withSiteMap` keeps `selectedNodes` on that row. The mode stays `Editing` with text `lo!`.
- One job, stop asking for a held Node. `UpdateHelpers.currentWant` calls `Want.compose`. `Want.compose` keeps an id whose Header is absent. A held Parsed leaf with child list `[]` stays off the list, with the Server ready and with the Server cold.
- Alan's rule, fill absent only. `ResidentProjection.installWantAnswer` uses `fillAbsent` for `graph.nodes` and for `graph.childMap`. A returned Header for a held id stays the held Header. A returned child list for a held parent stays the held list.
- Alan's rule, event path stays. `SyncLogic.foldProjectedEvents` still calls `ResidentProjection.applyOpsForSyncAllowing`. `ResidentProjection.applyOpForSyncAllowing` still calls `undoAllPending` when the old-value precondition fails, then applies the Server op. `SyncLogic.applySyncResponse` calls `SyncLogic.reapplyLeftoverPending` when that undo sets `undidPending`. `SyncLogic.consumeCatchUpPoll` still assigns `baseline.graph`, replays with `foldProjectedEvents`, and calls `reapplyLeftoverPending`.
- Route every Want answer. `SyncLogic.graphAfterWant` calls `installWantAnswer` for `SyncLogic.applySyncResponse` and `SyncLogic.applyWantPreservingPending`. `SyncAnswer.apply` and `SyncAnswer.applyChangeSuccess` call `applyWantPreservingPending`. `Update.applyCatchUpAnswer` calls `SyncAnswer.apply`. `SearchDialog.installCarried` calls `installWantAnswer` with `Map.empty`.
- Absent fill still returns `Ok`. ``applySyncResponse refuses dangling Want edges`` in `tests/Shared.Tests/SyncLogicTests.fs` unloads the parent and expects the child id with no Header to stay on the installed list. That fact passed.
- `SyncPlanner.restorePending` has no line in this diff.
- No findings.

## 3. Arch

- Resident projection. `ResidentProjection.installWantAnswer` stays in `src/Shared/ResidentProjection.fs`. It returns `Ok` and adds a Header that was absent. A new child list may name a child id with no Header. `Graph.fromNodes` keeps that id on the list.
- Want. `Want.compose` stays in `src/Shared/Want.fs`. It keeps ids whose Header is absent, in walk order, at most 100.
- Notice apply. `SyncLogic.applySyncResponse` and `SyncLogic.consumeCatchUpPoll` stay in `src/Shared/SyncLogic.fs`.
- Browser sync helpers. `UpdateHelpers.currentWant` stays in `src/Client/UpdateHelpers.fs`.
- No findings.

## 4. Tests

- ``stale installWantAnswer keeps the held split and fills an Absent Node`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` calls `ResidentProjection.installWantAnswer`. It reads `installed.nodes` text `hel`, `lo`, and `arrived`, and `Graph.children` for the zoom and for the absent parent.
- ``PollDone keeps the Enter row selected when a Want answer is stale`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Update.update`. It reads `ViewModel.focusedNodeId` on `next.selectedNodes` and the suffix id in `next.siteMap.entries`.
- ``currentWant is empty when every walked id is held and the Server is ready`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `UpdateHelpers.currentWant`. It reads `[]` when `syncInfo.isServerReady` is true. The same fact also reads `[]` when that flag is false.
- ``compose leaves a held Parsed leaf off the Want list`` in `tests/Shared.Tests/WantTests.fs` calls `Want.compose`. A held leaf stays off the list. An absent id on the same walk stays on the list.
- ``installWantAnswer refuses a dangling edge on a held child list`` in `tests/Shared.Tests/WantTests.fs` calls `ResidentProjection.installWantAnswer` and reads `Graph.children` for the held parent.
- Helpers for the split fact: `zoomHelloSib`, `applyMiddleSplit`, `requireOk`, and `owned` in `tests/Shared.Tests/SplitOriginTraceTests.fs`. `applyMiddleSplit` calls `ChangeValidation.applyOps`.
- Helpers for the Want facts: `zoomWithChildren` and `owned` in `tests/Shared.Tests/WantTests.fs`. `absentUnloaded` in `tests/Shared.Tests/GraphChildMapHelpers.fs`. `Node.withDocumentState` in `src/Shared/Model.fs`. `Graph.fromNodes` in `src/Shared/GraphBuild.fs`.
- Helpers for the empty Want fact: `parsedEmptyParent`, `modelFor`, and `requireOk` in `tests/Server.Tests/BrowserResidencyClientTests.fs`. `parsedEmptyParent` calls `Graph.addDetachedNode`, `Graph.replace`, and `ViewModel.buildSiteMapFrom`. The ready model uses `SyncInfo.withServerReady`.
- Helpers for the selection fact: `helloSibZoom`, `applyOpsOrFail`, `changeEvent`, and `modelFor` in `tests/Server.Tests/BrowserResidencyClientTests.fs`. `helloSibZoom` calls `ModelBuilder.createNodes` in `src/Shared/ModelBuilder.fs` and `Graph.replace`. `applyOpsOrFail` calls `ChangeValidation.applyOps`. The selection uses `ViewModel.buildSiteMapFrom` and `ViewModel.singleSelection`.
- This review ran targeted filters. `scripts/agent-test.sh --filter` on `tests/Shared.Tests` passed 9, failed 0. `scripts/agent-test.sh --filter` on `tests/Server.Tests` for the two Output facts passed 2, failed 0.

## 5. Miss

- No findings.

## 6. Found elsewhere

The following issues were found beyond the ticket scope.  The fixes are suggested.

- **Problem.** The 2026-12-11 Notes bullet in `plan/client-never-fails/project.md` states that a held child list is the true one. It leaves out a separate sentence that the Browser can tell a true leaf.
- **Fix.** Add that sentence to the bullet only when Alan's rule includes it.
- Rejected. The same bullet already says a held child list is the true one. `Want.compose` leaves a held Parsed leaf off the Want list because that empty list is held.
- **Problem.** The Want section in `doc/current/browser.md` still says `currentWant` calls `Want.composeWhenServerReady` when the Server is ready, and that a Poll installs Children onto a Parsed leaf that already has an empty child list.
- **Fix.** The doc step for this ticket rewrites that section so `currentWant` calls `Want.compose`, and a held child list stays.
- Accepted. That rewrite belongs to the doc step.
