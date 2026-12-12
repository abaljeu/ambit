# 21 — Fill-only Want installs — build

Check: pass

Alan approved the five tests. `installWantAnswer` keeps a held Header and a held child list, and fills only where the Graph holds none. `currentWant` always calls `Want.compose`.

## Deleted

Each piece existed to repair a Want answer that overwrote a held Node.

- `SyncLogic.rewindPendingBeforeWant`
- `SyncLogic.hasWantPayload`, which only that rewind called
- the `didRewind` branch in `applySyncResponse`, which reapplied pending after that rewind
- `Want.composeWhenServerReady`
- `Want.parsedWithoutChildren`

`undoPendingGraph` stays. The event tail still folds first. `reapplyLeftoverPending` still runs when `undidPending` is true. `SyncPlanner.restorePending` is unchanged. `SearchDialog.installCarried` already calls `installWantAnswer`, so that file has no line change.

## Tests

- ``compose leaves a held Parsed leaf off the Want list`` in `tests/Shared.Tests/WantTests.fs`
- ``installWantAnswer refuses a dangling edge on a held child list`` in `tests/Shared.Tests/WantTests.fs`
- ``stale installWantAnswer keeps the held split and fills an Absent Node`` in `tests/Shared.Tests/SplitOriginTraceTests.fs`
- ``currentWant is empty when every walked id is held and the Server is ready`` in `tests/Server.Tests/BrowserResidencyClientTests.fs`
- ``PollDone keeps the Enter row selected when a Want answer is stale`` in `tests/Server.Tests/BrowserResidencyClientTests.fs`

## Check

[ ] `scripts/agent-test.sh --filter` for the three Shared facts: Passed 3, Failed 0
[ ] `scripts/agent-test.sh --filter` for the two Server facts: Passed 2, Failed 0
