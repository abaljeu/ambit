# 32 — Cursor and typed text jump to the top on a Server response
**Status**: review
One job: A user who edits a cell in the browser client, especially a newly created cell, keeps the cursor and the typed characters in that cell when a Server response arrives, even when nobody else and no other tab changes anything.

Type: bug-fixing
Blockers: none

This is a bug-fixing ticket. It follows [[plan/context/bug-fix-sequence.md]]: investigate, build, review, refactor, doc.

On 2026-12-17 Alan reported: "Again the cursor issue is the case where a client edits and nothing else happens, yet the cursor jumps to the top."

Alan then said: "Probably related to creating new cells, the server sending back events, and Im guessing the drawn cells get replaced messing up the cursor."

Asked whether the characters he typed disappear or focus moves to the first row, Alan answered: "the characters also jump."

Alan asked: "i want it fixed via the ticket system."

## Incident

[ ] On 2026-12-17 Alan found that, while he edits a cell in the browser client and nothing else happens (no other user, no other tab), a Server response makes the cursor and the characters being typed jump to the top. This happens especially after he creates new cells and types in them.
[ ] Alan suspects that creating new cells, the Server sending back events, and the drawn cells getting replaced are involved. This is not yet confirmed.

## Related earlier work

- [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md) posts the edit text after a one-second typing pause and keeps edit mode on. Its fact `commitTextEdit keeps the field caret through the pause post` covers that local pause post when the text in the edit box already matches the Node's text.
- [21 — Fill-only Want installs](../21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) addressed incident A, where the cursor jumped to the first Node during editing with Enter and Backspace after back-and-forth with the Server.

The investigate step finds out whether either of these covers the case Alan reported on 2026-12-17, or whether this case is a separate gap.

## Inputs

### Working

[x] `RowView.Layout.applyRowPatches` in `src/Client/RowView.fs` (lines 105–116) applies a `SetText` patch to the `.amb-text` element. When that element is `edit-input` and its text already equals the patch text, it leaves it alone; otherwise it writes `node.textContent <- txt`, which can drop the caret in that element.
[x] `RowView` in `src/Client/RowView.fs` (lines 239–260) builds the edit box of a newly drawn editing row. It gives the element the id `edit-input`, makes it content-editable, and fills it with `ViewModel.editInputSeedText` from the text in `Editing` and the Node's display text.
[ ] `FocusView.placeEditingCaret` in `src/Client/FocusView.fs` (lines 37–65): when `preserveEditCaret` is true and `alreadyFocused` is false, it calls `focusPreventScroll` on the edit root but skips `setEditorCaret`, so a newly mounted `#edit-input` keeps the browser default caret at offset 0; it applies the stored `EditCaret` from `Editing` only when `preserveEditCaret` is false.
[x] `fillMountedBlankEdit` in `src/Client/View.fs` (lines 58–67) writes recovered Node text into a mounted blank `#edit-input` that did not remount.
[x] `withSiteMap` in `src/Client/UpdateHelpers.fs` (lines 465–496) updates the site map, then refreshes the selection with `ViewModel.refreshSelection` and falls back to `ViewModel.firstChildSelection` when the selected row is gone.
[x] `postTextOnEditPause` in `src/Client/UpdateHelpers.fs` (lines 343–354) reads the live edit text and calls `commitTextEdit`, which posts it after the one-second typing pause.
[x] `ViewModelSelection.refreshSelection` in `src/Shared/ViewModelSelection.fs` (lines 43–90): `tryRefreshUnderParent` uses `clampUnderParent` when `countUnderParent parent` is positive, which keeps the stale `focus` index clamped into range without comparing `parent.children.[focus]` to the prior focused instance id; `relocateViaInstances` runs only when clamp returns `None` (empty parent).
[x] `EditingCaretPreserve.sameFocus` in `src/Shared/ViewModel.fs` (lines 424–430): it returns true when `a.focus = b.focus` and `a.range.parent.instanceId = b.range.parent.instanceId`, without comparing the focused instance or node id at `focus`.
[x] `ViewModel.retargetEditingSelection` in `src/Shared/ViewModelRowState.fs` (lines 131–143): when `tryVisibleEditingEntry` is `Some`, `rehydrateEditingFromNode` calls `snapshotKeepingDraft`, which keeps a non-empty `Editing (draft, _)` unchanged when the draft is not stale-empty, even if selection now points at a different row than the one being edited.

