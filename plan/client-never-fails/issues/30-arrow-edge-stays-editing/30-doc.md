Check: pass

# 30 — Arrow at the outline's edge stays in edit mode

## 1. Current

[[../../../../doc/current/browser.md]]

[x] Outline edge: `UpdateHelpers.chooseMoveEditRow` picks `MoveEditChoice` before any read of `edit-input`.
[x] Arrow up past the first visible row is `MoveEditChoice.Edge` with `EditCaret.Utf16Index 0`.
[x] Arrow down past the last visible row is `MoveEditChoice.Edge` with `EditCaret.EndOfText`.
[x] `UpdateHelpers.caretAtOutlineEdge` keeps `mode` as `Editing`, keeps that text, sets that caret, and returns an empty effect list.
[x] A selection with no focused instance, or a focused instance outside the visible rows, is `MoveEditChoice.Unmoved`. `UpdateHelpers.moveEditImpl` returns that model and an empty effect list.
[x] A neighbouring visible row goes through `UpdateHelpers.commitThenMoveEdit`.
[x] `UpdateEdit.moveEditUpAtClientX` and `UpdateEdit.moveEditDownAtClientX` call `moveEditImpl`.

[[../../../../doc/current/view.md]]

[x] An outline-edge arrow stores a new `EditCaret` on the same `Editing` text. `FocusView.placeEditingCaret` writes that caret.

## 2. User

[[../../../../doc/user/reference/commands/cursor.md]]

[x] On the top row, Arrow up keeps Edit Mode and moves the cursor to the start of the cell.
[x] On the bottom row, Arrow down keeps Edit Mode and moves the cursor to the end of the cell.

## 3. Found elsewhere

[[../../../index.md]]

[x] The accepted Fix is already on that page. Next ticket: 01 — Accept Notices. Can start? is yes.
[x] The shared-suite item stays with 31 — Split test crashes on the new line.

## 4. Stage

[x] Stage is try in [CONTEXT.md](CONTEXT.md).
[x] Status is `try`.
