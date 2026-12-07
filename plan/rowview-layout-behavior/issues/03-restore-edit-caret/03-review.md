# 03 — Remove the dead caret restore and place the caret after a paste

Ticket: [[03-restore-edit-caret-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- **1. Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. `python` is absent on this machine. The measure line for this change is `scheduleStoredPasteEnd` in `src/Client/FocusView.fs`, 6 lines. The limit in `.agents/rules/fsharp-source.md` is 40 lines. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BLANK_BLANK`, or `FILE` line on this ticket's files.
- **2. Bare ids in other files.** The same scan printed `BARE_ID` for `ticket 01` in `plan/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md` and for `Ticket 02` in `plan/rowview-layout-behavior/map.md`. Those lines sit outside this ticket's change.
- **3. Rules.** The diff matches `.agents/rules/fsharp-source.md`, `.agents/rules/core-api.md`, `.agents/rules/writing-markdown.md`, `.agents/rules/refer-by-name.md`, and `.agents/rules/main-agent-behavior.md`.
- **4. Smells.** No findings.

## 2. Spec

- **1. Dead caret restore.** Meets. `patchDOM` in `src/Client/View.fs` has no caret capture, no `savedEditCaret`, no `if false then` restore, and no commented `//if preserveEditCaret then` or `//if false then`.
- **2. One-line paste.** **Partial.** A paste that stores a new `Editing` value leaves the caret at the end of the pasted text. `pasteEditingSingleLine` in `src/Client/UpdatePaste.fs` stores that end through `oneLineCaretUtf16`, then `editingModeAfterPaste` or `editingUnchangedAtCaret`. `shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` is false for that new value, so `placeEditingCaret` in `src/Client/FocusView.fs` writes the stored index and `scheduleStoredPasteEnd` schedules the same index. The kept-caret branch is `elif pasteReset`. There `scheduleStoredPasteEnd` reads the caret on `model.mode`. `shouldPreserveDomCaret` is true when that `Editing` value is the same reference as before the update, and when `staleEmptySameFocus` matches `EditCaret.Utf16Index 0`. The same reference still holds the pre-paste caret. Index 0 is the stale-empty caret. The end of a non-empty paste is stored on a new `Editing` value, and that value makes `shouldPreserveDomCaret` false, so the kept branch reads the pre-paste caret. The ticket asks for the end of the pasted text on that branch. The test belongs in `tests/Shared.Tests/ViewModelTests.fs` under ``kept-caret paste leaves the caret at the end of the pasted text``.
- **3. Poll and sync.** Meets. `shouldPreserveDomCaret` is unchanged, and `patchDOM` has no restore block. A poll or sync that keeps the `Editing` reference leaves the field caret in place. `onPaste` in `src/Client/Controller.fs` is the only writer of `data-amb-paste`, so the paste schedule stays off that path. The tests are ``EditingCaretPreserve true when only sync fields change`` and ``EditingCaretPreserve true when graph changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs`.

## 3. Arch

- No findings.

## 4. Tests

- **1. Full suite.** `scripts/check-test.sh 2796` printed permission denied. The file mode is 644. `bash scripts/check-test.sh 2796` printed `DONE` and `/tmp/ambit-full-suite-20261207-173621.log`. Server tests: 807 passed, 1 skipped, 808 total. Shared tests: 1952 passed, 4 skipped, 1956 total. Failed: 0.
- **2. Server skip.** ``Change.upload structure persistence preserves existing file mtime``.
- **3. Shared skips.** ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``listForPush without git still returns walk``, and ``recover silently drops a stale Replace and freezes the parent's children empty``.
- **4. Outputs.** The ticket has no Outputs section, so it names no test for this change.
- **5. Empty-draft paste.** ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` builds `Editing` with `EditCaret.Utf16Index pasted.Length`. It expects `shouldPreserveDomCaret` false and `ManageFocus.shouldInvoke` true. That is the path where the edit value changed.
- **6. Poll and sync assertions.** The diff changes the section comment above the `EditingCaretPreserve` tests. The assertions stay. They expect `shouldPreserveDomCaret` true when the `Editing` reference stays.
- **7. Helper `buildFlat`.** `buildFlat` in `tests/Shared.Tests/ViewModelTests.fs` builds the graph. The `EditingCaretPreserve` tests call it.
- **8. Helper `modelWithSel`.** `modelWithSel` in `tests/Shared.Tests/ViewModelTests.fs` builds the model and sets the selection. ``empty draft one-line paste keeps the caret at the end of the pasted text`` and ``EditingCaretPreserve true when stale-empty draft becomes node text`` call it.
- **9. Helper `emptyModel`.** `emptyModel` in `tests/Shared.Tests/VmTestHelpers.fs` builds the model. The sync-field tests call it.
- **10. Helper `emptyModelAt`.** `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` builds the model. `modelWithSel` calls it.
- **11. Helper `ModelBuilder.createNodes`.** `ModelBuilder.createNodes` in `src/Shared/ModelBuilder.fs` builds the nodes. `buildFlat` calls it. `ModelBuilder.requireOk` in the same file reads the `Graph.replace` result.
- **12. Helper `Graph.setText`.** `Graph.setText` in `src/Shared/GraphOps.fs` applies the text change in the empty-draft paste test.
- **13. Helper `retargetEditingSelection`.** `retargetEditingSelection` in `src/Shared/ViewModelRowState.fs` builds the stale-empty model. ``EditingCaretPreserve true when stale-empty draft becomes node text`` calls it.
- **14. Helper `singleSelection`.** `singleSelection` in `src/Shared/ViewModelSelection.fs` sets the selection. ``EditingCaretPreserve true when selection changes but Editing mode ref unchanged`` calls it.

## 5. Miss

- **1. Kept-caret paste.** Partial from **2. One-line paste**. `scheduleStoredPasteEnd` in `placeEditingCaret` (`src/Client/FocusView.fs`) schedules the caret on `model.mode` while `preserveEditCaret` is true. That caret is the pre-paste caret. The test belongs in `tests/Shared.Tests/ViewModelTests.fs` under ``kept-caret paste leaves the caret at the end of the pasted text``.

The next step is another build round.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.

## Fix brief

- `placeEditingCaret`, `scheduleStoredPasteEnd`, `scheduleCaretAfterPaste`, `storedCaretUtf16`, and `pasteEventResetsCaret` in `src/Client/FocusView.fs`
- `pasteEditingSingleLine`, `oneLineCaretUtf16`, `editingModeAfterPaste`, and `editingUnchangedAtCaret` in `src/Client/UpdatePaste.fs`
- `shouldPreserveDomCaret` and `staleEmptySameFocus` in `src/Shared/ViewModel.fs`
- `onPaste` in `src/Client/Controller.fs`
- ``kept-caret paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs`
