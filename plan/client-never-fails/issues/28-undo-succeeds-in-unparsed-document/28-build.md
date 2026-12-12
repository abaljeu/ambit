# 28 — Undo succeeds inside an unparsed document

Check: pass

`Op.undo` calls `undoAllowed` for every document state. `Op.guardsUnparsedForBody` returns false for an Undo body and a Redo body. These callers pass that result as `guardUnparsed`:

- `Ev.apply`
- `SyncLogic.foldProjectedEvents`
- `BootCache.applyLoggedEvent`
- `ChangeAmendment.applyPosted`, combined with the existing `graphOnly` gate

These callers pass `guardUnparsed` false:

- `SyncLogic.applyInverse`, which is the user Undo command and Redo
- `ResidentProjection.undoAllPending`
- `SyncLogic.undoPendingGraph`

`Op.isBlockedByInaccessibleDocument` still gates ordinary edits.

`ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph` still keep the prior Graph when an inverse is Invalid.

The build added these tests in `tests/Shared.Tests/HistoryTests.fs`:

- ``undo of SetText inside an Unparsed File restores the text``
- ``applyLocalUndo inside an Unparsed File restores the text``
- ``Op.undo of each Op kind on a Current graph leaves parse state``

The third test compares `parseState`, `pullingFile`, and the document-state enum on every Node that remains, for each `Op` case.

`scripts/agent-test.sh --filter` for those three tests, plus the unparsed edit gate, passed: 5 tests.

`scripts/agent-test.sh` with no arguments passed the mapped run: 181 tests in `tests/Shared.Tests`. The Server filter matched no tests.
