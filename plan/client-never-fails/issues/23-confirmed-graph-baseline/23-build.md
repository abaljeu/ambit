# 23 — Confirmed-graph baseline build

Check: pass

The reconcile order is unchanged: undo pending edits, replay the Server events, reapply the remaining pending edits. No second Graph was added. `Op.invertAll` is unchanged.

Alan, 2026-12-12, replaces the review's suggested patch:

- Undo of a pending edit during catch-up returns the failure. `Op.withoutCreatedNodes` is removed. `ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph` share `ResidentProjection.undoOnePendingEvent`.
- A successful undo still removes a created Node with `Op.undo`, after the inverse ops. Inverse apply keeps `guardUnparsed` false, from [28 — Undo succeeds inside an unparsed document](../28-undo-succeeds-in-unparsed-document/28-undo-succeeds-in-unparsed-document-ticket.md).
- A failed undo names the edit. `Update.applyFailure` calls `rejectPending`. The sync state becomes `ServerRejected`. `SyncRiskAlert.serverRejectedAlertText` tells the user to reload.
- A reapplied creation keeps the `updateTime` that `Node.Create` stamps. ``creation undo in the Poll reconcile`` still compares `{ made with updateTime = header.updateTime }`.
- The length of `Op.applyAllowed` stays for the refactor step.

``creation undo in the Poll reconcile`` reads the parent's child list. The created id is in that list once.

## Files

- `src/Shared/History.fs`
- `src/Shared/ResidentProjection.fs`
- `src/Shared/SyncLogic.fs`
- `src/Client/Update.fs`
- `tests/Shared.Tests/SyncLogicTests.fs`
- `tests/Server.Tests/BrowserResidencyClientTests.fs`

## Tests

Passed, via `scripts/agent-test.sh --filter`.

- ``creation echo keeps later edits``
- ``creation undo in the Poll reconcile``
- ``creation undo in the catch-up baseline``
- ``applySyncResponse re-applies trailing pending after precondition undo``
- ``consumeCatchUpPoll rewinds to baseline and preserves History``
- ``applySyncResponse re-applies pending after Want rewind``
- ``externalChanges ACK notes catch-up without rejecting or changing graph``
- ``create inverse retains detached nodes and Redo reconnects their identities``
- ``Ev.inverseOps inverts EventBody ops and drops NewNode``
- ``failed undo during catch-up stops sync and names the edit``
- ``undo of SetText inside an Unparsed File restores the text``
- ``applyLocalUndo inside an Unparsed File restores the text``
- ``Op.undo of each Op kind on a Current graph leaves parse state``

The same filter on `SyncLogicTests`, `AckReconcileTests`, `ResidentProjectionApplyTests`, and `HistoryTests` passed 159. `BrowserResidencyClientTests` passed 9.

## Ask

Review is the next step.
