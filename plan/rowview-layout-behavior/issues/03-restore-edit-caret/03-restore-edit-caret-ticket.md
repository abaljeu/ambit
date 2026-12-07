# 03 — Restore the edit caret after a patch
**Status**:
The worker sets the status when it starts.
One job: Turn the edit-caret restore at the end of `View.patchDOM` back on, so that a patch keeps the caret where the user is typing. Do this without snapping the caret to the start when the selection was outside the edit box. Write the ticket per [[plan/context/ticket-rules.md]].

## Stories

- As a user typing in a row, a poll or sync update lands, and my caret stays where it was.
- As a user typing in a row, the patch rebuilds the edit box, and my caret comes back to the same place in the text.
- As a user whose focus is outside the edit box, for example in the command dock, a patch lands, and my selection stays where it is and is not pulled into the edit box.
- As a user with a word highlighted in the edit box, a patch lands, and the highlight is not collapsed to its start.

Type: bug fix
Blockers: none

## Inputs

### Working

[ ] `src/Client/View.fs`, `patchDOM`: the restore is turned off by a hard-coded `if false then`, which replaced `if preserveEditCaret then`. The capture near the start of the function and the restore near the end are the code to change.
[ ] The capture reads the caret offset in `#edit-input` with `getContentEditableCaretOffset`, which returns 0 when the selection is outside the box. That 0 is the risk: the restore would move the selection into the box at the start.
[ ] The capture keeps only one position, so a highlighted range would collapse.
[ ] `src/Client/JsInterop.fs`: `getContentEditableCaretOffset` and `setEditorCaret`. `setEditorCaret` falls back to the end of the text when the offset is past the end.
[ ] `src/Client/FocusView.fs`, `placeEditingCaret`: on the preserve path it does not set the caret. The restore must not fight its scheduled caret after a paste reset.
[ ] `src/Shared/ViewModel.fs`, `EditingCaretPreserve.shouldPreserveDomCaret`, and its tests in `tests/Shared.Tests/ViewModelTests.fs`. They decide when the live caret is kept, and they stay as they are.
[ ] The empty-draft fill: `fillMountedBlankEdit` writes text into a blank box after the capture, so an offset of 0 from the empty box must not put the caret at the start of the filled text.

## Do not load

[ ] Closed: moving the caret code or `fillMountedBlankEdit` out of `View.fs` into `FocusView`. That is separate work.
[ ] Closed: paste behavior, which ticket 01 covers.
[ ] Closed: the layout-versus-behavior steps in `plan/rowview-layout-behavior/plan.md`.
