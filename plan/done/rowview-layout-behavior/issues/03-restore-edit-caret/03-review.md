Check: pass

# 03 — Remove the dead caret restore and place the caret after a paste

Ticket: [[03-restore-edit-caret-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- **1. Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The measure line for this change is `scheduleStoredPasteEnd` in `src/Client/FocusView.fs` at 6 lines, under the 40-line limit in `.agents/rules/fsharp-source.md`. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BLANK_BLANK`, or `FILE` line on this ticket's files. The two `BARE_ID` lines are outside this ticket. Section 6 records them.
- **2. Stored-end wrapper.** **Judgement.** Middle Man in `scheduleStoredPasteEnd` in `src/Client/FocusView.fs`. `placeEditingCaret` is already in the `Editing` arm, and that arm already holds `caret`. The wrapper matches `model.mode` again and calls `scheduleCaretAfterPaste (storedCaretUtf16 root caret)`. Source: [[../../context/SMELLS.md]].
- **3. Paste-end match.** **Judgement.** Duplicated Code in ``empty draft one-line paste keeps the caret at the end of the pasted text`` and ``one-line paste of a repeated span leaves the caret at the end of that span`` in `tests/Shared.Tests/ViewModelTests.fs`. Both unwrap `placeAfterPaste` with `PasteAfter.EditFocus (EditCaret.Utf16Index index)` and `| _ -> -1`. Same source.
- **4. Other rules.** The ticket diff matches `.agents/rules/fsharp-source.md`, `.agents/rules/core-api.md`, `.agents/rules/writing-markdown.md`, `.agents/rules/refer-by-name.md`, and `.agents/rules/main-agent-behavior.md`.

## 2. Spec

- **1. Dead caret restore.** Meets. `patchDOM` in `src/Client/View.fs` captures scroll, applies the row mutations, calls `fillMountedBlankEdit`, and calls `manageFocus` when `ManageFocus.shouldInvoke` is true. The caret capture, `savedEditCaret`, the `if false` restore, and the commented `//if preserveEditCaret then` and `//if false then` lines are gone.
- **2. One-line paste.** Meets. `pasteEditingSingleLine` in `src/Client/UpdatePaste.fs` reads the end from `oneLineCaretUtf16`, which reads `placeAfterPaste` with `PasteAfterRequest.OneLine`. `editingModeAfterPaste` and `editingUnchangedAtCaret` each store a new `Editing` value at that end. `shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` is false for that new value, so `placeEditingCaret` in `src/Client/FocusView.fs` writes the stored index, and `scheduleStoredPasteEnd` schedules the same index after the paste event. The arm that scheduled `getContentEditableCaretOffset` on the kept-caret paste path is gone. ``one-line paste of a repeated span leaves the caret at the end of that span`` in `tests/Shared.Tests/ViewModelTests.fs` covers `"abcd"` with `"ab"` at index 2. `placeAfterPaste` returns 4. The model stores that index, and `shouldPreserveDomCaret` is false.
- **3. Poll and sync.** Meets. A poll or sync keeps the same `Editing` value. `shouldPreserveDomCaret` stays true. `ManageFocus.shouldInvoke` stays false, so `patchDOM` leaves the caret. `onPaste` in `src/Client/Controller.fs` is the only writer of `data-amb-paste`. The tests are ``EditingCaretPreserve true when only sync fields change`` and ``EditingCaretPreserve true when graph changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs`, and ``ManageFocus false when only sync fields change while Editing`` and ``ManageFocus false when graph changes but mode and focus site unchanged`` in the same file.

## 3. Arch

- No findings.

## 4. Tests

- **1. Full suite.** The shell reports permission denied for `scripts/check-test.sh` because the file mode is 644. `bash scripts/check-test.sh 2824` printed `DONE` and `/tmp/ambit-full-suite-20261208-024346.log`. Server tests: 810 passed, 1 skipped, 811 total. Shared tests: 1953 passed, 4 skipped, 1957 total. Failed: 0.
- **2. Server skip.** ``Change.upload structure persistence preserves existing file mtime``.
- **3. Shared skips.** ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``listForPush without git still returns walk``, and ``recover silently drops a stale Replace and freezes the parent's children empty``.
- **4. Outputs.** The ticket has no Outputs section, so it names no test.
- **5. Repeated span.** ``one-line paste of a repeated span leaves the caret at the end of that span`` in `tests/Shared.Tests/ViewModelTests.fs` calls `placeAfterPaste` with `PasteAfterRequest.OneLine(2, 2, 6)`. It expects index 4. It stores that index on a new `Editing` value and expects `shouldPreserveDomCaret` false.
- **6. Empty draft.** ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` calls `placeAfterPaste` with `PasteAfterRequest.OneLine(0, 5, 5)`. It expects index 5. It expects `shouldPreserveDomCaret` false and `ManageFocus.shouldInvoke` true.
- **7. Helper `buildFlat`.** `buildFlat` in `tests/Shared.Tests/ViewModelTests.fs` builds the graph. Both paste tests call it.
- **8. Helper `modelWithSel`.** `modelWithSel` in `tests/Shared.Tests/ViewModelTests.fs` builds the model and sets the selection. Both paste tests call it.
- **9. Helper `emptyModelAt`.** `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` builds the model. `modelWithSel` calls it.
- **10. Helper `ModelBuilder.createNodes`.** `ModelBuilder.createNodes` in `src/Shared/ModelBuilder.fs` builds the nodes. `buildFlat` calls it.
- **11. Helper `ModelBuilder.requireOk`.** `ModelBuilder.requireOk` in `src/Shared/ModelBuilder.fs` reads the `Graph.replace` and `Graph.setText` results. `buildFlat` and both paste tests call it.
- **12. Helper `Graph.replace`.** `Graph.replace` in `src/Shared/GraphOps.fs` links the container and the nodes. `buildFlat` calls it.
- **13. Helper `Graph.setText`.** `Graph.setText` in `src/Shared/GraphOps.fs` applies the text change. Both paste tests call it.

## 5. Miss

- No findings.

The next step is the refactor round. That round has no Hard finding in this ticket. The Judgement items wait for the user.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **1. Bare id in the map.** **Accepted.** **Problem.** `plan/rowview-layout-behavior/map.md` says `Ticket 02 checks that split first.` `.agents/rules/refer-by-name.md` requires the name with the number. **Fix.** Write the name [02 — Verify the View split](plan/done/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md) in that line.
- **2. Bare id in the split ticket.** **Accepted.** **Problem.** `plan/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md` says `paste behavior, which ticket 01 covers.` **Fix.** Write the name [01 — Caret after paste](plan/done/rowview-layout-behavior/issues/01-caret-after-paste/01-caret-after-paste-ticket.md) in that line.
