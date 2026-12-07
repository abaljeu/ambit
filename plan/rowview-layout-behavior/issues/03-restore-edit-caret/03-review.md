# 03 — Remove the dead caret restore and place the caret after a paste

Ticket: [[03-restore-edit-caret-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- **1. Scan.** `python` is absent. `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The measure lines for this change are under the 40-line limit in `.agents/rules/fsharp-source.md`. The longest new function is `insertionEnd` in `src/Shared/Paste.fs` at 17 lines. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BLANK_BLANK`, or `FILE` line on this ticket's files.
- **2. Duplicate caret match.** **Judgement.** Duplicated Code in `caretUtf16AfterKeptPaste` in `src/Shared/Paste.fs`. The `Editing` arm and the following arm both return `index` for `PasteAfter.EditFocus (EditCaret.Utf16Index index)`. Source: [[../../context/SMELLS.md]].
- **3. Paste metrics clump.** **Judgement.** Data Clumps in `publishOneLine` in `OneLinePasteMetrics` in `src/Client/UpdateHelpers.fs`. The caret, the pasted length, and the node length travel as three attributes, `data-amb-paste-caret`, `data-amb-paste-len`, and `data-amb-paste-node`. `PasteAfterRequest.OneLine` in `src/Shared/Paste.fs` is already that triple. Source: plan/context/SMELLS.md.
- **4. Other rules.** The diff matches `.agents/rules/fsharp-source.md`, `.agents/rules/core-api.md`, `.agents/rules/writing-markdown.md`, `.agents/rules/refer-by-name.md`, and `.agents/rules/main-agent-behavior.md`.

## 2. Spec

- **1. Dead caret restore.** Meets. `patchDOM` in `src/Client/View.fs` captures scroll, applies the row mutations, calls `fillMountedBlankEdit`, and calls `manageFocus` when `ManageFocus.shouldInvoke` is true. The caret capture, `savedEditCaret`, the `if false` restore, and the commented `//if preserveEditCaret then` and `//if false then` lines are gone. The doc comment on `EditingCaretPreserve` in `src/Shared/ViewModel.fs` describes a kept field caret and the end of an insert. It leaves out a saved offset.
- **2. One-line paste.** **Partial.** A paste that stores a new `Editing` value leaves the caret at the end of the pasted text. `pasteEditingSingleLine` in `src/Client/UpdatePaste.fs` stores that end through `oneLineCaretUtf16` and `rememberOneLine`, then `editingModeAfterPaste` or `editingUnchangedAtCaret`. `shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` is false for that new value, so `placeEditingCaret` in `src/Client/FocusView.fs` writes the stored index and `scheduleStoredPasteEnd` schedules the same index. The kept branch is `elif pasteReset`. `scheduleKeptPasteEnd` reads `OneLinePasteMetrics.tryOneLineRequest` first. `rememberOneLine` writes those metrics on the same branch that replaces `mode`, so the metrics are empty when `shouldPreserveDomCaret` is true. The branch then calls `keptOneLineRequest` in `src/Shared/Paste.fs`. `insertionEnd` returns the leftmost index whose suffix match explains the length growth. `"abcd"` with `"ab"` inserted at index 2 becomes `"ababcd"`. That text is also an insert of `"ab"` at index 0. `insertionEnd` returns 2. The end of the paste at index 2 is 4. ``kept-caret paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` covers `""` plus `"hello"`, and `"ab"` plus `"XY"` at index 1. Each of those has one explanation. The missing test is ``kept-caret paste of a repeated span leaves the caret at the end of that span`` in the same file.
- **3. Poll and sync.** Meets. `shouldPreserveDomCaret` still returns true for the same `Editing` reference and for the stale-empty draft. `patchDOM` has no restore block. `onPaste` in `src/Client/Controller.fs` is the only writer of `data-amb-paste`, so a poll or sync leaves the paste schedule off. The tests are ``EditingCaretPreserve true when only sync fields change`` and ``EditingCaretPreserve true when graph changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs`.

## 3. Arch

- No findings.

## 4. Tests

- **1. Full suite.** `scripts/check-test.sh 2559` printed permission denied. The file mode is 644. `bash scripts/check-test.sh 2559` printed `DONE` and `/tmp/ambit-full-suite-20261207-183300.log`. Server tests: 810 passed, 1 skipped, 811 total. Shared tests: 1953 passed, 4 skipped, 1957 total. Failed: 0.
- **2. Server skip.** ``Change.upload structure persistence preserves existing file mtime``.
- **3. Shared skips.** ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``listForPush without git still returns walk``, and ``recover silently drops a stale Replace and freezes the parent's children empty``.
- **4. Outputs.** The ticket has no Outputs section, so it names no test.
- **5. Kept-caret paste.** ``kept-caret paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` builds a stale-empty `Editing` value at caret 0 and a same-reference `Editing` value whose node text grew. It expects `shouldPreserveDomCaret` true and `caretUtf16AfterKeptPaste` at the end of the inserted text. It calls `keptOneLineRequest`. It does not call `pasteNodes` or `placeEditingCaret`.
- **6. Empty-draft paste.** ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` builds `Editing` with `EditCaret.Utf16Index pasted.Length`. It expects `shouldPreserveDomCaret` false and `ManageFocus.shouldInvoke` true.
- **7. Helper `buildFlat`.** `buildFlat` in `tests/Shared.Tests/ViewModelTests.fs` builds the graph. The kept-caret test calls it.
- **8. Helper `modelWithSel`.** `modelWithSel` in `tests/Shared.Tests/ViewModelTests.fs` builds the model and sets the selection. The kept-caret test calls it.
- **9. Helper `emptyModelAt`.** `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs` builds the model. `modelWithSel` calls it.
- **10. Helper `ModelBuilder.createNodes`.** `ModelBuilder.createNodes` in `src/Shared/ModelBuilder.fs` builds the nodes. `buildFlat` calls it.
- **11. Helper `ModelBuilder.requireOk`.** `ModelBuilder.requireOk` in `src/Shared/ModelBuilder.fs` reads the `Graph.replace` and `Graph.setText` results. `buildFlat` and the kept-caret test call it.
- **12. Helper `Graph.replace`.** `Graph.replace` in `src/Shared/GraphOps.fs` links the container and the nodes. `buildFlat` calls it.
- **13. Helper `Graph.setText`.** `Graph.setText` in `src/Shared/GraphOps.fs` applies the text change. The kept-caret test calls it.
- **14. Helper `focusedNodeId`.** `focusedNodeId` in `src/Shared/ViewModelSelection.fs` reads the focused node. The kept-caret test calls it.

## 5. Miss

- **1. Kept-caret paste.** Partial from **2. One-line paste**. `insertionEnd` in `src/Shared/Paste.fs` returns the leftmost suffix match. `keptOneLineRequest` in the same file sends that index to `scheduleKeptPasteEnd` in `src/Client/FocusView.fs` when the paste metrics are empty. A repeated span can place the caret before the end of the pasted text. The test belongs in `tests/Shared.Tests/ViewModelTests.fs` under ``kept-caret paste of a repeated span leaves the caret at the end of that span``.

The next step is another build round.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **1. Bare id in the map.** **Accepted.** **Problem.** `plan/rowview-layout-behavior/map.md` says `Ticket 02 checks that split first.` `.agents/rules/refer-by-name.md` requires the name with the number. **Fix.** Write the name [02 — Verify the View split](plan/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md) in that line.
- **2. Bare id in the split ticket.** **Accepted.** **Problem.** `plan/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md` says `paste behavior, which ticket 01 covers.` **Fix.** Write the name [01 — Caret after paste](plan/rowview-layout-behavior/issues/01-caret-after-paste/01-caret-after-paste-ticket.md) in that line.

## Fix brief

- `insertionEnd`, `keptOneLineRequest`, `focusedNodeText`, and `caretUtf16AfterKeptPaste` in `src/Shared/Paste.fs`
- `scheduleKeptPasteEnd` and `placeEditingCaret` in `src/Client/FocusView.fs`
- `publishOneLine`, `clearOneLine`, and `tryOneLineRequest` in `OneLinePasteMetrics` in `src/Client/UpdateHelpers.fs`
- `rememberOneLine`, `oneLineCaretUtf16`, and `pasteEditingSingleLine` in `src/Client/UpdatePaste.fs`
- ``kept-caret paste leaves the caret at the end of the pasted text`` and ``kept-caret paste of a repeated span leaves the caret at the end of that span`` in `tests/Shared.Tests/ViewModelTests.fs`
- `buildFlat` and `modelWithSel` in `tests/Shared.Tests/ViewModelTests.fs`
- `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs`
- `Graph.setText` in `src/Shared/GraphOps.fs`
