# 11 — Type while others change

Ticket: [[11-type-while-others-change-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Check: pass

`RowView.Behavior.onEditKeyDown` calls `armEditPause` on each key. `armEditPause` calls `AutoDownloadTimer.armOrRearm` with delay 1000. When the timer fires, `UpdateHelpers.postTextOnEditPause` calls `commitTextEdit`. `commitTextEdit` posts through `applyAndPost`. `withPostedEditing` stores the posted text on a new `Editing` value and leaves `mode` as `Editing`. `EditingCaretPreserve.shouldPreserveDomCaret` returns true when both modes are `Editing`, the focus is the same, and the `EditCaret` value is the same. `FocusView.placeEditingCaret` then leaves the field caret. `Layout.applyRowPatches` leaves `#edit-input` text in place when that text is already the live text. Miss is empty, so the next step is refactor.

These callers set `mode` to `Selecting` after `commitTextEdit`:

- `commitIfEditing`
- `commitViewRootSelecting`, when the view root is edited and there is no split
- `moveEditImpl`, when the caret cannot move to another row

`RowView.Behavior.wireFoldToggle` sets `Selecting` after `selectInstance` and before `zoomInOp`. `pointerActivateRowAtPos` in `src/Client/UpdateOps.fs`, while `mode` is `Editing`, calls `commitAndStartEditInstanceAtPos`. That posts, sets `Selecting`, then starts `Editing` on the clicked row at the click caret. `selectRow` and `selectInstance` keep `Editing`. Alan, 2026-12-12: selecting another row during an edit stays in edit mode.

`Gambol.Client.fsproj` compiles `AutoDownloadTimer.fs` before `RowView.fs`. `App.runScheduleAutoDownloadTick` passes its own delay to `armOrRearm`.

[Projects overview](plan/index.md) already names 11 — Type while others change as the next ticket. That row stays at the top.

## 1. Standards

1. **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` printed one line and exited 1. The line is `src/Client/RowView.fs:378` MUTABLE, `let mutable private editPauseTimerId`. The measure list is `editPauseDelayMs` 1 line, `editPauseTimerId` 2 lines, `armEditPause` 8 lines, `withPostedEditing` 5 lines, `postTextOnEditPause` 13 lines, `commitViewRootSelecting` 9 lines, and `sameCaretSameFocus` 6 lines. Each of those bindings is within 40 lines. No added source line exceeds 100 characters. The scan printed no glossary phrase and no bare id. `src/Client/RowView.fs` is 526 lines. `src/Client/UpdateHelpers.fs` is 540 lines. `src/Shared/ViewModel.fs` is 461 lines.
2. **Timer cell.** **Hard.** `RowView.Behavior` stores `editPauseTimerId` with `let mutable`. Cite [[.agents/rules/fsharp-source.md]]: Don't use mutable. `armEditPause` passes that cell to `AutoDownloadTimer.armOrRearm`.
3. **Row patch length.** **Hard.** `Layout.applyRowPatches` in `src/Client/RowView.fs` is 48 lines (lines 88–135). The same binding was 44 lines on staging. The same rule: 40 lines or less per function. The added lines are the `#edit-input` guard in the `SetText` arm.
4. **Leave-edit wrap.** **Judgement.** Duplicated Code. `commitIfEditing`, `commitViewRootSelecting`, and `moveEditImpl` in `src/Client/UpdateHelpers.fs` each set `mode` to `Selecting` after `commitTextEdit`. Source: [[plan/context/SMELLS.md]]. Alan decides.

```
{ posted with mode = Selecting }, effects
```

```
let leftEdit = { committed with mode = Selecting }
```

## 2. Spec

1. **Type while others change.** No findings. Story 8, Type while others change: the outliner in edit mode has the edit post after a one-second pause in typing, with edit mode on. `Behavior.onEditKeyDown` re-arms that timer. `UpdateHelpers.postTextOnEditPause` posts through `commitTextEdit`. `withPostedEditing` leaves `mode` as `Editing`. `EditingCaretPreserve.sameCaretSameFocus` keeps the field caret for that post.

## 3. Arch

1. **Type while others change.** No findings. Arch section 1, Story paths, names Type while others change: the row view re-arms the timer, `armOrRearm` holds it, and `commitTextEdit` posts with `mode` staying `Editing`. The key handler is `RowView.Behavior.onEditKeyDown` in `src/Client/RowView.fs`. `AutoDownloadTimer.armOrRearm` in `src/Client/AutoDownloadTimer.fs` takes the caller's delay. `UpdateHelpers.postTextOnEditPause` in `src/Client/UpdateHelpers.fs` is the fire path, and it calls `commitTextEdit`.

## 4. Tests

1. **Targeted run.** This review ran `scripts/agent-test.sh --filter "FullyQualifiedName~commitTextEdit" server`. Passed 2, failed 0. The same script for `FullyQualifiedName~EditingCaretPreserve|FullyQualifiedName~one-line paste` in `tests/Shared.Tests` passed 10, failed 0. This run skips `scripts/agent-test.sh --full`. `scripts/check-test.sh` has no pid from this review.
2. **Named fact.** ``commitTextEdit posts text and stays Editing`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls public `UpdateHelpers.commitTextEdit` with `Editing ("parent", EditCaret.EndOfText)` and text `parent next`. It expects `Editing` with text `parent next`, that text on the Node, and `syncInfo.pending` non-empty. Outputs names that mode and that pending queue.
3. **Caret fact.** ``commitTextEdit keeps the field caret through the pause post`` in the same file calls public `UpdateHelpers.commitTextEdit` on an `Editing` model whose caret is `EditCaret.Utf16Index 2`. It expects that caret on the returned `Editing` value, and `EditingCaretPreserve.shouldPreserveDomCaret` true for the model before the call and the model after the call.
4. **Helpers.** The facts use these helpers.
   - `parsedEmptyParent`, `modelFor`, and `requireOk` in `tests/Server.Tests/BrowserResidencyClientTests.fs`
   - `Node.Create` and `ChildNode.owner` in `src/Shared/Model.fs`
   - `Graph.create` and `Graph.addDetachedNode` on `Graph` in `src/Shared/GraphOps.fs`. The functions are `GraphBuild.create` and `GraphBuild.addDetachedNode` in `src/Shared/GraphBuild.fs`
   - `Graph.replace` on `Graph` in `src/Shared/GraphOps.fs`. The function is `GraphMutate.replace` in `src/Shared/GraphMutate.fs`
   - `ViewModel.buildSiteMapFrom` in `src/Shared/ViewModelOps.fs`. The function is `ViewModelSiteMap.buildSiteMapFrom` in `src/Shared/ViewModelSiteMap.fs`
   - `UpdateHelpers.commitTextEdit` in `src/Client/UpdateHelpers.fs`
   - `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs`

## 5. Miss

1. No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

1. **Select during an edit.** **Rejected.**
   - **Problem.** The pull request records that `selectRow` and `selectInstance` in `src/Client/UpdateOps.fs` keep `Editing` after `commitTextEdit`.
   - **Fix.** None. Alan, 2026-12-12: selecting another row during an edit stays in edit mode. That behavior is correct.
2. **Standards notes listed beyond the ticket.** **Rejected.**
   - **Problem.** The pull request lists the mutable timer cell `editPauseTimerId` in `RowView.Behavior` and the length of `Layout.applyRowPatches` under Found elsewhere.
   - **Fix.** Those two are Hard findings in Standards. The refactor step takes them.
