# 23 — Confirmed-graph baseline build

Check: pass

The reconcile is unchanged: undo pending edits, replay the Server events, reapply the remaining pending edits. No second Graph was added. `Op.invertAll` is unchanged.

A `Op.NewNode` or `Op.NewSpecialNode` for an id the Graph already holds leaves that Node in place. After the inverse ops, `ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph` remove each Node that the undone pending ops created. A later reapply of that creation stamps a new `updateTime`. The other Header fields match the Header the client made.

## Files

- `src/Shared/History.fs`
- `src/Shared/ResidentProjection.fs`
- `src/Shared/SyncLogic.fs`
- `tests/Shared.Tests/SyncLogicTests.fs`
- `tests/Shared.Tests/AckReconcileTests.fs`

## Tests

Passed 9, Failed 0, via `scripts/agent-test.sh --filter`.

- ``creation echo keeps later edits``
- ``creation undo in the Poll reconcile``
- ``creation undo in the catch-up baseline``
- ``applySyncResponse re-applies trailing pending after precondition undo``
- ``consumeCatchUpPoll rewinds to baseline and preserves History``
- ``applySyncResponse re-applies pending after Want rewind``
- ``externalChanges ACK notes catch-up without rejecting or changing graph``
- ``create inverse retains detached nodes and Redo reconnects their identities``
- ``Ev.inverseOps inverts EventBody ops and drops NewNode``

## Ask

Review is the next step. The reapplied creation's `updateTime` is a new stamp. Should that stamp stay new?
