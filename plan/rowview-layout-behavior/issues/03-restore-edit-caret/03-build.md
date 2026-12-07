# 03 — Remove the dead caret restore and place the caret after a paste build

Check: pass

## Edits

[x] `patchDOM` in `src/Client/View.fs` has no caret capture, no `savedEditCaret`, no `if false then` restore, and no commented `//if preserveEditCaret then` or `//if false then`.
[x] `scheduleStoredPasteEnd` in `src/Client/FocusView.fs` schedules the caret the paste stored, which is the end of the pasted text.
[x] `placeEditingCaret` calls that schedule when the paste event resets the caret, including when the live caret is kept.
[x] The `EditingCaretPreserve` comment in `src/Shared/ViewModel.fs` states that the field caret stays through the paint, and that a paste stores the end on a new `Editing` value.
[x] The section comment in `tests/Shared.Tests/ViewModelTests.fs` names the poll and sync case.

## Check

[x] `dotnet build src/Client/Gambol.Client.fsproj` succeeded. Warnings: 0. Errors: 0.
[x] `scripts/agent-test.sh --filter` for the `EditingCaretPreserve` tests and the named paste tests passed. Passed: 11.
[x] `scripts/agent-test.sh --full` passed. Server tests: 807 passed, 1 skipped, 808 total. Shared tests: 1952 passed, 4 skipped, 1956 total. Failed: 0.
