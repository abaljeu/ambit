# 03 — Remove the dead caret restore and place the caret after a paste build

Check: pass

## Edits

[x] `patchDOM` in `src/Client/View.fs` has no caret capture, no `savedEditCaret`, and no restore.
[x] `oneLineCaretUtf16` in `src/Client/UpdatePaste.fs` takes the paste insertion index, the pasted length, and the node length, and reads the end from `placeAfterPaste`.
[x] `pasteEditingSingleLine` stores a new `Editing` value through `editingModeAfterPaste` or `editingUnchangedAtCaret`. The caret is `EditCaret.Utf16Index` of that end.
[x] `placeEditingCaret` in `src/Client/FocusView.fs` places the caret from that new `Editing` value. `scheduleStoredPasteEnd` schedules the same caret after the paste event.
[x] A poll or sync keeps the same `Editing` value. `shouldPreserveDomCaret` stays true, and `placeEditingCaret` leaves the live caret.
[x] ``one-line paste of a repeated span leaves the caret at the end of that span`` in `tests/Shared.Tests/ViewModelTests.fs` covers `"abcd"` with `"ab"` pasted at index 2. The caret is 4.
[x] ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` covers an empty stored draft. The caret is the pasted length.
[x] ``EditingCaretPreserve true when only sync fields change`` and ``EditingCaretPreserve true when graph changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs` keep the caret.

## Check

[x] `dotnet build src/Client/Gambol.Client.fsproj` succeeded. Warnings: 0. Errors: 0.
[x] `scripts/agent-test.sh --filter` for the `EditingCaretPreserve` tests and the one-line paste tests passed. Passed: 10.
[x] `scripts/agent-test.sh --full` passed. Server tests: 810 passed, 1 skipped, 811 total. Shared tests: 1953 passed, 4 skipped, 1957 total. Failed: 0.