### Reference

- [[plan/context/bug-fix-sequence.md]]
- [[plan/context/ticket-rules.md]]
- [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md), for the one-second typing pause and its caret fact.
- [21 — Fill-only Want installs](../21-fill-only-want-installs/21-fill-only-want-installs-ticket.md), for incident A and the fill-only rule for Want answers.

## Do not load

- Other Projects under `plan/`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Investigate: reproduce the case where one browser client creates a new cell (for example with Enter or a split), types in it, and nothing else happens, and a Server response then makes the cursor and the typed characters jump to the top. If a test cannot reproduce it, name the evidence that shows it.
3. [x] Investigate: trace every Server response that can arrive in that case, including the confirmation of the pause post, save notices, the five-second Poll, Want answers and catch-up, and find which one moves the cursor and the typed characters, and how.
4. [x] Investigate: check whether the drawn editing row is replaced or patched, whether the edit box is refilled, and whether focus or selection moves, and say where the cursor and the characters go.
5. [x] Investigate: say whether [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md) or [21 — Fill-only Want installs](../21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) covers this case.
6. [x] Investigate: write `32-investigate.md` with the cause, the files and functions involved, and the smallest fix it suggests. If the cause differs from what this ticket says, correct Process and Inputs. Change no source code.
7. [x] Build (approved by Alan on 2026-12-17): keep an `Editing` selection anchored to the focused node id rather than clamping by position index onto a different child, and do not carry an `Editing` draft onto a different row when the edited node is removed or shifted.
8. [x] Build: update `EditingCaretPreserve.sameFocus` in `src/Shared/ViewModel.fs` so it compares the focused instance/node identity (not just parent and index), returning `false` when focus moved to a different row.
9. [x] Build: update `FocusView.placeEditingCaret` in `src/Client/FocusView.fs` so that when the edit element is newly mounted / not `alreadyFocused`, it places the stored caret after `focusPreventScroll` instead of leaving the caret at offset 0.
10. [x] Build: add targeted tests that fail before the change and pass after it.

## Outputs

[x] [32-investigate.md](32-investigate.md).
[x] `src/Shared/ViewModelSelection.fs`, `src/Shared/ViewModel.fs`, `src/Shared/ViewModelRowState.fs`, `src/Client/UpdateHelpers.fs`, and `src/Client/FocusView.fs` (only the files needed for the fix above).
[x] Targeted tests in `tests/Shared.Tests` (and `tests/Server.Tests` if needed) proving the behaviors below; each new test fails before the change and passes after it.
[x] **refreshSelection follows focused node when siblings shift**: call `ViewModelSelection.refreshSelection` with a stale `Selection` whose parent snapshot omits one child and whose `focus` index now names a different instance; assert the refreshed `focus` indexes the same node or instance id as before the child list changed.
[x] **retargetEditingSelection does not paint draft onto another row**: call `ViewModel.retargetEditingSelection` after `refreshSelection` (or equivalent selection refresh) removed the edited node from the site map while a non-empty `Editing` draft remains; assert `mode` is not a non-empty `Editing` bound to a focused instance that is not the edited node.
[x] **EditingCaretPreserve false on instance change at same index**: call `EditingCaretPreserve.shouldPreserveDomCaret` with `prev` and `next` that share the same parent `instanceId` and `focus` index but different `focusedInstanceId` at that index; assert the result is `false`.

## Stop when

[x] Rewrite `32-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names.
[x] All executed tests pass.
[x] Rewrite `32-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.