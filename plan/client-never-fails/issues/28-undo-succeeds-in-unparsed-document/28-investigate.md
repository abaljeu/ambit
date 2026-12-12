# 28 — Undo succeeds inside an unparsed document

## Cause

Undo of an edit inside an Unparsed document returns `ApplyResult.Invalid`. The same refusal holds for a PullingFile document.

For a File Node the message is `operation cannot modify an unparsed document; parse it first`.

For a Directory Node or a Workspace Node the message comes from `Op.unparsedBlockMessage` and names that Node.

Two functions return the Invalid result.

- `Op.undo` returns `unparsedDocumentError` when `Op.isBlockedByInaccessibleDocument` is true.
- `Op.applyAllowing` returns the block message when `blockedForApply` is true. `blockedForApply` is `guardUnparsed && isBlockedByInaccessibleDocument`.

`Op.SetUpdateTime` and `Op.NewSpecialNode` are already outside `isBlockedByInaccessibleDocument`. `Op.replaceIsBlocked` already allows a Replace that relocates an inaccessible document root as a whole.

The check still refuses `Op.NewNode`, `Op.SetText`, `Op.SetClasses`, `Op.SetName`, and a `Op.Replace` that edits inside the document.

## Paths

### User Undo command

- `Commands.fs` binds Undo to `UpdateOps.undoOp`.
- `UpdateOps.undoOp` calls `SyncLogic.applyLocalUndo`.
- `ClientHistory.undo` builds an Undo Event. Its ops are `Ev.inverseOps`, which is `Op.invertAll`.
- `SyncLogic.applyInverse` calls `ResidentProjection.applyOpsAllowing` with `guardUnparsed` true.
- `ResidentProjection.applyOpAllowing` calls `Op.applyAllowing`.
- `UpdateWorkspaceSync.undoLocalStructure` calls the same `applyLocalUndo`.
- `SyncLogic.applyLocalRedo` calls the same `applyInverse`.

### Reconcile undos

- `ResidentProjection.undoAllPending` calls `applyOps`, which is `applyOpsAllowing` with `guardUnparsed` true. An Invalid result becomes `ApplyResult.Unchanged`.
- `ResidentProjection.applyOpForSyncAllowing` calls `undoAllPending` when the failure message is an old-value mismatch.
- `SyncLogic.undoPendingGraph` applies `Ev.inverseOps` of each pending Event in reverse through `ResidentProjection.applyOps`. An Invalid result keeps the Graph from before that inverse.
- `SyncLogic.reconcileExternalAck` calls `undoPendingGraph` when `syncInfo.catchUp` is empty.

### Server Undo events and replay

- `FileAgent.applyOne` and `DbAgentPost.applyOneEvent` call `ChangeAmendment.applyPosted`.
- `applyPosted` sets `guardUnparsed` from `not graphOnly`. A normal post has `graphOnly` false, so the gate is on. A `postGraphOnly` post already has the gate off.
- `Ev.apply` sets the gate from `Op.guardsUnparsedDocument`. That function is false only when `commandName` is `Parse`. An Undo Event keeps the command name of the action it inverts, so an Edit Undo stays gated and a Parse Undo is already open.
- `EventLog.appliedState` and `Database.foldStamp` replay through `Ev.apply`.
- `SyncLogic.foldProjectedEvents` and `BootCache.applyLoggedEvent` use the same command-name gate. An Invalid Edit Undo fails that Poll apply or that boot fold. The unparsed message sits outside the old-value messages, so that failure skips `undoAllPending`.

### `Op.undo`

`Op.undo` is the direct gate. `HistoryTests`, `WorkspaceOpsTests`, and `LargeChangeApplyTests` call it. The Undo command, the reconcile undos, and the server post call `Op.applyAllowing` on the inverse ops instead.

`Op.invertAll` drops `Op.NewNode` and `Op.NewSpecialNode`. `ClientHistory.invertAs` and `CoreEventDispatch.fillFromTarget` both take that inverse. On those paths, undo of a creation is the remaining Replace ops. `Op.undo` itself removes the created Node.

## Safety valve

The known facts hold.

- The `Op` cases are `NewNode`, `SetText`, `SetClasses`, `Replace`, `NewSpecialNode`, `SetName`, and `SetUpdateTime`. No case carries parse state.
- `Ev.documentStateFromNotice` maps `NodeParsed`, `NodeUnparsed`, `NodeReceived`, and `NodeUploading` to a document state. `Ev.ops` returns `None` for a Notice. `ClientHistory` undoes an action, and a Notice is not an action.
- `Op.undo` of `NewSpecialNode`, and of `NewNode`, removes that Node through `Graph.fromNodes`. Every other Node keeps its parse state.

