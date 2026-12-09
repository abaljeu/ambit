# 01 — Caret after paste
**Status**: done
One job: A person who pastes in the Browser ends with the caret or the focus after the pasted text. The edit field and the caret after paint are the behavior named in [RowView plan](plan/done/rowview-layout-behavior/plan.md).

## Stories

- As a person in edit mode, I paste one line into the node I am editing, and the caret ends at the end of the pasted text.
- As a person in edit mode, I paste text that creates several nodes, and the caret ends at the end of the last pasted text, in the last node that paste created.
- As a person in select mode, I paste, and the selection is the one node just after the pasted nodes, with the focus on that node. When the pasted nodes are already the last children of their parent, the selection is the last pasted node, and the focus is that node.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[x] `onPaste` in `src/Client/Controller.fs` reads the clipboard, cancels the browser paste, and runs `pasteNodesOp`.
[x] `pasteNodesOp` in `src/Client/UpdateOps.fs` calls `pasteNodes` and then `withSiteMap`, which refreshes the selection against the new site map.
[x] `pasteNodes` in `src/Client/UpdatePaste.fs` returns the same model when no node is selected, when the pasted text has no lines, or when a prompt or a search dialog is open.
[x] Select mode uses `pasteNodesSelecting`. The selected children are replaced by the pasted nodes under the same parent, at the same place. The selection then covers those pasted nodes, and the focus is the first of them.
[x] A one-line plain paste uses `pasteEditingSingleLine`. The line is inserted into the focused node's text at the caret. The stored caret is the position after that inserted text, limited to the length of the node's text. Edit mode stays on that same node.
[x] Replacing the edit field text clears the caret. Focus then places the caret from the stored position, because the edit-mode value is new, so `ManageFocus.shouldInvoke` in `src/Shared/ViewModelSelection.fs` is true and `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` is false.
[x] A plain paste of several lines uses `pasteEditingMultiline`. The first line is inserted into the focused node. The other lines become following nodes under the same parent. Edit mode stays on the original node, and the stored caret is the end of the first inserted line.
[x] A paste that matches the markdown line test uses `pasteEditingMarkdown`. An empty focused node is replaced by the pasted nodes, edit mode ends, and the selection covers those nodes with the focus on the first. A focused node that already has text keeps that text, the pasted nodes follow it, and the stored caret stays where it was before the paste.
[x] `Selection` in `src/Shared/ViewModel.fs` is a range of children of one parent. The focus is the first or the last node in that range.
[x] `joinWithNextPlan` in `src/Shared/ViewModelJoinOps.fs` already places a caret at the end of inserted text. This ticket uses that placement for paste.
[x] `placeEditingCaret` in `src/Client/FocusView.fs` is what puts the stored caret into the edit field.
[x] `tests/Shared.Tests/PasteTests.fs` and `tests/Shared.Tests/DocumentColdParseTests.fs` check how paste text becomes nodes. The caret and the focus after paste are still open for a test.

### Reference

[x] `plan/rowview-layout-behavior/reports/01-caret-after-paste-scope.md` records the present signatures and callers.

## Do not load

[ ] Closed: link paste, where the clipboard names nodes that already exist. That paste keeps its current placement.
[ ] Closed: which text becomes which nodes. `src/Shared/documents/DocumentColdParse.fs` stays as it is.
[ ] Closed: the layout steps in `plan/rowview-layout-behavior/plan.md`. Those steps keep today's behavior.
[ ] Closed: `GLOSSARY.md`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] Expand `src/Shared/Paste.fs` with `PasteAfterRequest` and `PasteAfter`. `placeAfterPaste` reads a `PasteAfterRequest` and returns a `PasteAfter`. The placement does not read the edit field.
3. [x] Change `pasteNodes` in `src/Client/UpdatePaste.fs` so the three stories use that placement, including a markdown paste that creates several nodes.
4. [x] Change the edit-field caret so that, after the paste event has finished, the field shows the stored end position. Use `src/Client/FocusView.fs`, and `src/Client/Controller.fs` when the paste event itself puts the caret back at the start of the added text.
5. [x] Leave link paste on its current placement.
6. [x] Add the three tests named in Outputs.

## Outputs

[x] `src/Shared/Paste.fs`
[x] `src/Client/UpdatePaste.fs`
[x] `src/Client/FocusView.fs`
[x] `src/Client/Controller.fs` when the paste event puts the caret back at the start of the added text
[x] `tests/Shared.Tests/PasteTests.fs` — ``plain one-line paste leaves the caret at the end of the pasted text``
[x] `tests/Shared.Tests/PasteTests.fs` — ``paste that creates several nodes leaves the caret at the end of the last node``
[x] `tests/Shared.Tests/PasteTests.fs` — ``select-mode paste focuses the node after the pasted nodes``

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the fix needs a file outside Inputs.
[ ] Stop when the fix would change which nodes the paste creates.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``plain one-line paste leaves the caret at the end of the pasted text``
  - `tests/Shared.Tests`: ``paste that creates several nodes leaves the caret at the end of the last node``
  - `tests/Shared.Tests`: ``select-mode paste focuses the node after the pasted nodes``
[x] All executed tests pass.
[x] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
