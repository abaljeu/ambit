Check: pass

The cause matches [03 — Delete succeeds when trash has a same-named file](03-delete-when-trash-has-same-name-ticket.md).

## Cause

`deleteChildSpan` classifies the File as `MoveToTrash`. `buildTrashRenameOps` emits `Op.SetName` because `GraphQuery.ownedNameTaken` is true for that name under `Graph.trashId`.

A Parsed File applies as Changed. The previous File stays Owned under TRASH with its name. The incoming File becomes `notes1.txt`.

An Unparsed File applies as Invalid. A PullingFile File applies as Invalid. The message is `operation cannot modify an unparsed document; parse it first`.

A plan that removes the previous File from TRASH and keeps the incoming name leaves the previous Node in `graph.nodes`. `node.owner` stays `Graph.trashId`. `NodeDesktopPath.expandedPathForNodeId` returns `//TRASH/notes.txt`. `DocumentPathMove.planPathMovesBetweenGraphs` emits the incoming move `//home/notes.txt` to `//TRASH/notes.txt`. The move list for the previous File is empty. `DocumentPersistChange.validatePathMoves` returns Error `disk path already exists: <dataDir>/TRASH/notes.txt`. `executePathMove` calls that same destination check.

## Files and functions

- `deleteChildSpan` in `src/Client/UpdateOps.fs` calls `classifyDeleteForChildSpan` and `planDeleteChildSpan`.
- `buildTrashRenameOps` and `hardDeleteSubtreePlan` in `src/Shared/ViewModelDeleteOps.fs`.
- `GraphQuery.ownedNameTaken` and `GraphQuery.unusedOwnedName` in `src/Shared/GraphQuery.fs`. `unusedOwnedName` yields `notes1.txt`.
- `Op.applyAllowing` in `src/Shared/History.fs`.
- `GraphBuild.applyOwnerField` in `src/Shared/GraphBuild.fs`.
- `DocumentPathMove.planPathMovesBetweenGraphs` in `src/Shared/DocumentPathMove.fs`.
- `validateDestinationAvailable`, `validatePathMoves`, and `executePathMove` in `src/Server/DocumentPersistChange.fs`.

## Smallest fix

- In `ViewModelDeleteOps`, a MoveToTrash File whose lowercase name `ownedNameTaken` reports under `Graph.trashId` plans `hardDeleteSubtreePlan` for that Owned TRASH File. That TRASH removal runs before the TRASH append. The incoming File keeps its name. The TRASH append old span is the child list after that removal.
- When several MoveToTrash Files in one plan share that name, the first File keeps the name. Each later File takes its name from `buildTrashRenameOps`.
- A MoveToTrash node outside this File case still uses `buildTrashRenameOps`. The Directory names stay `docs` and `docs1`.
- In `DocumentPersistChange`, a File the pre Graph owned under TRASH, and that the post `ownerParentByChild` omits, loses its disk file as part of placing the incoming File at that path. The signal is that ownership. `expandedPathForNodeId` still returns the TRASH path.
- `validatePathMoves` accepts that destination. `executePathMove` puts the incoming File at that path. A File the post Graph still owns keeps its disk file.

## Evidence

The probe calls `classifyDeleteForChildSpan` and `planDeleteChildSpan` for a Workspace `home` File `notes.txt` while TRASH already owns `notes.txt`. `ownedNameTaken` is true.

- Parsed (`DocumentStateEnum.Current`): action `MoveToTrash`. The ops are a workspace Replace, `SetName notes.txt -> notes1.txt`, and a TRASH append of both Files. Apply is Changed. TRASH owns `notes.txt` and `notes1.txt`.
- Unparsed: the same ops. Apply is Invalid with `operation cannot modify an unparsed document; parse it first`.
- PullingFile: the same ops and the same Invalid message.
- `ChildListWire.removeIndices` of the TRASH child: the Node stays in `graph.nodes`, `ownerParentByChild` omits it, `node.owner` is `Graph.trashId`, the path is `//TRASH/notes.txt`, and the move list is empty.
- The disk write puts the previous File at `<dataDir>/TRASH/notes.txt` and the incoming File at `<dataDir>/home/notes.txt`.
- The current plan validates as Ok. The incoming name is `notes1.txt`.
- The replacement plan keeps `notes.txt`. `validatePathMoves` returns `disk path already exists: <dataDir>/TRASH/notes.txt`. The only move is `//home/notes.txt` to `//TRASH/notes.txt`.

`scripts/agent-test.sh --filter "FullyQualifiedName~probe trash same name delete" shared` passed 1. `scripts/agent-test.sh --filter "FullyQualifiedName~probe trash same name disk" server` passed 1. The probes are absent from the tree.
