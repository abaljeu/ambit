Check: pass

# 01 — Caret after paste

Ticket: [[01-caret-after-paste-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- **1. Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The printed lines are measure lines. Each measured function is within 40 lines. The longest new functions are `selectionAfterSelectPaste` at 20 lines, `finishMarkdownPaste` at 19, `placeOnCreated` at 18, and `placeAfterPaste` at 16. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BLANK_BLANK`, `BARE_ID`, or `FILE` line.
- **2. Parameter group.** **Hard.** `finishMarkdownPaste` in `src/Client/UpdatePaste.fs` takes nine positional arguments: `model`, `currentText`, `cursorPos`, `focusId`, `parentEntry`, `focusIdx`, `topLevelIds`, `pasteOps`, and `effects`. `.agents/rules/fsharp-source.md` says to group related function parameters into a named, reused type. The behavior test belongs in `tests/Shared.Tests/PasteTests.fs` under ``paste that creates several nodes leaves the caret at the end of the last node``.
- **3. Link fallback.** **Judgement.** Duplicated Code in `selectionAfterSelectPaste` in `src/Client/UpdatePaste.fs`. The link branch and the unmatched arm both build a selection on the pasted span with the focus on the first node: `start = selRange.start`, `endd = selRange.start + pastedCount`, `focus = selRange.start`. Source: [[../../context/SMELLS.md]]. The test belongs in `tests/Shared.Tests/PasteTests.fs` under ``select-mode paste focuses the node after the pasted nodes``.
- **4. Other rules.** The diff matches `.agents/rules/core-api.md`, `.agents/rules/writing-markdown.md`, `.agents/rules/refer-by-name.md`, and `.agents/rules/main-agent-behavior.md`.

## 2. Spec

- **1. One plain line.** Meets. `pasteEditingSingleLine` in `src/Client/UpdatePaste.fs` stores the caret from `oneLineCaretUtf16`, which calls `placeAfterPaste` in `src/Shared/Paste.fs` with `PasteAfterRequest.OneLine`. The caret is the insert index plus the pasted length, clamped to the node text. `staleEmptySameFocus` in `src/Shared/ViewModel.fs` keeps the live caret when that stored caret is index 0. A paste that stores the end index leaves `EditingCaretPreserve.shouldPreserveDomCaret` false. `placeEditingCaret` in `src/Client/FocusView.fs` writes that index, and `scheduleCaretAfterPaste` writes it again after the paste event. `onPaste` in `src/Client/Controller.fs` sets `data-amb-paste` for that paint. The tests are ``plain one-line paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/PasteTests.fs` and ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs`.
- **2. Several nodes.** Meets. `pasteEditingMultiline` and `finishMarkdownPaste` in `src/Client/UpdatePaste.fs` call `placeOnCreated` when the paste creates more than one node. `placeOnCreated` calls `placeAfterPaste` with `PasteAfterRequest.CreatedTexts`. Edit mode stays on the last created node, and the caret is the end of that node's text. `revealCreatedNode` opens each collapsed ancestor so that node has a row. A markdown paste of one node keeps the earlier placement. The test is ``paste that creates several nodes leaves the caret at the end of the last node`` in `tests/Shared.Tests/PasteTests.fs`.
- **3. Select mode.** Meets. `selectionAfterSelectPaste` in `src/Client/UpdatePaste.fs` calls `placeAfterPaste` with `PasteAfterRequest.Select`. The selection is the one node after the pasted nodes, and the focus is that node. When the pasted nodes already end the parent, the selection is the last pasted node. Link paste keeps the pasted span and the focus on its first node. The test is ``select-mode paste focuses the node after the pasted nodes`` in `tests/Shared.Tests/PasteTests.fs`.
- **4. Placement types.** **Unnamed.** `PasteAfterRequest` and `PasteAfter` are new public types in `src/Shared/Paste.fs`, read by `placeAfterPaste`. The ticket names the placement and leaves these type names unstated. The tests belong in `tests/Shared.Tests/PasteTests.fs`.

## 3. Arch

- **1. Story paths.** The project folder holds [RowView plan](../../plan.md). The pointer paths `spec.md` and `arch.md` have no file, so this review scores the ticket stories. The changed functions stay on the ticket paths: `placeAfterPaste` in `src/Shared/Paste.fs`, `pasteNodes` in `src/Client/UpdatePaste.fs`, `onPaste` in `src/Client/Controller.fs`, `placeEditingCaret` in `src/Client/FocusView.fs`, and `staleEmptySameFocus` in `src/Shared/ViewModel.fs`. The tests belong in `tests/Shared.Tests/PasteTests.fs` and `tests/Shared.Tests/ViewModelTests.fs`.

## 4. Tests

- **1. Full suite.** The shell reports permission denied for `scripts/check-test.sh` because the file mode is 644. `bash scripts/check-test.sh 2504` printed `DONE` and `/tmp/ambit-full-suite-20261206-193804.log`. Server tests: 807 passed, 1 skipped, 808 total. Shared tests: 1952 passed, 4 skipped, 1956 total. Failed: 0. The server skip is ``Change.upload structure persistence preserves existing file mtime``.
- **2. One plain line.** ``plain one-line paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/PasteTests.fs` calls `placeAfterPaste` with `PasteAfterRequest.OneLine` for caret 6 and `"there"` inside `"hello world"`. It expects index 11, with the suffix after the caret.
- **3. Several nodes.** ``paste that creates several nodes leaves the caret at the end of the last node`` in `tests/Shared.Tests/PasteTests.fs` calls `placeAfterPaste` with `PasteAfterRequest.CreatedTexts` of `"alpha"`, `"beta"`, and `"gamma"`. It expects index 2 and a caret of 5.
- **4. Select mode.** ``select-mode paste focuses the node after the pasted nodes`` in `tests/Shared.Tests/PasteTests.fs` calls `placeAfterPaste` with `Select(1, 2, 5)` and expects the node at index 3. It calls `Select(1, 2, 3)` and expects the last pasted node at index 2.
- **5. Empty draft.** ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` calls `EditingCaretPreserve.shouldPreserveDomCaret` and `ManageFocus.shouldInvoke`. The stored caret is the end of `"hello"`. `shouldPreserveDomCaret` is false. `shouldInvoke` is true.
- **6. Helper `modelWithSel`.** `modelWithSel` in `tests/Shared.Tests/ViewModelTests.fs` builds the model and sets the selection. ``empty draft one-line paste keeps the caret at the end of the pasted text`` calls it.
- **7. Helper `buildFlat`.** `buildFlat` in `tests/Shared.Tests/ViewModelTests.fs` builds the graph for that model. The same test calls it.
- **8. Helper `emptyModelAt`.** `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` builds the model. `modelWithSel` calls it.
- **9. Helper `ModelBuilder.createNodes`.** `ModelBuilder.createNodes` in `src/Shared/ModelBuilder.fs` builds the nodes. `buildFlat` calls it. `ModelBuilder.requireOk` in the same file reads the `Graph.replace` result.
- **10. Helper `Graph.setText`.** `Graph.setText` in `src/Shared/GraphOps.fs` applies the text change in the empty-draft test.
- **11. PasteTests helpers.** The three tests in `tests/Shared.Tests/PasteTests.fs` call `placeAfterPaste` in `src/Shared/Paste.fs`. They call no model, operation, or selection helper.

## 5. Miss

- No findings.

The next step is the refactor round. That round fixes the Hard finding in `finishMarkdownPaste`. The fix keeps the behavior the same.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **1. Saved caret restore.** **Accepted.** **Problem.** `patchDOM` in `src/Client/View.fs` gates the saved edit-caret restore with `if false then`. The restore body is unreachable. A test of that restore belongs in `tests/Shared.Tests/ViewModelTests.fs` beside the `EditingCaretPreserve` tests. **Fix.** Remove the dead branch, or restore the saved caret when the edit caret should be preserved.
