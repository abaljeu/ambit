# 21 — Fill-only Want installs
**Status**: refactor
One job: The outliner who edits with Enter and Backspace keeps the cursor on the row being edited when a Want answer arrives, and the Browser stops asking the Server for Nodes it already holds. Alan's rule of 2026-12-11 in [Client never fails on server data](plan/client-never-fails/project.md) is the reason: once the Browser holds a Node, only an Event alters it locally, and a Poll or Want answer only fills Absent Nodes.

Type: bug-fixing
Blockers: none

## Incident

[ ] Incident A: during normal editing with Enter and Backspace, after back-and-forth with the Server, the cursor jumps to the first Node.
[ ] Likely mechanism from the 2026-12-11 audit, not yet reproduced: an acknowledgement's Want answer overwrites the leaf being edited while a second edit is queued, the new row leaves the tree, and selection falls back to `firstChildSelection`.
[ ] PR #711 "06: Children missing on the first connect after idle" (squash b83271b2) added `Want.composeWhenServerReady`. It re-asks every Parsed leaf with an empty child list, so the Want list never empties and Polling never stops. That keeps Want answers arriving during editing.

## Inputs

### Working

[ ] `ResidentProjection.installWantAnswer` in `src/Shared/ResidentProjection.fs` (lines 207–222) has type `Map<NodeId, ChildNode list> -> Node list -> Graph -> Result<Graph, string>`. It writes every returned Header with `Map.add`, even when the Graph already holds that id, and writes every returned child list with `Map.add`, even when the Graph already holds that child list. `installWantAnswer` spans lines 207–221 in `src/Shared/ResidentProjection.fs`.
[x] `SyncLogic.graphAfterWant` in `src/Shared/SyncLogic.fs` (lines 184–194) calls `installWantAnswer` with `response.childMap` and `response.nodes`, unless both are empty.
[x] `SyncLogic.applySyncResponse` in `src/Shared/SyncLogic.fs` (lines 255–271) folds the event tail, calls `rewindPendingBeforeWant`, installs the Want answer through `graphAfterWant`, and calls `reapplyLeftoverPending` when `undidPending` or `didRewind` is true.
[x] `SyncLogic.rewindPendingBeforeWant` in `src/Shared/SyncLogic.fs` (lines 219–228) undoes `state.pending` with `undoPendingGraph` when the response carries a Want payload and `pending` is non-empty.
[x] `SyncLogic.applyWantPreservingPending` in `src/Shared/SyncLogic.fs` (lines 276–282) installs the Want answer through `graphAfterWant` on the current Graph and leaves `pending` as it is.
[x] `SyncAnswer.apply` and `SyncAnswer.applyChangeSuccess` in `src/Client/SyncAnswer.fs` call `applyWantPreservingPending`.
[x] Callers of `SyncAnswer`: `applyIgnoredSubmitAnswer` and `finishAppliedSubmit` in `src/Client/Update.fs`, `applyCatchUpAnswer` in `src/Client/Update.fs`, and the acknowledgement arms in `src/Client/UpdateWorkspaceSync.fs`.
[x] `SyncLogic.consumeCatchUpPoll` in `src/Shared/SyncLogic.fs` (lines 499–516) replays the Poll events from `baseline.graph` and reapplies leftover pending. It installs no Want answer itself. `applyCatchUpAnswer` in `src/Client/Update.fs` installs the Poll's Want answer afterwards through `SyncAnswer.apply`.
[x] `installCarried` in `src/Client/SearchDialog.fs` (lines 55–66) calls `ResidentProjection.installWantAnswer` with `Map.empty` and the carried Nodes, so a carried Header replaces a held Header.
[x] `SyncPlanner.restorePending` in `src/Shared/SyncPlanner.fs` (lines 82–97) reapplies saved pending Events onto a fresh Server snapshot with `ChangeValidation.applyOps`. It calls no Want install. `mergePendingAfterLoad` in `src/Client/App.fs` calls it after `StateLoaded`.
[ ] `Want.compose` in `src/Shared/Want.fs` (lines 41–47) returns the Absent ids on the Included walk plus three child ranks, at most 100. `Want.compose` spans lines 39–46 in `src/Shared/Want.fs`.
[x] `Want.composeWhenServerReady` in `src/Shared/Want.fs` (lines 50–58) returns those Absent ids, then the Parsed Headers Loaded with no Children, at most 100.
[ ] `currentWant` in `src/Client/UpdateHelpers.fs` (lines 49–56) uses `Want.composeWhenServerReady` when `model.syncInfo.isServerReady` is true, and `Want.compose` otherwise. `currentWant` spans lines 50–56 in `src/Client/UpdateHelpers.fs`.
[x] `continueAutoWant` in `src/Client/Update.fs` (lines 45–57) starts another Poll when the response carried a Want answer and `currentWant model` is non-empty.
[x] `withSiteMap` in `src/Client/UpdateHelpers.fs` refreshes the selection with `ViewModel.refreshSelection` and falls back to `ViewModel.firstChildSelection` (lines 460–465) when the selected row is gone.
[ ] `recoveredEditingSelection` in `src/Shared/ViewModelRowState.fs` (lines 78–93) ends with `ViewModelSiteMap.firstChildSelection` as its last fallback. `recoveredEditingSelection` spans lines 78–92 in `src/Shared/ViewModelRowState.fs`.
[x] ``composeWhenServerReady asks for a Parsed Header with no Children`` in `tests/Shared.Tests/WantTests.fs` expects a Parsed leaf with no Children in the ready Want.
[x] ``ready Poll installs Children for a Parsed parent with no Children`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` expects `currentWant` to contain a Parsed parent with no Children once the Server is ready.
[x] ``stale installWantAnswer after split drops suffix and restores hello text`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` records the overwrite: a stale Want answer removes the split suffix from the parent child list and restores the old text.
[x] ``installWantAnswer keeps absent key Unloaded and [] Loaded`` and ``installWantAnswer adds Header for Absent child already on parent list`` in `tests/Shared.Tests/WantTests.fs` check the fill behaviour for Absent Nodes.

