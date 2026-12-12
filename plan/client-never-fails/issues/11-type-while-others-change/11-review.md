Check: fail: the pause post leaves Editing and moves the field caret to the stale model caret.

# 11 — Type while others change

Ticket: [[11-type-while-others-change-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

`RowView.Behavior.onEditKeyDown` calls `armEditPause` on each key. `armEditPause` calls `AutoDownloadTimer.armOrRearm` with delay 1000. When the timer fires, `UpdateHelpers.postTextOnEditPause` calls `commitTextEdit`. `commitTextEdit` posts through `applyAndPost`. `withPostedEditing` stores the posted text on a new `Editing` value and leaves `mode` as `Editing`. `Layout.applyRowPatches` leaves `#edit-input` text in place when that text is already the live text. Miss names the caret, so the next step is build.

## 1. Standards

1. **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` printed one line and exited 1. The line is `src/Client/RowView.fs:378` MUTABLE, `let mutable private editPauseTimerId`. The measure list is `editPauseDelayMs` 1 line, `editPauseTimerId` 2 lines, `armEditPause` 8 lines, `withPostedEditing` 5 lines, `postTextOnEditPause` 13 lines, and `commitViewRootSelecting` 9 lines. Each of those bindings is within 40 lines. No added source line exceeds 100 characters. `src/Client/RowView.fs` is 526 lines. `src/Client/UpdateHelpers.fs` is 540 lines. The scan printed no glossary phrase and no bare id.
2. **Timer cell.** **Hard.** `RowView.Behavior` stores `editPauseTimerId` with `let mutable`. Cite [[.agents/rules/fsharp-source.md]]: Don't use mutable. `armEditPause` passes that cell to `AutoDownloadTimer.armOrRearm`.
3. **Row patch length.** **Hard.** `Layout.applyRowPatches` in `src/Client/RowView.fs` is 48 lines (lines 88–135). The same binding was 44 lines on staging. The same rule: 40 lines or less per function. The added lines are the `#edit-input` guard in the `SetText` arm.
4. **Leave-edit wrap.** **Judgement.** Duplicated Code. `commitIfEditing`, `commitViewRootSelecting`, and `moveEditImpl` in `src/Client/UpdateHelpers.fs` each set `mode` to `Selecting` after `commitTextEdit`. Source: [[plan/context/SMELLS.md]]. The hunk is `{ posted with mode = Selecting }, effects` and `let leftEdit = { committed with mode = Selecting }`.

## 2. Spec

1. **Partial.** Story 8, Type while others change. The one-second arm and the post are in place: `Behavior.onEditKeyDown`, `Behavior.armEditPause`, `UpdateHelpers.postTextOnEditPause`, and `UpdateHelpers.commitTextEdit`. `withPostedEditing` in `src/Client/UpdateHelpers.fs` builds a new `Editing` value and keeps the `EditCaret` from when the edit started. `ManageFocus.shouldInvoke` in `src/Shared/ViewModelSelection.fs` treats that new value as a focus change. `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` returns false for a new mode reference. `FocusView.placeEditingCaret` in `src/Client/FocusView.fs` then places that stale caret. A click at caret 2, then two typed characters, then the pause, puts the caret back at 2. The test belongs in `tests/Server.Tests/BrowserResidencyClientTests.fs`.

## 3. Arch

1. **Type while others change.** No findings. Arch section 1 item 12, Type while others change, names the row view for the key timer, `armOrRearm` for the timer, and `commitTextEdit` for the post that stays `Editing`. The key handler is `RowView.Behavior.onEditKeyDown` in `src/Client/RowView.fs`. `AutoDownloadTimer.armOrRearm` in `src/Client/AutoDownloadTimer.fs` is unchanged. `UpdateHelpers.postTextOnEditPause` is the fire path in the Browser sync helpers module, and it calls `commitTextEdit`.

## 4. Tests

1. **Targeted run.** This review ran `scripts/agent-test.sh --filter "FullyQualifiedName~commitTextEdit posts text and stays Editing" server`. Passed 1, failed 0. The full suite stayed unrun. Alan's instruction for this run was to skip `scripts/agent-test.sh --full`, so there is no `scripts/check-test.sh` pid.
2. **Named fact.** ``commitTextEdit posts text and stays Editing`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls public `UpdateHelpers.commitTextEdit` with `Editing ("parent", EditCaret.EndOfText)` and text `parent next`. It expects `Editing` with text `parent next`, that text on the Node, and `syncInfo.pending` non-empty. Outputs names that mode and that pending queue. The fact leaves the caret unchecked.
3. **Helpers.** The fact uses these helpers.
   - `parsedEmptyParent`, `modelFor`, and `requireOk` in `tests/Server.Tests/BrowserResidencyClientTests.fs`
   - `Node.Create` and `ChildNode.owner` in `src/Shared/Model.fs`
   - `Graph.create` and `Graph.addDetachedNode` in `src/Shared/GraphBuild.fs`
   - `Graph.replace` in `src/Shared/GraphMutate.fs`
   - `ViewModel.buildSiteMapFrom` in `src/Shared/ViewModelSiteMap.fs`
   - `UpdateHelpers.commitTextEdit` in `src/Client/UpdateHelpers.fs`

## 5. Miss

1. **Partial.** The pause post moves the field caret. `UpdateHelpers.withPostedEditing` in `src/Client/UpdateHelpers.fs`, `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs`, and `FocusView.placeEditingCaret` in `src/Client/FocusView.fs`. The test belongs in `tests/Server.Tests/BrowserResidencyClientTests.fs`.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

1. **Select during an edit.** **Accepted.** **Problem.** `selectRow` and `selectInstance` in `src/Client/UpdateOps.fs`, the `Editing` branch. Each calls `commitTextEdit` and then changes `selectedNodes` only. `commitTextEdit` now leaves `mode` as `Editing`, so the call stays in `Editing` on the new selection. A later fire of `UpdateHelpers.postTextOnEditPause` reads `#edit-input` and posts that text onto the focused Node of the new selection. `RowView.Behavior.wireFoldToggle` sets `Selecting` after `selectInstance`, before `zoomInOp`. **Fix.** Set `mode` to `Selecting` on the committed model in `selectRow` and in `selectInstance`.

## Fix brief

The pause post keeps the field caret where the user is typing. `EditingCaretPreserve.shouldPreserveDomCaret` returns true when the previous mode and the next mode are both `Editing`, the focus is the same, and the `EditCaret` value is the same. A paste or a join that stores a new caret still returns false. `FocusView.placeEditingCaret` then leaves the field caret. `withPostedEditing` still stores the posted text on `Editing`.

Read and change:

- `src/Shared/ViewModel.fs`: `EditingCaretPreserve.shouldPreserveDomCaret`
- `tests/Server.Tests/BrowserResidencyClientTests.fs`: a fact that calls `UpdateHelpers.commitTextEdit` on an `Editing` model and asserts `EditingCaretPreserve.shouldPreserveDomCaret` is true for the model before the call and the model after the call

Read:

- `src/Client/UpdateHelpers.fs`: `withPostedEditing`, `commitTextEdit`, `postTextOnEditPause`
- `src/Client/FocusView.fs`: `placeEditingCaret`, `manageFocus`
- `src/Shared/ViewModelSelection.fs`: `ManageFocus.shouldInvoke`
- `src/Client/RowView.fs`: `Layout.applyRowPatches`
- `tests/Shared.Tests/ViewModelTests.fs`: the `EditingCaretPreserve` facts, including the paste facts and ``EditingCaretPreserve false when EditCaret in model changes``

The test helpers for that change:

- `parsedEmptyParent` and `modelFor` in `tests/Server.Tests/BrowserResidencyClientTests.fs`
- `UpdateHelpers.commitTextEdit` in `src/Client/UpdateHelpers.fs`
- `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs`
