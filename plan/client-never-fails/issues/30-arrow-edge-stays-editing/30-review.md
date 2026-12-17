# 30 — Arrow at the outline's edge stays in edit mode

Ticket: [[30-arrow-edge-stays-editing-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

`UpdateHelpers.chooseMoveEditRow` in `src/Client/UpdateHelpers.fs` picks `MoveEditChoice` before any read of `edit-input`. Arrow up past the first visible row is `MoveEditChoice.Edge` with `EditCaret.Utf16Index 0`. Arrow down past the last visible row is `MoveEditChoice.Edge` with `EditCaret.EndOfText`. `UpdateHelpers.caretAtOutlineEdge` keeps `mode` as `Editing`, keeps that text, sets that caret, and returns no effects. No focused instance, or a focused instance outside the visible rows, is `MoveEditChoice.Unmoved`, and `UpdateHelpers.moveEditImpl` returns `model, []`. A neighbouring visible row goes through `UpdateHelpers.commitThenMoveEdit`, which posts with `commitTextEdit` and opens that row in `Editing`. `UpdateEdit.moveEditUpAtClientX` and `UpdateEdit.moveEditDownAtClientX` in `src/Client/UpdateEdit.fs` call `moveEditImpl`. Miss is empty, so the next step is refactor.

## 1. Standards

1. **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. `python` is absent on this machine, so the scan used `python3` on the same script. The printed `UpdateHelpers` bindings are within 40 lines: `chooseMoveEditRow` is lines 514–529 (16 lines), `caretAtOutlineEdge` is lines 530–534 (5 lines), and `commitThenMoveEdit` is lines 535–560 (26 lines). `moveEditImpl` is lines 561–569 (9 lines). No added source line exceeds 100 characters. `src/Client/UpdateHelpers.fs` is 569 lines. The scan printed no glossary phrase. `measure-fs-size.py` also printed bindings outside this three-dot diff, because that script diffs with two dots, and each of those bindings is within 40 lines.
2. **Bare ticket id.** **Hard.** The Inputs line of this ticket says `Ticket 11` and that line has no name for 11 — Type while others change. Rule: [[.agents/rules/refer-by-name.md]], "Never identify anything only by number." The refactor step adds the name on that line. The code stays as it is.

## 2. Spec

1. **Arrow up.** No findings. The one job: Arrow up on the first visible row stays in edit mode and moves the caret to the start of the cell. `UpdateHelpers.chooseMoveEditRow` returns `EditCaret.Utf16Index 0` when the target index is before the first visible row. `UpdateHelpers.caretAtOutlineEdge` stores that caret on the same `Editing` text.
2. **Arrow down.** No findings. The one job: Arrow down on the last visible row stays in edit mode and moves the caret to the end of the cell. `chooseMoveEditRow` returns `EditCaret.EndOfText` when the target index is past the last visible row. `FocusView.placeEditingCaret` in `src/Client/FocusView.fs` places `EndOfText` at the end of the cell text and places `Utf16Index` at that index. `EditingCaretPreserve.sameCaretSameFocus` in `src/Shared/ViewModel.fs` keeps the field caret only when the `EditCaret` value stays the same, so a new caret is applied.
3. **Text and post.** No findings. The one job: the text stays the same and that keypress posts nothing. `caretAtOutlineEdge` copies the `Editing` text, leaves `selectedNodes` as it is, and returns `[]`. `moveEditImpl` returns `model, []` when `selectedNodes` is `None`, and when `chooseMoveEditRow` returns `Unmoved`.
4. **Neighbour row.** No findings. The ticket closes the move to a neighbouring visible row. `commitThenMoveEdit` still calls `commitTextEdit` and opens that row in `Editing` with the caret from `how`.
5. **Type while others change.** No findings. Story 8, Type while others change: the edit posts after a one-second pause, with edit mode on. `UpdateHelpers.commitTextEdit` and `UpdateHelpers.postTextOnEditPause` stay as they are.

## 3. Arch

1. **Browser sync helpers.** No findings. Arch section 2, Browser sync helpers, names `src/Client/UpdateHelpers.fs`. `chooseMoveEditRow`, `caretAtOutlineEdge`, `commitThenMoveEdit`, and `moveEditImpl` stay in that file. Arch section 1, Type while others change, names `commitTextEdit` for the typing pause. That function stays as it is. The diff changes one source file. The diff adds two tests.

## 4. Tests

1. **Full suite.** `scripts/check-test.sh 2739` printed `DONE`, then `/tmp/ambit-full-suite-20261217-164604.log`. `tests/Server.Tests` passed 842, failed 0, skipped 1. `tests/Shared.Tests` passed 1965, failed 1, skipped 4. The failure is ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` at line 216, `KeyNotFoundException` on `suffixId`. That file is outside this diff. 31 — Split test crashes on the new line changes that assertion so `suffixId` is absent from `nodes`. After the merge of `origin/staging`, that fact passes: 1 test. This diff changes no file under `src/Shared` or `tests/Shared.Tests`.
2. **Arrow up.** ``Arrow up on the first visible row moves the caret to the start`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls public `UpdateEdit.moveEditUpAtClientX` on a `modelFor` VM in `Editing` on the one visible row, with caret `EditCaret.Utf16Index 2`. It expects `Editing` with text `parent`, caret `EditCaret.Utf16Index 0`, the same `selectedNodes`, and empty effects.
3. **Arrow down.** ``Arrow down on the last visible row moves the caret to the end`` in the same file calls public `UpdateEdit.moveEditDownAtClientX` on that shape of VM. It expects caret `EditCaret.EndOfText`, the same text, the same `selectedNodes`, and empty effects.
4. **Pending queue.** Both facts also expect `syncInfo.pending` to be empty. That reads the one job line "that keypress posts nothing" on the VM, beside the empty effects Outputs names.
5. **Helpers.** The new tests use these helpers.
   - `requireOk`, `modelFor`, `editingEdgeRow`, and `assertStaysEditingAt` in `tests/Server.Tests/BrowserResidencyClientTests.fs`
   - `Node.Create` in `src/Shared/Model.fs`
   - `Graph.create` and `Graph.addDetachedNode` in `src/Shared/GraphBuild.fs`
   - `Graph.replace` in `src/Shared/GraphOps.fs`
   - `ViewModel.buildSiteMapFrom`, `ViewModel.getVisibleRowInstanceIds`, and `ViewModel.singleSelection` in `src/Shared/ViewModel.fs`

## 5. Miss

1. No findings.

## 6. Found elsewhere

1. **Overview row for this Project.** Accepted. This review applies the fix in the same commit as the Status change.
   - **Problem.** `plan/index.md` sets Can start? to yes for [02 — Survive a server crash](../02-survive-server-crash/02-survive-server-crash-ticket.md). That ticket's Blockers line names [01 — Accept Notices](../01-accept-notices/01-accept-notices-ticket.md). Status on 01 — Accept Notices is `coded`.
   - **Fix.** Arch section 3 starts with 01 — Accept Notices. That Status is `coded`, so it is the first ticket that is not `done` and not `cancelled`. Blockers: none, so Can start? is yes. The overview row names 01 — Accept Notices.
2. **Shared suite failure.** Rejected as a miss for this ticket.
   - **Problem.** The full suite fails ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs`.
   - **Fix.** Leave that assertion to [31 — Split test crashes on the new line](../31-split-test-crashes-on-the-new-line/31-split-test-crashes-on-the-new-line-ticket.md). This ticket's diff has no Shared file.
