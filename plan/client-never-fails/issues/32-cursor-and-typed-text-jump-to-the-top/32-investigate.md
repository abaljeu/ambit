# 32 — Cursor and typed text jump to the top on a Server response

## Verdict

The investigate step stops. Build does not start.

A quiet Server response does not move the cursor or the typed characters. The response that does move both is a child-list `Replace` that removes the new cell. The responses that follow one client creating a cell do not send that `Replace`.

## What was run

A temporary driver built an Enter-split of `hello` at offset 3. The new cell text was `lo`. The edit snapshot was `Editing("TYPED", Utf16Index 0)`. The driver then applied the sync functions the client uses and read `ViewModel.planPatchDOM`. The driver was not committed. No file under `src/` or `tests/` changed.

These responses kept the new cell, the instance id, and `Editing("TYPED", Utf16Index 0)`. `ManageFocus.shouldInvoke` was false. The edit row was not recreated.

- Echo of the split, `externalChanges` false.
- That echo plus `NodeUnpersisted` and `NodePersisted` on the zoom parent.
- The same events with `externalChanges` true, then a catch-up replay of the split from the pre-split baseline.
- A Want answer whose child list is the pre-split list `[hello, sib]`. Fill-only install keeps the held child list.
- A poll that applies the split event again on top of the local split.

## Cause of the jump that does reproduce

`ViewModelSelection.refreshSelection` clamps the old focus index while the parent still has children. It looks up the node id only when that clamp returns none.

A `Replace` whose new child list omits the new cell and whose old child list matches the current list applies in place. `SyncLogic.applySyncResponse` does not undo pending and does not re-apply the split. The new cell leaves the child list.

`UpdateHelpers.withSiteMap` then keeps the old index. In the middle-split run the index was 1, so focus moved from the new cell onto `sib`. `ViewModel.retargetEditingSelection` keeps a non-empty draft. The mode stayed `Editing("TYPED", Utf16Index 0)`.

`ViewModel.planPatchDOM` removed the new row and emitted `RecreateRow` for `sib`. The new edit box is seeded by `ViewModel.editInputSeedText`, so the box shows `TYPED`.

`EditingCaretPreserve.sameFocus` compares the parent instance and the focus index. The index was still 1, so `shouldPreserveDomCaret` stayed true while the focused instance changed. `ManageFocus.shouldInvoke` was true. `FocusView.placeEditingCaret` calls `focus()` on the new box and, because preserve is true, does not call `setEditorCaret`. A new contenteditable receives the caret at offset 0.

The typed characters and the caret therefore appear together at the start of the row that inherited the old index.

## Where that row is

The inherited row is the first row of the outline only when the old index is 0, or when `refreshSelection` returns none and `ViewModel.firstChildSelection` runs. `firstChildSelection` is the first child of the zoom root.

Enter at the end of a middle row inserts the new cell at the next index. Dropping that cell lands the draft on the following sibling. In the run, that sibling was `sib`, and `hello` stayed the first row.

Enter that inserts the new cell at index 0 lands the draft on the first child of that parent. When that parent is the zoom root, that child is the first row.

The caret is at the start of the inherited cell in every one of these cases. A new cell's edit snapshot is `EditCaret.Utf16Index 0` from `ViewModelSplitOps.continueEditAfterSplit`.

## Quiet responses

`Server.Api.acceptedChangeResult` returns the stored ops, then later events through the snapshot. `NodeUnpersisted` and `NodePersisted` are notices. `Api.countsAsExternal` is false for a notice. A matching split stays an echo. `SyncLogic.reconcileAck` advances the event id and does not apply the ops again.

`PersistThread` posts `NodePersisting`, `NodePersisted`, or `PersistFailed`. It does not parse. `ParseThread.requeueOnUnparsed` is false. A normal edit does not push the file onto the parse stack. The stack is pushed from load.

`ResidentProjection.installWantAnswer` fills absent headers and absent child lists. A held list, including `[]`, stays. The stale pre-split Want did not remove the new cell.

[11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md) keeps the caret when the same edit box stays. The quiet runs did not replace that box.

[21 — Fill-only Want installs](../21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) is the rule that kept the new cell in the stale Want run. It does not apply to a `Replace` that removes the cell.

## Other poll results

These change sync state. They do not move the draft.

- Re-applying the split while a pending `SetText` of the new cell is already on the graph returns `Undo of pending edit 'SetText' failed: old text does not match`.
- A second local split, with a poll that plays only the first split, returns `Undo of pending edit 'Split' failed: old span out of bounds`.
- `Update.applyFailure` turns a pending-undo failure into `ServerRejected` and clears the pending queue. The graph and the selection stay.
- A poll whose event id is ahead of the client, while pending is non-empty and the tail is not notices only, takes `keepDataOutdated`. The graph stays. `renderSyncRiskAlert` focuses the alert OK button.

## Files and functions

- `ViewModelSelection.refreshSelection` and `EditingCaretPreserve.sameFocus` in `src/Shared/ViewModelSelection.fs` and `src/Shared/ViewModel.fs`
- `ViewModel.retargetEditingSelection` and `ViewModel.editInputSeedText` in `src/Shared/ViewModelRowState.fs`
- `ViewModel.firstChildSelection` in `src/Shared/ViewModelSiteMap.fs`
- `ViewModel.planPatchDOM` in `src/Shared/ViewModelDomPlan.fs`
- `UpdateHelpers.withSiteMap` and `ViewModelSplitOps.continueEditAfterSplit`
- `SyncLogic.reconcileAck`, `SyncLogic.reconcileExternalAck`, `SyncLogic.applySyncResponse`, and `SyncLogic.consumeCatchUpPoll` in `src/Shared/SyncLogic.fs`
- `ResidentProjection.installWantAnswer` and `ResidentProjection.applyOpForSyncAllowing` in `src/Shared/ResidentProjection.fs`
- `FocusView.placeEditingCaret` and `View.patchDOM`
- `Server.Api.acceptedChangeResult` and `PersistThread.runRequest`

## Smallest fix

Do not apply a fix in this step.

The safe change, once a response that removes the new cell is in hand, is to keep an `Editing` selection on the focused node id while that node remains under the same parent. Do not clamp onto a different child. Do not pass the draft to another row. Compare that node id in `EditingCaretPreserve.sameFocus`. When the edit element is new, place the caret after `focus()`.

That change does nothing for the quiet echo, the save notices, the stale Want, or the catch-up of the same split. Those runs already keep the node and do not call `placeEditingCaret`.

## Evidence

The driver result for the dropping `Replace`:

- Before: focus on the new cell, `Editing(TYPED, Utf16Index 0)`.
- After: focus on `sib`, the same mode, children `[hello, sib]`.
- Mutations: `Remove` the new row, `Recreate` `sib`.
- `preserve=True`, `focusMoved=True`, `manageFocus=True`.

The quiet runs listed above printed the new cell id, instance `Sid 3`, `preserve=True`, `focusMoved=False`, `manageFocus=False`, and empty patches.
