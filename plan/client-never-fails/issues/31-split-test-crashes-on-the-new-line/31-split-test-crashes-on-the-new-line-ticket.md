# 31 — Split test crashes on the new line
**Status**: refactor
One job: The shared test of a server merge after a pending split passes, and the graph it reads has the new line absent. Undo removed the Node that split created, and the server merge puts that line's id back on the child list. The Catch-up section of [Multi-client sync](doc/current/sync-mvp.md) is the reason, through [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).

Type: bug-fixing
Blockers: none

## Incident

[x] On staging, ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` throws `KeyNotFoundException` on `next.graph.nodes.[suffixId]` at line 216.
[x] The confirmed cause is in [31 — Investigate](31-investigate.md). The test expects the created Node. Undo removes that Node.

## Inputs

### Working

[x] ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` (lines 193–217) builds a pending split, then calls `ResidentProjection.applyOpsForSync` with a server `Replace` and a server `SetText`.
[x] `middleSplitOps` in `tests/Shared.Tests/SplitOriginFixtures.fs` (lines 26–30) is that pending split: `Op.NewNode` with text `lo`, a child-list insert of that Node, and `Op.SetText` from `hello` to `hel`.
[x] The server ops in the test (lines 200–205) are `ChildListWire.replace` to `[helloId; suffixId; sibId]` and `Op.SetText(helloId, "hello", "hel")`.
[x] `Op.invertAll` in `src/Shared/History.fs` (lines 565–572) drops `Op.NewNode` and `Op.NewSpecialNode`.
[x] `Op.undo` in `src/Shared/History.fs` (lines 576–581) removes a `Op.NewNode` id from `nodes` and from `childMap`.
[x] `ResidentProjection.undoOnePendingEvent` in `src/Shared/ResidentProjection.fs` (lines 154–166) applies the inverse ops, then `undoCreations` calls `Op.undo` for each `Op.NewNode`.
[x] `ResidentProjection.applyOpForSyncAllowing` in `src/Shared/ResidentProjection.fs` (lines 196–219) undoes the other pending edits when an old-value check fails, then applies the server op.
[x] `GraphMutate.replace` in `src/Shared/GraphMutate.fs` (lines 296–300) allows an introduced child id that has no Header. `Map.tryFind` returns `None`, and the child list still gains that id.
[x] `SyncLogic.reapplyLeftoverPending` in `src/Shared/SyncLogic.fs` (lines 237–248) reapplies pending edits after that undo. `SyncLogic.applySyncResponse` (lines 267–268) calls it when the undo ran. This test calls `applyOpsForSync`.

### Reference

- [[plan/context/bug-fix-sequence.md]]
- [[plan/context/ticket-rules.md]]

## Do not load

- Source files other than the test this ticket changes.
- Other Projects under `plan/`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Investigate: reproduce ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge``, and run the other tests in `tests/Shared.Tests/SplitOriginTraceTests.fs`. The cause is in `31-investigate.md`.
3. [x] Investigate: write `31-investigate.md` with the cause, the files and functions, and the smallest fix. Change no source code.
4. [x] Change the assertion at line 216 of `tests/Shared.Tests/SplitOriginTraceTests.fs` so the test checks that `suffixId` is absent from `next.graph.nodes`. Keep the child-list assertion and the `hel` text assertion.

## Outputs

- `tests/Shared.Tests/SplitOriginTraceTests.fs`
- ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in that file. The `--filter` name is `FullyQualifiedName~applyOpsForSync Replace mismatch`.

[x] ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` calls `ResidentProjection.applyOpsForSync` and expects `Map.tryFind suffixId next.graph.nodes` to be `None`.

## Stop when

[x] Rewrite `31-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the fix changes a file other than `tests/Shared.Tests/SplitOriginTraceTests.fs`. That change would contradict the Catch-up section of Multi-client sync.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `Shared`: ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge``

[x] All executed tests pass.
[x] Rewrite `31-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
