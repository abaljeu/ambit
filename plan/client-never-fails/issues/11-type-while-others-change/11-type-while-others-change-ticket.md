# 11 — Type while others change
**Status**: refactor
One job: The outliner in edit mode sees the edit post after a one-second pause in typing, with edit mode still on. The story Type while others change in [Client never fails on server data](plan/client-never-fails/spec.md) is the reason.

Type: coding
Blockers: [10 — Merge in progress](plan/client-never-fails/issues/10-merge-in-progress/10-merge-in-progress-ticket.md), [23 — Confirmed-graph baseline](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) (Alan 2026-12-11: posting mid-edit brings acknowledgements and Want answers while the row is being typed in, so the baseline must keep pending edits on top first)

## Inputs

### Working

[x] `RowView.Layout.onEditKeyDown` in `src/Client/RowView.fs`.
[x] `AutoDownloadTimer.armOrRearm` in `src/Client/AutoDownloadTimer.fs` takes `delayMs` and `onFire`.
[x] `UpdateHelpers.commitTextEdit` in `src/Client/UpdateHelpers.fs` posts the text and leaves `mode` as `Editing`.
[x] `armOrRearm` clears the previous timeout id, stores the new id, and clears it when the callback fires.
[x] `commitTextEdit` posts through `applyAndPost` when `tryTextCommitOps` returns ops.
[x] ``commitTextEdit posts text and stays Editing`` calls `commitTextEdit`. No fact calls `onEditKeyDown`.
[x] `AutoDownloadTimer.armOrRearm` is the timer helper. The auto-download caller passes its own delay. `RowView.Layout.onEditKeyDown` passes 1000 for the edit box.
[x] [[src/Client/RowView.fs]] — `onEditKeyDown` re-arms the timer on each key.
[x] [[src/Client/UpdateHelpers.fs]] — `commitTextEdit` posts the text and leaves `mode` as `Editing`.
[x] [[src/Client/AutoDownloadTimer.fs]] — `armOrRearm` holds the timer. The delay for this path is 1000.

### Reference

[x] Story order in [[plan/client-never-fails/arch.md]]

## Do not load

[ ] Closed: `GLOSSARY.md`. This ticket leaves the glossary, the architecture, and the spec unchanged.
[ ] Closed: the auto-download delay. `armOrRearm` keeps that caller's delay.
[ ] Closed: leaving edit mode when the edited Node loses its Header. That case is 12 — Edited Node removed.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] Change `onEditKeyDown` so each key calls `armOrRearm` with delay 1000.
3. [x] Change `commitTextEdit` so a fired timer posts the text and `mode` stays `Editing`.
4. [x] Add the fact named in Outputs.
5. [x] Change `EditingCaretPreserve.shouldPreserveDomCaret` so a new `Editing` value with the same focus and the same `EditCaret` leaves the field caret in place.
6. [x] Add the fact that the caret survives `commitTextEdit`.

## Outputs

[x] `src/Client/RowView.fs`
[x] `src/Client/UpdateHelpers.fs`
[x] `src/Client/AutoDownloadTimer.fs`
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` — add ``commitTextEdit posts text and stays Editing``
[x] ``commitTextEdit posts text and stays Editing`` calls public `UpdateHelpers.commitTextEdit` with a VM in `Editing` and new text that yields ops, and asserts the returned VM keeps `mode` as `Editing` and `syncInfo.pending` is non-empty.
[x] `src/Shared/ViewModel.fs` — `EditingCaretPreserve.shouldPreserveDomCaret`
[x] ``commitTextEdit keeps the field caret through the pause post`` calls public `UpdateHelpers.commitTextEdit` on an `Editing` model and asserts `EditingCaretPreserve.shouldPreserveDomCaret` is true for the model before the call and the model after the call.

## Stop when

[ ] Record the stop at `plan/client-never-fails/reports/11-type-while-others-change-stop.md`, then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the edit contradicts the Spec story named in the One job line.

## Check

[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``commitTextEdit posts text and stays Editing``
  - `tests/Server.Tests`: ``commitTextEdit keeps the field caret through the pause post``
[x] All executed tests pass.
[ ] Write the verdict to `plan/client-never-fails/reports/11-type-while-others-change-check.md`. The first line is `pass` or `fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
