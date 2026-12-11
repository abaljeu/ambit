# 21 — Fill-only Want installs — build

STOP: more than four tests must be added or changed.

No source file was edited.

## Inputs read again

Checked Inputs stayed as the ticket states them. These unchecked lines match the code.

- `ResidentProjection.installWantAnswer` is lines 207–221 in `src/Shared/ResidentProjection.fs`. It still writes every returned Header and every returned child list with `Map.add`.
- `Want.compose` is lines 39–46 in `src/Shared/Want.fs`. It still returns the Absent ids on the walk, at most 100.
- `currentWant` is lines 50–56 in `src/Client/UpdateHelpers.fs`. It still calls `Want.composeWhenServerReady` when `model.syncInfo.isServerReady` is true.
- `recoveredEditingSelection` is lines 78–92 in `src/Shared/ViewModelRowState.fs`. Its last fallback is still `ViewModelSiteMap.firstChildSelection`.
- The 2026-12-11 Notes bullet in `plan/client-never-fails/project.md` states that a Poll or Want answer only fills an Absent Node and that a held child list is the true one. It does not state that the Browser can tell a true leaf. That sentence is already on the Reference line.

## Tests

Each of these must be added or changed before the fill-only install can land. The cap is four.

- ``composeWhenServerReady asks for a Parsed Header with no Children`` in `tests/Shared.Tests/WantTests.fs` calls `Want.composeWhenServerReady`. Process step 4 deletes that function. The test has to state that a held Parsed leaf stays off the Want list.
- ``ready Poll installs Children for a Parsed parent with no Children`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` expects `UpdateHelpers.currentWant` to contain that parent once the Server is ready. Process step 4 makes that call return `[]`. This rewrite is the Want-list Output.
- ``stale installWantAnswer after split drops suffix and restores hello text`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` expects the Want answer to replace the held Header and the held child list. Process step 2 keeps both. This rewrite is the fill-only Output.
- ``installWantAnswer refuses a dangling edge`` in `tests/Shared.Tests/WantTests.fs` installs a child list onto a parent that already has `[]` from `Graph.newNode`. Fill-only keeps that held list, so the assertion that the list becomes the dangling edge fails.
- A new test in `tests/Server.Tests/BrowserResidencyClientTests.fs` has to call `Update.update` with `PollDone` and read `selectedNodes`. Outputs names that selection test. It is not in the tree.

The fill-only Output replaces the stale test. The Want-list Output replaces the ready-Poll test. The other three remain. The total is five.

These named Inputs tests still match a fill-only install, so they stay as they are.

- ``installWantAnswer keeps absent key Unloaded and [] Loaded`` in `tests/Shared.Tests/WantTests.fs`
- ``installWantAnswer adds Header for Absent child already on parent list`` in `tests/Shared.Tests/WantTests.fs`

## Source the build would edit

Each file is one Output. None of these edits is in the tree.

- `src/Shared/ResidentProjection.fs` — `installWantAnswer` keeps a held Header and a held child list, and installs only where the Graph holds none.
- `src/Shared/SyncLogic.fs` — delete `rewindPendingBeforeWant` and its call. Keep `undoPendingGraph`, the event-tail fold, and `reapplyLeftoverPending` when `undidPending` is true.
- `src/Client/SearchDialog.fs` — `installCarried` already calls `installWantAnswer`.
- `src/Client/UpdateHelpers.fs` — `currentWant` always calls `Want.compose`.
- `src/Shared/Want.fs` — delete `composeWhenServerReady` and `parsedWithoutChildren`.

`SyncPlanner.restorePending` stays as it is.

## Ask

Approve this set of five tests, or name the one test to drop, and the build can continue.
