# 23 — Confirmed-graph baseline build run

Check: pass. No stop.

## What changed

A Node creation whose id the Graph already holds leaves that Node's Header and child list in place. Undoing pending edits now removes a Node that a pending `Op.NewNode` or `Op.NewSpecialNode` created, after the inverse ops. The reconcile still undoes pending edits, replays Server events, and reapplies the remaining pending edits. `Op.invertAll` is unchanged. No second Graph was added.

A creation that is removed and then reapplied gets a new `updateTime`. Text, classes, name, kind, owner, and document state match the Header the client made.

## Files

- `src/Shared/History.fs`
- `src/Shared/ResidentProjection.fs`
- `src/Shared/SyncLogic.fs`
- `tests/Shared.Tests/SyncLogicTests.fs`
- `tests/Shared.Tests/AckReconcileTests.fs`
- `plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md`
- `plan/client-never-fails/issues/23-confirmed-graph-baseline/23-build.md`
- `plan/client-never-fails/project.md`

## Tests

`scripts/agent-test.sh --filter` on the nine tests Outputs names.

Passed 9. Failed 0.
