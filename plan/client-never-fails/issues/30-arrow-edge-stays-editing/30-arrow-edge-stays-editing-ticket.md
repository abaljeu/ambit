# 30 — Arrow at the outline's edge stays in edit mode
**Status**: try
One job: A user who edits a row and presses Arrow up on the first visible row stays in edit mode on that row with the caret moved to the start of the cell; Arrow down on the last visible row stays in edit mode with the caret moved to the end of the cell. The text stays the same and that keypress posts nothing. Alan asked for this on 2026-12-12, after [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md), because the one-second typing pause already posts the text. Alan amended it on 2026-12-13 to move the caret to the start or end of the cell instead of leaving it where it was.

Type: coding
Blockers: none

## Inputs

### Working

[x] `UpdateHelpers.moveEditImpl` in `src/Client/UpdateHelpers.fs` moves edit mode to the neighbouring visible row on Arrow up or Arrow down. It first calls `commitTextEdit`, which posts the text and leaves `mode` as `Editing`.
[x] `moveEditImpl` then sets `leftEdit = { committed with mode = Selecting }` and returns `leftEdit, effects` in three cases: the selection has no focused instance, the focused instance is not in the visible rows, or the target index is before the first visible row or past the last visible row.
[x] In those three cases, today the text is posted and `mode` becomes `Selecting`, so the user leaves edit mode.
[x] When `model.selectedNodes` is `None`, `moveEditImpl` already returns `model, []`.
[x] When a neighbouring visible row exists, `moveEditImpl` opens that row in `Editing` with the caret placed by `how`, and selects that row. This move stays as it is.
[x] `EditCaret.Utf16Index 0` places the caret at the start of the cell, and `EditCaret.EndOfText` places it at the end; `src/Client/FocusView.fs` applies both to the editor.
[x] `moveEditImpl` reads the live edit text with `readEditInputValue`, which reads the DOM element `edit-input`. A test that runs under .NET has no DOM.
[x] `UpdateEdit.moveEdit`, `UpdateEdit.moveEditUpAtClientX` and `UpdateEdit.moveEditDownAtClientX` in `src/Client/UpdateEdit.fs` call `moveEditImpl`. `editMoveUp` and `editMoveDown` in `src/Client/Commands.fs` call the last two.
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` holds the 11 — Type while others change facts ``commitTextEdit posts text and stays Editing`` and ``commitTextEdit keeps the field caret through the pause post``, with the helpers `parsedEmptyParent` and `modelFor`. No test calls `moveEditImpl` or `moveEdit` today.

### Reference

[x] [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md), for the one-second typing pause that posts the text while edit mode stays on.
[x] [[plan/context/ticket-sequence.md]]

## Do not load

[ ] Closed: the move to a neighbouring visible row. It keeps posting the text and opening the neighbouring row in edit mode.
[ ] Closed: the one-second typing pause from 11 — Type while others change.
[ ] Closed: `selectRow` and `selectInstance` in `src/Client/UpdateOps.fs`. Alan said on 2026-12-12 that staying in edit mode after selecting another row is correct.
[ ] Closed: `commitIfEditing`, `commitViewRootSelecting` and `moveEditImpl`'s callers in `src/Client/UpdateEdit.fs`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Change `moveEditImpl` so that the three cases that return `leftEdit` today post nothing and keep `mode` as `Editing` with the same text, with `selectedNodes` unchanged and empty effects:
   - Arrow up past the first visible row: the caret becomes `EditCaret.Utf16Index 0`.
   - Arrow down past the last visible row: the caret becomes `EditCaret.EndOfText`.
   - No focused instance, or the focused instance is not in the visible rows: return `model, []`, so the caret stays where it was.
3. [x] Keep the move to a neighbouring visible row unchanged.
4. [x] If a test under .NET cannot call `moveEditImpl` because it reads `edit-input`, separate the choice of the target row from the DOM read inside `src/Client/UpdateHelpers.fs`, so the test can check that choice. Keep the behavior the same.
5. [x] Add the facts named in Outputs.

## Outputs

[x] `src/Client/UpdateHelpers.fs`
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` — add ``Arrow up on the first visible row moves the caret to the start`` and ``Arrow down on the last visible row moves the caret to the end``
[x] ``Arrow up on the first visible row moves the caret to the start`` starts from a model in `Editing` with a caret such as `EditCaret.Utf16Index 2`, focused on the first visible row, calls the arrow-up move, and asserts that `mode` is still `Editing` with the same text and the caret `EditCaret.Utf16Index 0`, that `selectedNodes` is unchanged, and that the returned effects are empty.
[x] ``Arrow down on the last visible row moves the caret to the end`` does the same with the arrow-down move on the last visible row, and asserts the caret `EditCaret.EndOfText`.
[x] ``Arrow up on the first visible row moves the caret to the start`` calls public `UpdateEdit.moveEditUpAtClientX` on a `modelFor` VM in `Editing` on the first visible row, and asserts the returned VM keeps `mode` as `Editing`, the same text, caret `EditCaret.Utf16Index 0`, unchanged `selectedNodes`, and empty effects.
[x] ``Arrow down on the last visible row moves the caret to the end`` calls public `UpdateEdit.moveEditDownAtClientX` on a `modelFor` VM in `Editing` on the last visible row, and asserts the returned VM keeps `mode` as `Editing`, the same text, caret `EditCaret.EndOfText`, unchanged `selectedNodes`, and empty effects.
[x] Each fact fails before the change and passes after it.

## Stop when

[x] Rewrite `30-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the edit changes the move to a neighbouring visible row.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``Arrow up on the first visible row moves the caret to the start``
  - `tests/Server.Tests`: ``Arrow down on the last visible row moves the caret to the end``
  - `tests/Server.Tests`: ``commitTextEdit posts text and stays Editing``
[x] All executed tests pass.
[x] Rewrite `30-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
