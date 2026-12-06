# 01 — Caret after paste build

Check: pass

## Edits

[x] `placeAfterPaste` in `src/Shared/Paste.fs` places the caret after one plain line, at the end of the last created node, or on the select-mode node after the pasted span.
[x] `pasteNodes` in `src/Client/UpdatePaste.fs` uses that placement for the three stories, including a markdown paste that creates several nodes. Link paste keeps its current placement.
[x] `placeEditingCaret` in `src/Client/FocusView.fs` places the stored end again after the paste event finishes.
[x] `onPaste` in `src/Client/Controller.fs` marks that paste so the caret placement runs after the event.
[x] ``plain one-line paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/PasteTests.fs`.
[x] ``paste that creates several nodes leaves the caret at the end of the last node`` in `tests/Shared.Tests/PasteTests.fs`.
[x] ``select-mode paste focuses the node after the pasted nodes`` in `tests/Shared.Tests/PasteTests.fs`.

## Check

[x] `scripts/agent-test.sh` with no arguments passed PasteTests, 19 passed.
[x] `scripts/agent-test.sh --filter` for the three named tests passed, 3 passed.
[x] `scripts/agent-test.sh --full` with `AMBIT_FULL_SUITE=1` passed. Server tests: 804 passed, 1 skipped, 805 total. Shared tests: 1951 passed, 4 skipped, 1955 total. Failed: 0.
