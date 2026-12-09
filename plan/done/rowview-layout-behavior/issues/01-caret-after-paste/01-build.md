# 01 — Caret after paste build

Check: pass

## Edits

[x] `staleEmptySameFocus` in `src/Shared/ViewModel.fs` keeps the live caret when a stale-empty draft becomes the node text and the stored caret is index 0.
[x] A one-line paste that stores the end index leaves `shouldPreserveDomCaret` false, so `placeEditingCaret` uses that end index.
[x] ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs`.
[x] That test failed before the fix: `shouldPreserveDomCaret` was true.

## Check

[x] `scripts/agent-test.sh` with no arguments passed PasteTests and ViewModelTests, 202 passed.
[x] `scripts/agent-test.sh --filter` for the new test, the EditingCaretPreserve tests, and the three named paste tests passed, 11 passed.
[x] `scripts/agent-test.sh --full` with `AMBIT_FULL_SUITE=1` passed. Server tests: 807 passed, 1 skipped, 808 total. Shared tests: 1952 passed, 4 skipped, 1956 total. Failed: 0.
