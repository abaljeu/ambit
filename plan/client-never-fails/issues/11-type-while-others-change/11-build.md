# 11 — Type while others change

Check: pass

`RowView.Layout.onEditKeyDown` calls `AutoDownloadTimer.armOrRearm` on each key with delay 1000. When that timer fires, `UpdateHelpers.postTextOnEditPause` calls `commitTextEdit`. `commitTextEdit` posts through `applyAndPost` and leaves `mode` as `Editing`, with the posted text stored on that `Editing` value.

These callers set `mode` to `Selecting` after `commitTextEdit`:

- `commitIfEditing`
- `commitViewRootSelecting`, used when the view root is edited and there is no split
- `moveEditImpl`, when the caret cannot move to another row

`Layout.applyRowPatches` leaves `#edit-input` text in place when the patch text is already the live text, so the caret stays in the box.

`Gambol.Client.fsproj` compiles `AutoDownloadTimer.fs` before `RowView.fs`, so `onEditKeyDown` can call `armOrRearm`. `AutoDownloadTimer.armOrRearm` itself is unchanged. The auto-download caller still passes its own delay.

Ticket 23 — Confirmed-graph baseline is `done` on staging. Its reconcile leaves `onEditKeyDown`, `commitTextEdit`, and `armOrRearm` for this ticket. The story order in [Client never fails on server data](plan/client-never-fails/arch.md) is Merge in progress, then Type while others change, then Edited Node removed.

The build added one test. The ticket names it:

- ``commitTextEdit posts text and stays Editing``

`scripts/agent-test.sh --filter` for that test in `tests/Server.Tests` passed: 1 test.

The verdict is this file. [Ticket rules](plan/context/ticket-rules.md) keep the check line here.

## Found elsewhere

`selectRow` and `selectInstance` in `src/Client/UpdateOps.fs` call `commitTextEdit` while `mode` is `Editing` and then change the selection only. `commitTextEdit` now leaves `Editing`. A call while a row is being edited stays in `Editing` after the post.

The bullet double-click in `RowView.Behavior.wireFoldToggle` sets `Selecting` before `zoomInOp`, so that caller still leaves edit mode.

Set `mode` to `Selecting` on the committed model in `selectRow` and in `selectInstance`.

## Caret through the pause post

Check: pass

`EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` returns true when the previous mode and the next mode are both `Editing`, the focus is the same, and the `EditCaret` value is the same. `FocusView.placeEditingCaret` then leaves the field caret. `UpdateHelpers.withPostedEditing` still stores the posted text on `Editing`.

A paste or a join that stores a new caret returns false. The field uses that caret.

Alan, 2026-12-12, closes the select-during-edit note above. Selecting another row during an edit stays in edit mode. That behavior is correct. `selectRow` and `selectInstance` keep `Editing`.

The refactor step takes these findings:

- the mutable timer cell `editPauseTimerId` in `RowView.Behavior`
- the length of `Layout.applyRowPatches`

`python3 scripts/standards-scan.py --diff origin/staging` names that timer cell. `sameCaretSameFocus` is 6 lines.

The build added one test. The ticket names it:

- ``commitTextEdit keeps the field caret through the pause post``

`scripts/agent-test.sh --filter` for `FullyQualifiedName~commitTextEdit` in `tests/Server.Tests` passed: 2 tests.

`scripts/agent-test.sh --filter` for `EditingCaretPreserve` and `one-line paste` in `tests/Shared.Tests` passed: 10 tests.

The branch contains staging. Status is `review`.

[Projects overview](plan/index.md) names [11 — Type while others change](11-type-while-others-change-ticket.md) as the next ticket. That row stays at the top.
