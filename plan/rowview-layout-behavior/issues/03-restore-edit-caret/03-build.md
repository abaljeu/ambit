# 03 — Remove the dead caret restore and place the caret after a paste build

Check: pass

## Edits

[x] `patchDOM` in `src/Client/View.fs` has no caret capture, no `savedEditCaret`, no `if false then` restore, and no commented `//if preserveEditCaret then` or `//if false then`.
[x] `caretUtf16AfterKeptPaste` in `src/Shared/Paste.fs` returns the end of a one-line insert from `placeAfterPaste`.
[x] `keptOneLineRequest` in `src/Shared/Paste.fs` builds that insert from the focused node text when the field caret is kept.
[x] `scheduleKeptPasteEnd` in `src/Client/FocusView.fs` schedules that end. It does not read the caret on `model.mode`.
[x] `OneLinePasteMetrics` records the live caret, the pasted length, and the node length so that schedule can use the same end.
[x] `scheduleStoredPasteEnd` schedules the caret stored on a new `Editing` value when the edit value changed.
[x] ``kept-caret paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` covers the stale-empty caret and the unchanged `Editing` reference.

## Check

[x] `dotnet build src/Client/Gambol.Client.fsproj` succeeded. Warnings: 0. Errors: 0.
[x] `scripts/agent-test.sh --filter` for the `EditingCaretPreserve` tests and the named paste tests passed. Passed: 10.
[x] `scripts/agent-test.sh --full` passed. Server tests: 810 passed, 1 skipped, 811 total. Shared tests: 1953 passed, 4 skipped, 1957 total. Failed: 0.
