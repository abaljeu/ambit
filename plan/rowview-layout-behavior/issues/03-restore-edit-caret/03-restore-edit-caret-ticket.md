# 03 — Remove the dead caret restore and place the caret after a paste
**Status**:
The worker sets the status when it starts.
One job: Delete the switched-off edit-caret capture and restore in `View.patchDOM`, and make a paste always leave the caret at the end of the pasted text, even when the live caret is being kept. Putting the caret back at the same saved position is not always right, so no step restores a saved position. Write the ticket per [[plan/context/ticket-rules.md]].

## Stories

- As a developer, I read `patchDOM`, and it has no caret capture, no `if false then` restore, and no commented-out conditions around it.
- As a user typing in a row, I paste one line, and the caret ends at the end of the pasted text, whether or not the edit mode changed with the paste.
- As a user typing in a row, a poll or sync update lands, and nothing moves my caret.

Type: bug fix
Blockers: none

## Inputs

### Working

[ ] `src/Client/View.fs`, `patchDOM`: the `preserveEditCaret` and `savedEditCaret` capture near the start, the `if false then` restore near the end, and the commented `//if preserveEditCaret then` and `//if false then` lines. Nothing else reads `savedEditCaret`, and the `preserveEditCaret` there only feeds that capture.
[ ] `src/Client/FocusView.fs`, `placeEditingCaret`: when the live caret is kept and the paste event resets the caret, it schedules the live offset, which is the same-position answer. A paste should schedule the end of the pasted text instead.
[ ] Where a paste records the end of the pasted text, so `placeEditingCaret` can use it on the kept-caret path.
[ ] `src/Shared/ViewModel.fs`, `EditingCaretPreserve.shouldPreserveDomCaret`, and its tests in `tests/Shared.Tests/ViewModelTests.fs`. `FocusView` still uses it. Its doc comment mentions restoring a saved offset, and that wording goes.

## Do not load

[ ] Closed: moving the caret code or `fillMountedBlankEdit` out of `View.fs` into `FocusView`. That is separate work.
[ ] Closed: the layout-versus-behavior steps in `plan/rowview-layout-behavior/plan.md`.
