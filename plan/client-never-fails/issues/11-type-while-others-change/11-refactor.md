# 11 — Type while others change

Check: pass

Ticket: [11 — Type while others change](11-type-while-others-change-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

Review: [11 — Review](11-review.md)

`RowView.Behavior.onEditKeyDown` calls `AutoDownloadTimer.armEditPause` with delay 1000. `armEditPause` calls `armOrRearm`. The timeout id is the `ref` `editPauseTimerId` in `AutoDownloadTimer`. When the timer fires, `UpdateHelpers.postTextOnEditPause` calls `commitTextEdit`. `mode` stays `Editing`. `Layout.applyRowPatches` leaves `#edit-input` text in place when that text is already the live text. `Layout.ensureFileIndicator` is its own function, so `applyRowPatches` is within 40 lines.

These callers set `mode` to `Selecting` after `commitTextEdit`:

- `commitIfEditing`
- `commitViewRootSelecting`, when the view root is edited and there is no split
- `moveEditImpl`, when the caret cannot move to another row

Alan decides that Judgement. Selecting another row during an edit stays in edit mode.

## Stage

[x] Stage is refactor in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. Timer cell

[x] `editPauseTimerId` in `src/Client/AutoDownloadTimer.fs` is lines 5–6 (2 lines). The binding is a `ref`.
[x] `AutoDownloadTimer.armEditPause` is lines 27–32 (6 lines). It passes that ref to `armOrRearm`.
[x] `armOrRearm` is lines 9–25 (17 lines). It clears the previous id, stores the new id, and clears the id when the callback fires.
[x] `RowView.Behavior.onEditKeyDown` is lines 380–397 (18 lines). It calls `armEditPause` with `editPauseDelayMs` 1000.
[x] `src/Client/RowView.fs` is 521 lines. `src/Client/AutoDownloadTimer.fs` is 32 lines.

## 2. Row patch length

[x] `Layout.ensureFileIndicator` in `src/Client/RowView.fs` is lines 88–103 (16 lines).
[x] `Layout.applyRowPatches` is lines 105–135 (31 lines). The measure span through the blank line is lines 105–136 (32 lines).

## 3. Same post

[x] A one-second pause posts the edit. Edit mode stays on.
[x] The `SetText` arm skips a write when `#edit-input` text is already the live text.
[x] `selectRow` and `selectInstance` keep `Editing`.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
[x] The measure list is `editPauseTimerId` 2 lines, `armEditPause` 6 lines, `ensureFileIndicator` 16 lines, `internal` 10 lines, `editPauseDelayMs` 2 lines, `withPostedEditing` 5 lines, `postTextOnEditPause` 13 lines, `commitViewRootSelecting` 9 lines, and `sameCaretSameFocus` 6 lines.
[x] Each of those bindings is within 40 lines. No added source line exceeds 100 characters.
[x] The scanner reads `let internal` as the name `internal`, so the printed span is `Layout.computeDepth` in `src/Client/RowView.fs` (lines 18–27, 10 lines).

## 5. Tests

[x] `scripts/agent-test.sh --filter` for `FullyQualifiedName~commitTextEdit` in `tests/Server.Tests` passed 2, failed 0.
[x] The same script for `FullyQualifiedName~EditingCaretPreserve|FullyQualifiedName~one-line paste` in `tests/Shared.Tests` passed 10, failed 0.
[x] The filter covers these tests:
    - ``commitTextEdit posts text and stays Editing``
    - ``commitTextEdit keeps the field caret through the pause post``
[x] The full suite stayed unrun.

## 6. Overview

[x] [Projects overview](../../../index.md) keeps this ticket as the next ticket. That row stays at the top.
