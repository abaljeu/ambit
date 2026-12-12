# 28 — Undo succeeds inside an unparsed document
**Status**: doc
One job: A user can undo an edit inside a document that is Unparsed, and the undo succeeds. Undo never changes the parse state of any Node.

Type: bug-fixing
Blockers: none

On 2026-12-12 Alan said that the prohibition on modifying unparsed Nodes is not extended to the undo operation, so undo should always succeed. The same day he added a safety valve: undo must not modify the parsed state of any Node. He is fairly sure that this already holds, but it is necessary.

This ticket is separate from [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) and from [27 — Name the unparsed owning Directory Node when a delete is refused](../27-delete-in-unparsed-directory-message/27-delete-in-unparsed-directory-message-ticket.md), so that each pull request stays one coherent ticket. Ticket 27 changed only the apply-side refusal message and left `Op.undo` as it was.

## Incident

[ ] On 2026-12-12, during work on the event reconcile, undo inside an unparsed document was found to be refused. `Op.undo` in `src/Shared/History.fs` returns `ApplyResult.Invalid` with `unparsedDocumentError` when `isBlockedByInaccessibleDocument op state.graph` is true.
[ ] The user Undo command reaches the same refusal through `Op.applyAllowing`. The report is [28 — Investigate](28-investigate.md).

## Rules

1. `Op.undo` does not refuse because a document is Unparsed, or otherwise inaccessible (for example PullingFile).
2. Safety valve, required by Alan: undo never modifies parse state. Undoing any Op kind leaves the document state and parse state of every Node unchanged. A test enumerates each Op kind and asserts this, so that a future Op that touches parse state fails the test.
3. Whether the fallback handling for an Invalid undo in the callers can then be removed is a question for the investigate step. This ticket does not decide it.

Known facts for rule 2, to be confirmed by the investigation:

- No Op carries parse state. `Op` has `NewNode`, `SetText`, `SetClasses`, `Replace`, `NewSpecialNode`, `SetName`, and `SetUpdateTime`.
- Parse state changes only through Notices, such as `NodeParsed`, `NodeUnparsed`, `NodeReceived`, and `NodeUploading`, which `Ev.documentStateFromNotice` maps to a document state. A Notice has no ops (`Ev.ops` returns `None` for `EventBody.Notice`), and a Notice is never undone.
- Undoing `Op.NewSpecialNode` removes that Node entirely, but it changes no other Node's parse state.

## Inputs

### Working

