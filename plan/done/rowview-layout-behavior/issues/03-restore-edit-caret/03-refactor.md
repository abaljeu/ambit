# 03 — Remove the dead caret restore and place the caret after a paste

Ticket: [[03-restore-edit-caret-ticket.md]]

Review: [[03-review.md]]

Check: pass

## 1. Stored-end wrapper

[x] `placeEditingCaret` in `src/Client/FocusView.fs` is in the `Editing` arm and holds `caret`.
[x] When the paste event resets the caret, that arm calls `scheduleCaretAfterPaste (storedCaretUtf16 root caret)`.
[x] The scheduled index is the `caret` that arm already placed.
[x] `scheduleStoredPasteEnd` is gone.

## 2. Paste-end match

[x] `oneLinePasteUtf16End` in `tests/Shared.Tests/ViewModelTests.fs` calls `placeAfterPaste` with `PasteAfterRequest.OneLine`.
[x] `PasteAfter.EditFocus (EditCaret.Utf16Index index)` returns `index`.
[x] Any other `PasteAfter` returns `-1`.
[x] ``empty draft one-line paste keeps the caret at the end of the pasted text`` calls `oneLinePasteUtf16End`.
[x] ``one-line paste of a repeated span leaves the caret at the end of that span`` calls `oneLinePasteUtf16End`.

## 3. Links

[x] [02 — Verify the View split](plan/done/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md) is the name in `plan/rowview-layout-behavior/map.md`.
[x] [01 — Caret after paste](plan/done/rowview-layout-behavior/issues/01-caret-after-paste/01-caret-after-paste-ticket.md) is the name in `plan/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md`.

## 4. Suite

[x] `dotnet build src/Client/Gambol.Client.fsproj` succeeded. Warnings: 0. Errors: 0.
[x] `scripts/agent-test.sh --full` printed `full suite finished`. The log is `/tmp/ambit-full-suite-20261208-025544.log`.
[x] Server passed 810, failed 0, skipped 1, total 811, duration 3 m 10 s.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1953, failed 0, skipped 4, total 1957, duration 26 s.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``
