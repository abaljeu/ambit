# 27 — Name the unparsed owning Directory Node when a delete is refused

## Cause

A Delete of a File Node whose owning Directory Node is Unparsed stays allowed when every owned child of that Directory Node is an Artifact Node.

`Op.replaceIsBlocked` takes the stub path for the `Replace` that detaches the File Node. The following `Replace` that appends the File Node to TRASH stays allowed, because a File Node is a document root. This stays true when the File Node itself is Unparsed.

The Delete is refused when that Directory Node also owns a Normal Node.

The refusing op is the first op from `ViewModelDeleteOps.planDeleteChildSpan`. That op is the `Replace` from `ChildListWire.removeIndices` on the Directory Node. The action is MoveToTrash. The TRASH `Replace` and any `SetName` are later ops, and apply stops before them.

On that `Replace`, `stub` is false because the Normal Node is an owned child and is not a document root. `parentBlocked` is true because the parent is the Unparsed Directory Node. `touched` is true because that Normal Node is in the child list and is a member of the Unparsed Directory Node. `replaceIsBlocked` returns true when either flag is true. Here both flags are true.

`Op.applyAllowing` then returns `ApplyResult.Invalid` with `Op.unparsedDocumentError`.

The user sees `Delete: operation cannot modify an unparsed document; parse it first`.

`Controller.withDiagnostic` stamps the command name from `CommandEntry.displayName` for Delete, which is `Delete`. `CmdLastResult.toDisplay` joins that name and the apply message. `setCmdLastResultDisplay` writes the joined text to `#cmd-last-result`.

A second refusal exists on the same plan, and it is a different cause. `SetName` runs after the detach `Replace`. It is refused when the File Node itself is Unparsed and its name collides under TRASH. After the detach, the blocking root from `DocumentPartition.containingDocumentRootIds` is the File Node. A Current File Node whose name collides under TRASH still deletes, because `SetName` runs after the detach and the File Node is then Current.

`LazyLoadReconciliation.planTrashNode` repeats the same sentence for reconciliation. The Delete command path is `UpdateOps.deleteChildSpan`, which plans with `ViewModelDeleteOps.planDeleteChildSpan` and applies through `ResidentProjection.applyOps`.

## Files and functions

- `Op.unparsedDocumentError`, `Op.replaceIsBlocked`, `Op.isBlockedByInaccessibleDocument`, `Op.applyAllowing`, and `Op.undo` in `src/Shared/History.fs`
- `DocumentPartition.containingDocumentRootIds` and `DocumentPartition.isMemberOfInaccessibleDocument` in `src/Shared/DocumentPartition.fs`
- `ViewModelDeleteOps.planDeleteChildSpan` and `ViewModelDeleteOps.planFromClassified` in `src/Shared/ViewModelDeleteOps.fs`
- `ChildListWire.removeIndices` in `src/Shared/ChildListWire.fs`
- `UpdateOps.deleteChildSpan` in `src/Client/UpdateOps.fs`
- `applyAndPost` in `src/Client/UpdateHelpers.fs`
- `SyncLogic.applyLocalEvent` in `src/Shared/SyncLogic.fs`
- `ResidentProjection.applyOps` in `src/Shared/ResidentProjection.fs`
- `Controller.withDiagnostic` and `Controller.setCmdLastResultDisplay` in `src/Client/Controller.fs`
- `CmdLastResult.toDisplay` in `src/Shared/ViewModel.fs`
- `CommandEntry.displayName` in `src/Shared/CommandEntry.fs`

## Smallest fix

Keep the refusal. Change the message at the two `ApplyResult.Invalid` returns in `Op.applyAllowing` and `Op.undo`.

Build the message from the graph and the op. For this Delete, the `Replace` parent id is the Directory Node. Its filename is `Filename.tryValue` of `graph.nodes.[parentId].name`.

The same helper can use `DocumentPartition.containingDocumentRootIds` on the parent and on each owned child in the `Replace`. Pick the root whose kind is Directory or Workspace and whose `Node.documentStateEnum` is Unparsed or PullingFile. Prefer the `Replace` parent when that parent is such a root. That covers `parentBlocked` and `touched` with one lookup.

When that root is a Directory Node named `docs`, the apply message is `the owning directory docs is unparsed; parse it first`.

The user then sees `Delete: the owning directory docs is unparsed; parse it first`.

When that root is a Workspace Node, use the word workspace and that node's filename.

When the only inaccessible root is a File Node, keep the current sentence. That preserves `assertUnparsedInvalid` for an unparsed File Node, and it preserves the `SetName` refusal above.

`unparsed invariant also applies to directory and workspace documents` in `tests/Shared.Tests/HistoryTests.fs` calls `assertUnparsedInvalid` for `SetName` on a Directory Node. The helper names that Directory Node, or the unparsed Workspace Node that owns it. The build updates those expected strings.

`delete of a File Node is refused when its unparsed Directory Node also owns a Normal Node` asserts the current sentence. The build changes that expected text to the sentence that names the Directory Node.

`delete of a File Node under an unparsed Directory Node is allowed when every owned child is an Artifact Node` stays an allowed Delete.

## Evidence

`scripts/agent-test.sh --filter "FullyQualifiedName~delete of a File Node" shared` passed both tests.

The allowed test moves `note.txt` from Unparsed `docs` to TRASH.

The refused test leaves the graph unchanged and shows `Delete: operation cannot modify an unparsed document; parse it first`. Its first op is `Replace` on `docs`.
