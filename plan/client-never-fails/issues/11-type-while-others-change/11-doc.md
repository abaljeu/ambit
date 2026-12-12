Check: pass

# 11 — Type while others change

## 1. Current

[[../../../../doc/current/browser.md]]

[x] Edit pause: each key calls `armEditPause` with delay 1000. `postTextOnEditPause` calls `commitTextEdit`. `mode` stays `Editing`.
[x] Row select during an edit: a click starts `Editing` on the clicked row. `selectRow` and `selectInstance` leave `mode` as `Editing`.

[[../../../../doc/current/view.md]]

[x] Caret: a pause post with the same focus and the same `EditCaret` keeps the field caret.
[x] `Layout.applyRowPatches` leaves `#edit-input` text when that text is already the live text.

## 2. User

[[../../../../doc/user/reference/commands/editing.md]]

[x] While you edit a row, a one-second pause in typing saves the edit.
[x] Edit Mode stays on.
[x] The caret stays where you were typing.
[x] Selecting another row during an edit keeps Edit Mode.

## 3. Found elsewhere

[[11-review.md]]

[x] Select during an edit has Fix None. The user line is in section 2.
[x] The timer cell and the length of `Layout.applyRowPatches` are in [11 — Refactor](11-refactor.md).

## 4. Stage

[x] Stage is doc in [CONTEXT.md](CONTEXT.md).
[x] Status stays `doc` until Alan tries the program.
[x] [Projects overview](../../../index.md) keeps [11 — Type while others change](11-type-while-others-change-ticket.md) as the next ticket.