[x] `Op.undo` in `src/Shared/History.fs` (lines 549–553) returns `ApplyResult.Invalid(state, unparsedDocumentError)` when `isBlockedByInaccessibleDocument op state.graph` is true, and otherwise calls `undoAllowed`. `unparsedDocumentError` (lines 210–211) is the literal `"operation cannot modify an unparsed document; parse it first"`.
[x] `Op.isBlockedByInaccessibleDocument` in `src/Shared/History.fs` (lines 295–311) returns false for `Op.SetUpdateTime` and `Op.NewSpecialNode`, applies `replaceIsBlocked` to `Op.Replace`, and for other ops checks whether an involved Node is a member of an inaccessible document.
[x] `DocumentPartition.isMemberOfInaccessibleDocument` in `src/Shared/DocumentPartition.fs` (lines 147–154) is true when a containing document root is Unparsed or PullingFile.
[x] `Op.undoAllowed` in `src/Shared/History.fs` restores the old value of each Op. For `Op.NewNode` and `Op.NewSpecialNode` it removes the Node from `nodes` and `childMap` and rebuilds the Graph with `Graph.fromNodes`.
[x] The user's Undo command does not call `Op.undo` directly. `SyncLogic.applyLocalUndo` in `src/Shared/SyncLogic.fs` (line 360) takes the inverse Event from `ClientHistory.undo`, and `applyInverse` (lines 332–358) applies its ops, from `Ev.inverseOps` and `Op.invertAll`, through `ResidentProjection.applyOpsAllowing true`. That reaches `Op.applyAllowing`, which refuses with `unparsedBlockMessage` when `blockedForApply true` is true. For a File Node that message is `unparsedDocumentError`. For a Directory Node or a Workspace Node the message names that Node.
[x] `ResidentProjection.undoAllPending` in `src/Shared/ResidentProjection.fs` (lines 117–127) applies `Op.invertAll pendingOps` and returns `ApplyResult.Unchanged state` when that fails with `Invalid`.
[x] `SyncLogic.undoPendingGraph` in `src/Shared/SyncLogic.fs` (lines 196–213) applies `Ev.inverseOps` of each pending Event in reverse order and keeps the Graph as it was when an inverse is `Invalid`.
[x] On the branch `cursor/confirmed-graph-baseline-589b` of [Confirmed-graph baseline (#715)](https://github.com/abaljeu/ambit/pull/715), which is not landed, both of those callers also call `Op.withoutCreatedNodes`. That helper removes a created Node from `nodes`, `childMap`, `parentByChild`, and `ownerParentByChild`, and leaves its id in its parent's child list.

### Reference

- [[plan/context/bug-fix-sequence.md]]
- [[plan/context/ticket-rules.md]]
- [27 — Investigate](../27-delete-in-unparsed-directory-message/27-investigate.md), for how the unparsed-document check works on a delete. That file is in [Ticket 27 — Name the unparsed owning Directory Node when a delete is refused (PR #720 — Name the unparsed owning Directory Node when a delete is refused)](https://github.com/abaljeu/ambit/pull/720).

## Do not load

- Other Projects under `plan/`.

## Out of scope

- The Node-creation idempotence fixes of 23 — Confirmed-graph baseline.
- The apply-side refusal message of 27 — Name the unparsed owning Directory Node when a delete is refused.
- The gating in `Op.applyAllowing` for ordinary edits.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Investigate: reproduce an undo that is refused because a document is Unparsed or PullingFile, or name the evidence that shows it. Trace every undo path, including the user's Undo command through `applyInverse` and `Op.applyAllowing`, and the reconcile undos `ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph`.
3. [x] Investigate: confirm or correct the known facts for the safety valve, and say how a test can enumerate each Op kind and assert that undo leaves every Node's document state and parse state unchanged.
4. [x] Investigate: answer whether the fallback handling for an Invalid undo in the callers can be removed once undo no longer refuses. Do not decide this for Alan.
5. [x] Investigate: write `28-investigate.md` with the cause, the files and functions, and the smallest fix that meets rules 1 and 2. Change no source code.

## Outputs

- `Op.undo` in `src/Shared/History.fs` calls `undoAllowed` with no inaccessible-document check.
- Undo apply passes `guardUnparsed` false at `SyncLogic.applyInverse`, `ResidentProjection.undoAllPending`, `SyncLogic.undoPendingGraph`, `ChangeAmendment.applyPosted` for an Undo or Redo body, `Ev.apply` for an Undo or Redo body, `SyncLogic.foldProjectedEvents`, and `BootCache.applyLoggedEvent`.
- ``Op.undo of each Op kind on a Current graph leaves parse state`` in `tests/Shared.Tests/HistoryTests.fs`. The comparison is `parseState`, `pullingFile`, and the document-state enum.
- ``undo of SetText inside an Unparsed File restores the text`` in `tests/Shared.Tests/HistoryTests.fs`.
- ``applyLocalUndo inside an Unparsed File restores the text`` in `tests/Shared.Tests/HistoryTests.fs`.

[x] ``Op.undo of each Op kind on a Current graph leaves parse state`` calls `Op.undo` on each `Op` case, sets one File Node to Unparsed and a second to PullingFile, snapshots `parseState`, `pullingFile`, and the document-state enum on every Node, and asserts each remaining Node matches its snapshot after undo.
[x] ``undo of SetText inside an Unparsed File restores the text`` applies `Op.SetText` while the File Node is Current, sets that File Node to Unparsed, calls `Op.undo`, and expects `ApplyResult.Changed` with the prior text. The same undo restores the text when that File Node is PullingFile.
[x] ``applyLocalUndo inside an Unparsed File restores the text`` records a local Edit whose new text is already on an Unparsed File Node, calls `SyncLogic.applyLocalUndo`, and expects `Ok` with the prior text.

## Stop when

[x] Rewrite `28-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - The tests named in `28-investigate.md` and added by the build.
[x] All executed tests pass.
[x] Rewrite `28-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