`undoAllowed` and `applyAllowed` write text, name, classes, children, `updateTime`, and node removal. The document-state writers are `GraphMutate.setDocumentState` and `GraphMutate.setParseState`. Notice apply calls them: `Ev.apply` for a Notice, `ResidentProjection.applyDocumentNotice`, and `NoticeGraph.writeGraph`.

A content undo that carries a changed version writes the persist axis. `Graph.setText`, `Graph.setClasses`, `Graph.setName`, and `Graph.replace` call `GraphMutate` with `Some EventId.zero`. `finishPersist` then sets the owning special to `PersistState.Unpersisted`. `parseState`, `pullingFile`, and the document-state enum stay. The existing test `browser undo marks changed node Unpersisted` shows that persist write for `applyLocalUndo` on a Current File Node.

A replay whose `commandName` is `Parse` passes no changed version, so the persist axis stays. `ChangeAmendment.markForwardParseCreatedUnparsed` skips an Undo body and a Redo body, so client replay leaves parse state on a created special as it was.

`ChangeAmendment.applyPosted` calls `markCreatedUnparsed` when `commandName` is `Parse`. That writes Unparsed for each `NewSpecialNode` in the ops. A product Undo has no `NewSpecialNode`, because `Op.invertAll` drops it, so that mark stays idle for the product inverse.

Removing the refusal is safe for the parse-state valve. A comparison of the whole `DocumentState` record also sees the persist-axis write. The valve test compares `parseState`, `pullingFile`, and the document-state enum on every Node that remains.

The test enumerates each `Op` case:

- Build the Graph and apply the op while the File Node is Current.
- Set that File Node to Unparsed, and a second File Node to PullingFile.
- Snapshot `parseState`, `pullingFile`, and the document-state enum for every Node.
- Undo.
- Each remaining Node matches the snapshot. The Node removed by `NewNode` or `NewSpecialNode` is absent.

## Fallback

This answer is for Alan. This step leaves the fallback in place.

On this branch, `undoAllPending` and `undoPendingGraph` keep the Graph when an inverse is Invalid. That branch also covers an old-value mismatch, a missing Node, and a span mismatch. Those causes remain after the unparsed refusal is gone.

`applyInverse` returns the Invalid message. `UpdateOps.undoOp` then leaves the model as it was after the in-progress edit commit.

`Op.withoutCreatedNodes` is on `origin/cursor/confirmed-graph-baseline-589b` for [23 — Confirmed-graph baseline](https://github.com/abaljeu/ambit/pull/715). That helper removes a created Node from `nodes`, `childMap`, `parentByChild`, and `ownerParentByChild`. The parent's child list still holds the child id. `undoAllPending` on that branch runs the helper on the kept Graph after an Invalid inverse. On this branch the Invalid fallback keeps the Graph.

## Smallest fix

`Op.isBlockedByInaccessibleDocument` stays. Ordinary edits stay gated.

- `Op.undo` calls `undoAllowed` with no inaccessible-document check.
- A helper next to `Op.guardsUnparsedDocument` returns false for an Undo body and a Redo body.
- `Ev.apply`, `SyncLogic.foldProjectedEvents`, `BootCache.applyLoggedEvent`, and `ChangeAmendment.applyPosted` use that helper.
- `SyncLogic.applyInverse`, `ResidentProjection.undoAllPending`, and `SyncLogic.undoPendingGraph` pass `guardUnparsed` false.

`applyInverse` is also the Redo path and the workspace-structure rollback in `UpdateWorkspaceSync.undoLocalStructure`.

## Evidence

Temporary tests in `tests/Shared.Tests/HistoryTests.fs`, removed after the run. The command was `scripts/agent-test.sh --filter "FullyQualifiedName~restores the text|FullyQualifiedName~is refused|FullyQualifiedName~keeps parse state|FullyQualifiedName~leaves parse state" shared`.

- `undo of SetText inside an Unparsed File restores the text` failed: `expected Changed, got Invalid: operation cannot modify an unparsed document; parse it first`.
- `applyLocalUndo inside an Unparsed File restores the text` failed with `Error`.
- Refusal checks passed for `Op.undo` on an Unparsed File Node, `Op.undo` on a PullingFile, `applyLocalUndo`, `Ev.apply`, `ChangeAmendment.applyPosted`, and `applyServerTail` of an Edit Undo. Each message was that same sentence.
- `applyServerTail of a Parse Undo inside an Unparsed File keeps parse state` passed. The text returned to `before`. The File Node stayed Unparsed, with `pullingFile` false and persist state Persisted.
- `Op.undo of each Op kind on a Current graph leaves parse state` passed for all seven `Op` cases. `Op.undo` of `SetText` on a Current File Node left the document-state enum Current and moved persist state from Persisted to Unpersisted.