### Reference

[x] [Size limit](plan/context/size-limit.md) caps a ticket at 8 source files and 4 tests. This ticket expects 5 source files and 4 tests added or changed.
[ ] The 2026-12-11 Notes bullet in `plan/client-never-fails/project.md` states the rule: the Server always sends a Node with its children, so a held child list is the true one and the Browser can tell a true leaf. The 2026-12-11 Notes bullet at line 20 of `plan/client-never-fails/project.md` states polls and Want answers only fill absent nodes and that a held child list is the true one; it does not state that the Browser can tell a true leaf.

## Do not load

[x] Closed: the event reconcile path. Keep the undo of pending, the replay of Server events, and the reapply of leftover pending that the event tail needs. [23 — Confirmed-graph baseline](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) replaces it.
[x] Closed: `SyncLogic.consumeCatchUpPoll`, `reconcileExternalAck`, `reconcileAck`, and `finishReconcileAck`, except that any Want answer they lead to goes through the fill-only install.
[x] Closed: the Want walk order and the 100-id cap. [24 — Absent Nodes always fill](plan/client-never-fails/issues/24-absent-nodes-always-fill/24-absent-nodes-always-fill-ticket.md) changes the walk.
[x] Closed: `GraphMutate.replace`. [22 — Full child-list check in GraphMutate.replace](plan/client-never-fails/issues/22-full-child-list-check/22-full-child-list-check-ticket.md) changes it.
[x] Closed: Server code. The Server already sends each Node with its child list.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Change `ResidentProjection.installWantAnswer` into the one fill-only install, named `fillAbsent` or kept under its present name. For a returned Header whose id is already in `graph.nodes`, keep the held Header. For a returned child list whose parent already has a child list in `graph.childMap`, keep the held child list. Install a Header or a child list only where the Graph holds none. Keep the dangling-edge refusal.
3. [x] Route every Want answer through that one install: `graphAfterWant` for `applySyncResponse` and `applyWantPreservingPending`, the catch-up answer in `applyCatchUpAnswer`, the acknowledgement answers through `SyncAnswer`, and `SearchDialog.installCarried`.
4. [x] Change `currentWant` so it always calls `Want.compose`. Delete `Want.composeWhenServerReady` and `parsedWithoutChildren` when nothing else calls them. A held Parsed leaf is a true leaf.
5. [x] Contract: delete `rewindPendingBeforeWant` and its call in `applySyncResponse`, because a fill-only install leaves pending edits on held Nodes as they are. Keep the reapply of leftover pending when `undidPending` is true. Delete any other compensation that exists only to repair an overwritten held Node, and name each deleted piece in `21-build.md`.
6. [x] Leave `SyncPlanner.restorePending` as it is. It reapplies saved pending Events on a fresh snapshot and installs no Want answer.
7. [x] Change the existing tests named in Inputs so they state the fill-only rule, and add the tests named in Outputs. Added and changed tests stay at four or fewer. When more must change, stop and report the list.

## Outputs

[x] `src/Shared/ResidentProjection.fs` — the one fill-only Want install.
[x] `src/Shared/SyncLogic.fs` — `graphAfterWant` uses the fill-only install, and `rewindPendingBeforeWant` is gone.
[x] `src/Client/SearchDialog.fs` — `installCarried` uses the fill-only install.
[x] `src/Client/UpdateHelpers.fs` — `currentWant` always calls `Want.compose`.
[x] `src/Shared/Want.fs` — `composeWhenServerReady` is gone.
[x] Test — fill-only: a Want answer that returns a held Header with different text, or a held parent with a different child list, leaves that Header and that child list unchanged, and still installs a Header and child list for an Absent id.
[x] Fill-only seam: ``stale installWantAnswer keeps the held split and fills an Absent Node`` calls `ResidentProjection.installWantAnswer` in `tests/Shared.Tests/SplitOriginTraceTests.fs` and reads `installed.nodes` Header text and `Graph.children`.
[x] Test — selection stays put: in edit mode on a row created by Enter, with a second edit queued, a Want answer that carries the older state of that row leaves `selectedNodes` and the edited row as they were, and the row stays in the tree.
[x] Selection stays put seam: ``PollDone keeps the Enter row selected when a Want answer is stale`` calls `Update.update` in `tests/Server.Tests/BrowserResidencyClientTests.fs` and reads `next.selectedNodes` and the edited row id on `next.siteMap` after `SysMsg (PollDone ...)`.
[x] Test — the Want list empties: when every id on the walk is held, `currentWant` returns `[]` with the Server ready, including when held Parsed leaves have no Children.
[x] The Want list empties seam: ``currentWant is empty when every walked id is held and the Server is ready`` calls `UpdateHelpers.currentWant` in `tests/Server.Tests/BrowserResidencyClientTests.fs` and reads the returned `NodeId list` when `syncInfo.isServerReady` is true and every walk id is held on the Graph.
[x] `plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md`

## Stop when

[x] Rewrite `21-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a source file outside Outputs.
[ ] Stop when the edit removes the undo and reapply that the event tail uses.
[ ] Stop when a fill-only install would refuse a Want answer that fills an Absent Node.
[ ] Stop when more than four tests must be added or changed. Alan approved the five tests named in `21-build.md`.

## Check

[x] Run `scripts/agent-test.sh --filter` for each test the ticket names in Outputs. The builder runs targeted tests only.
[x] All executed tests pass.
[x] Rewrite `21-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
