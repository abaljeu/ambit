# 03 — Delete succeeds when trash has a same-named file
**Status**: refactor
One job: A person Deletes a Node, moving that Node and any File Nodes or Directory Nodes owned below it into TRASH, and when TRASH already owns a colliding name (ignoring case), each colliding older TRASH Node has its disk file or directory deleted, its link and owned subtree unlinked for startup garbage collection, and the incoming Node and its named descendants keep their names.

Type: bug-fixing
Blockers: none

## Decisions

- Alan 2026-12-12: the purge-before-delete rule applies to every named Node, not only Files. When a Directory or any other named Node is moved to TRASH and TRASH already owns a Node of that name, the older Node in TRASH has its file deleted and its link (with its subtree) removed from TRASH, and the incoming Node keeps its name. No numbered rename (`docs` → `docs1`) for any named Node. This replaces the earlier Directory rename recorded with PR 721.
- Current gap: the landed implementation (PR 721) purges only when both the incoming Node and the TRASH occupant are Files. `claimTrashFileName` in `src/Shared/ViewModelDeleteOps.fs` checks `isFileNode`, and every other named Node still goes through `buildTrashRenameOps`. The purge is planned on the client only; the server has no purge-and-retry. When the client plan omits the purge, `GraphMutate` rejects the TRASH append with `name conflict: '<name>' under 'trash'` (`siblingOwnedNameConflict` / `artifactNameConflict`), and the client shows the reload alert. Alan hit that alert on 2026-12-12 deleting an item whose same-named occupant was already in TRASH. An empty File hits that alert while the occupant Header is absent from `visibleClosureGraph`. The File purge branch runs when that Header is present.
- Alan 2026-12-17, on Azure, after PR 730 (`a122acd5`): Delete of a File while TRASH already owns that name still shows the alert. The title is `Server rejected change`. The server message is `name conflict`. The record is [03 — Investigate 3](03-investigate-3.md).
- Alan 2026-12-17: when a Node is deleted, that Node moves to TRASH and corresponding files and directories under that Node move to TRASH. TRASH corresponds to a directory on disk, so name conflicts (ignoring case) for both direct named Nodes and File Nodes or Directory Nodes owned under a deleted Normal Node resolve the same way: delete each colliding older TRASH Node's disk file or directory and remove its link (leaving non-colliding siblings under an older Normal Node in TRASH intact) so the incoming Node and its named descendants keep their names.
- Alan 2026-12-12, after [[03-investigate-2.md]]: the server amends the change and accepts it. The server already has code that adds ops to a client's change request (not necessarily delete-specific; the build locates it), and that step adds the purge: when a TRASH append brings a named Node whose name an owned TRASH Node already has, the server adds ops that delete the older TRASH Node's file and remove the link from TRASH, and applies the change, instead of rejecting with `name conflict`. This replaces the investigation's fix direction of loading every TRASH child header into the client so the client plans the purge; the client need not see TRASH headers for the delete to succeed.

## Inputs

### Working

[x] `deleteChildSpan` in `src/Client/UpdateOps.fs` (lines 455–477) is the Delete command. It calls `ViewModelDeleteOps.classifyDeleteForChildSpan`, then `ViewModelDeleteOps.planDeleteChildSpan`, then `applyAndPost`.
[x] `classifyDeleteAtIndices` in `src/Shared/ViewModelDeleteOps.fs` (lines 416–419) sets `DeleteAction.MoveToTrash` when the selected child is the Owned appearance, the owner is outside TRASH, and there is no other occurrence. `classifyDeleteForSelection` (lines 82–84) has the same arm. `planDeleteOps` uses that classifier.
[x] `buildTrashOp` in `src/Shared/ViewModelDeleteOps.fs` (lines 294–307) appends `ChildNode.owner` under `Graph.trashId` through `ChildListWire.append`. `trashPhaseOps` (lines 310–314) orders renames, then `subtreeReleaseOps`, then the TRASH removal, then that append. `planFromClassified` (lines 447–468) orders promote, then remove, then `trashPhaseOps`, then hard-delete. `planDeleteChildSpan` calls `planFromClassified`.
[x] `buildTrashRenameOps` in `src/Shared/ViewModelDeleteOps.fs` (lines 175–187) calls `GraphQuery.unusedOwnedName` for `Graph.trashId`. When the returned name differs from the node name, the plan emits `Op.SetName` on the incoming node.
[x] `GraphQuery.unusedOwnedName` in `src/Shared/GraphQuery.fs` (lines 196–221) has type `Graph -> NodeId -> string -> Set<string> -> string`. It skips a lowercase name that `ownedNameTaken` or a direct Owned sibling already has. `ownedNameTaken` (lines 168–179) has type `Graph -> NodeId -> NodeId option -> string -> bool`.
[x] `Op.applyAllowing` in `src/Shared/History.fs` (lines 405–409) returns Invalid with `operation cannot modify an unparsed document; parse it first` (lines 210–211) when `isBlockedByInaccessibleDocument` is true. For `Op.SetName` that predicate (lines 304–308) is true when the node belongs to an Unparsed or PullingFile document. `DocumentPartition.isDocumentRootNode` is true for a File, so the File is its own document root.
[x] `GraphMutate.replace` in `src/Shared/GraphMutate.fs` (lines 372–382) returns Error `name conflict: '<name>'` when an introduced Owned child repeats a sibling name or an artifact-directory name. The checks are `GraphQuery.siblingOwnedNameConflict` and `GraphQuery.artifactNameConflict`. `ChangeValidation.validateOwnershipForOps` in `src/Shared/ChangeValidation.fs` (lines 253–266) returns `invalid ownership semantics: duplicate name '<name>' in artifact directory` for that artifact clash.
[x] `DocumentPathMove.planPathMovesBetweenGraphs` in `src/Shared/DocumentPathMove.fs` (lines 59–70) emits a move only when the node has a path in the pre Graph and a different path in the post Graph. A node the post Graph drops emits no disk delete.
[x] `ChildListWire.removeIndices` on the TRASH child leaves the File in `graph.nodes`. `ownerParentByChild` omits that File. `node.owner` stays `Graph.trashId`.
[x] `NodeDesktopPath.expandedPathForNodeId` then returns `//TRASH/notes.txt` for a File named `notes.txt`. `DocumentPathMove.planPathMovesBetweenGraphs` emits an empty move list for that removal.
[x] `DocumentPersistChange.validateDestinationAvailable` in `src/Server/DocumentPersistChange.fs` (lines 161–173) returns Error `disk path already exists: {newFullPath}` when the destination path exists and differs from the source. `validatePathMoves` calls it. `FileAgent.validatePostChange` in `src/Server/Core/FileAgent.fs` calls `validatePathMoves` for a persisted change. `DbAgentPost.validatePostChange` in `src/Server/Core/DbAgentPost.fs` calls it when `liveSaveDataDir` is `Some`.
[x] `hardDeleteSubtreePlan` in `src/Shared/ViewModelDeleteOps.fs` (lines 97–131) is the permanent-delete plan. `DeleteAction.HardDeleteSubtreeInTrash` is the action when the Owned appearance is already under TRASH and has no other occurrence (`classifyDeleteAtIndices`, lines 412–413).
[x] ``planDeleteOps second Directory with same name as one already in TRASH applies`` in `tests/Shared.Tests/DeleteOpsTests.fs` moves a second Directory named `docs` to TRASH. The older Directory leaves TRASH. The incoming Directory keeps `docs`. The apply result is Changed.
[x] `readAllDocuments` in `src/Server/DocumentPersistChange.fs` stores a discovered File body as an Unparsed stub until Parse. `Op.NewSpecialNode` apply in `src/Shared/History.fs` stores `documentState = Current`.
[x] `Api.getState` in `src/Server/Api.fs` serves `BootstrapScope.RootClosure` as `ResidentProjection.visibleClosureGraph` in `src/Shared/ResidentProjection.fs`. `loadedParentIds` includes `Graph.trashId`. `wantAnswer` returns the TRASH child ids and the TRASH Header. A TRASH child's Header is included only when that child is the Zoom node or a Zoom ancestor.
[x] `claimTrashNodeName` returns no release when the occupant Header is absent. `trashNodeWithName` skips a TRASH child whose Header is absent. The plan then has no `Op.SetName` and no TRASH removal. `buildTrashOp` appends the incoming Node.
[x] `ChangeValidation.applyOps` on the server Graph returns `name conflict: '<name>' under 'TRASH'` from `GraphMutate.formatNameConflict` when that append meets a Header the client Graph omitted and the posted TRASH Children equal the server Children. `ChangeAmendment.applyPosted` then adds the purge and accepts the change. The record is [03 — Investigate 2](03-investigate-2.md).
[x] `ChangeAmendment.tryAmendTrashName` returns that same `name conflict` message when the posted TRASH Children are a proper prefix of the server Children, a different order, or a list that omits the older Owned Node. `amended` is false. `trashOccupantIds` returns an empty list when `introducedReplaceChildren` marks the older Owned Node and the incoming Node as introduced. `tryAmendReplace` sends `old span does not match` through `ChildListMerge.resolve`, and `applyReplacement` then returns `name conflict` from `Op.apply`. The record is 03 — Investigate 3.
[x] `GraphQuery.artifactNameConflict` in `src/Shared/GraphQuery.fs` and `GraphMutate.replace` in `src/Shared/GraphMutate.fs` inspect only direct `introduced` children and skip `GraphQuery.ownedArtifactsInDirectory` below an introduced `Normal Node`; `ViewModelDeleteOps.claimTrashNodeName` in `src/Shared/ViewModelDeleteOps.fs` checks only the deleted root Node's `Filename` and `trashNodeWithName` returns only the first matching occupant.
[x] `DocumentPersistChange.vacatedTrashFilePaths` and `deleteVacatedFile` in `src/Server/DocumentPersistChange.fs` vacate only `Special File` paths and check `File.Exists newFullPath`, leaving a colliding `Special Directory` or differently cased `TRASH` file unvacated on disk and allowing `withoutOmittedTrashFiles` to miss omitted descendants inside a released `TRASH` Directory.

### Reference

[x] [Bug-fix sequence](plan/context/bug-fix-sequence.md) is this ticket's sequence. Investigate is the first step.
[x] [Glossary](GLOSSARY.md) gives TRASH, File, Owned, and Children.
[x] Alan's supposition: the previously trashed File of that name is permanently deleted, and the incoming File keeps its name.
[x] [Size limit](plan/context/size-limit.md) caps each build at 8 source files and 4 tests. This build changes 5 source files (`GraphQuery.fs`, `GraphMutate.fs`, `ViewModelDeleteOps.fs`, `ChangeAmendment.fs`, and `DocumentPersistChange.fs`) and adds 4 tests across `ChangeAmendmentTests.fs`, `DeleteOpsTests.fs`, and `DocumentPersistChangeTests.fs`.

## Do not load

[x] Closed: Directory rename. ``planDeleteOps second Directory with same name as one already in TRASH applies`` keeps `docs` on the incoming Directory. The older Directory leaves TRASH.
[x] Closed: [01 — Delete of any Ref succeeds](plan/delete-ref/issues/01-delete-any-ref-succeeds.md) and [02 — Delete of an Owned Node that has a self-Ref hangs](plan/delete-ref/issues/02-delete-owned-self-ref-hangs.md).
[x] Closed: [08 — Amend a change conflict before the graph is stored](plan/node-move-disk/issues/08-amend-a-change-conflict-before-the-graph-is-stored/08-amend-a-change-conflict-before-the-graph-is-stored-ticket.md). That ticket renames the incoming node and leaves the file already at the destination.
[x] Closed: the Unparsed-document gate in `Op.applyAllowing`. This plan emits no `Op.SetName` on the incoming File when a TRASH File already has that name.
[x] Closed: two Files of one name in the same Delete span. The reserved rename in `buildTrashRenameOps` stays for that second File.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Change the MoveToTrash plan in `ViewModelDeleteOps` for a File whose lowercase name `ownedNameTaken` reports as taken under `Graph.trashId`. Plan `hardDeleteSubtreePlan` for that Owned TRASH File, and run that TRASH removal before the TRASH append. The incoming File keeps its name. The TRASH append's old span is the child list after that removal. When several MoveToTrash Files in one plan share that taken name, the first File keeps the name and plans that hard-delete. Each later File takes its name from `buildTrashRenameOps`. A MoveToTrash node outside this File case still uses `buildTrashRenameOps`.
3. [x] Change `DocumentPersistChange` so a File the pre Graph owned under TRASH, and that the post `ownerParentByChild` omits, loses its disk file as part of placing the incoming File at that path. Ownership is the signal. `NodeDesktopPath.expandedPathForNodeId` still returns that TRASH path after the child removal. `validatePathMoves` accepts that destination. `executePathMove` puts the incoming File at that path. A File the post Graph still owns keeps its disk file.
4. [x] Add the tests named in Outputs.
5. [x] In `ChangeAmendment.applyPosted`, when a Replace under `Graph.trashId` fails with `name conflict`, add ops that permanently delete the older owned TRASH Node of that name, then apply the append. The incoming Node keeps its name. The removal is its own op, and the append follows it.
6. [x] `claimTrashNodeName` releases the owned TRASH Node for every MoveToTrash Node with `Filename.Ok` when that Header is loaded. The incoming Node keeps its name. A second Node in the same plan that claims the released name still uses `buildTrashRenameOps`.
7. [x] In `GraphQuery` and `GraphMutate`, include owned artifacts reachable through introduced Owned `Normal Node`s (via `GraphQuery.ownedArtifactsInDirectory`) in `artifactNameConflict` and `GraphMutate.replace` conflict detection and naming.
8. [x] In `ViewModelDeleteOps` and `ChangeAmendment.applyPosted`, collect every matching older Owned TRASH Node (direct or nested under a `Normal Node` in TRASH) for each incoming lowercase name — both direct Owned TRASH children and artifacts owned under incoming `Normal Node`s. On a Replace under `Graph.trashId` whose message is `name conflict` or `old span does not match`, derive incoming additions from `ChildListMerge.diff`, release every colliding older TRASH subtree, drop removed and colliding direct TRASH children from the Server's current Children, and append the incoming Nodes while preserving `ChildListMerge.resolve` for non-incoming child-list merges.
9. [x] In `DocumentPersistChange`, vacate omitted TRASH File Nodes and Directory Nodes on disk by their pre-Graph full paths (deleting both differently cased files and recursive directory trees) and exclude every unlinked pre-Graph TRASH document root from post-move document writes.

## Outputs

[x] `src/Shared/ViewModelDeleteOps.fs` — permanent delete of the previous TRASH File, incoming File name unchanged.
[x] `src/Server/DocumentPersistChange.fs` — that previous File's disk path holds the incoming File after a successful Delete.
[x] `tests/Shared.Tests/DeleteOpsTests.fs` — ``Delete of an Unparsed File succeeds when TRASH has that File name``. The apply result is Changed. The previous File is absent. The incoming File is Owned under TRASH and keeps its name.
[x] `tests/Shared.Tests/DeleteOpsTests.fs` — ``Delete of a File keeps its name when TRASH has that File name``. Same outcome for a Current File.
[x] `tests/Server.Tests/DocumentPersistChangeTests.fs` — ``Delete replaces the previous TRASH file on disk``. `validatePathMoves` accepts the move. After execute, the disk path has the incoming File and the previous File is absent from the Graph.
[x] ``Delete of an Unparsed File succeeds when TRASH has that File name`` calls `ViewModelDeleteOps.planDeleteOps` with `ViewModelDeleteOps.classifyDeleteForSelection` and applies through `SpecialNodeTestHelpers.applyChange`. It asserts `ApplyResult.Changed`, the previous File is omitted from `ownerParentByChild` and from TRASH Children, and the incoming File stays Unparsed and Owned under `Graph.trashId` with the same name.
[x] ``Delete of a File keeps its name when TRASH has that File name`` uses that same seam for a Current File and asserts the incoming File keeps its name under `Graph.trashId`.
[x] ``Delete replaces the previous TRASH file on disk`` builds the graphs through `ViewModelDeleteOps.planDeleteChildSpan` and `SpecialNodeTestHelpers.applyChange`, then calls `DocumentPersistChange.validatePathMoves` and `DocumentPersistChange.persistGraphChange`. It asserts `Ok ()`, the TRASH path contains the incoming body, and the previous File is omitted from `ownerParentByChild` and from TRASH Children.
[x] `src/Shared/ChangeAmendment.fs` — `applyPosted` adds ops that permanently delete the older TRASH Node and accepts the change. The incoming Node keeps its name.
[x] `src/Shared/ViewModelDeleteOps.fs` — a MoveToTrash Node with `Filename.Ok` permanently deletes the older TRASH Node of that name when that Header is loaded. The incoming Node keeps its name.
[x] `tests/Shared.Tests/ChangeAmendmentTests.fs` — ``applyPosted deletes the older TRASH File and keeps the incoming name``. The client closure omits the occupant Header. `ChangeValidation.applyOps` is Invalid and the message contains `name conflict`. `applyPosted` is Changed and amended. The previous File is absent. The incoming File stays Unparsed, keeps `notes.txt`, and is Owned under TRASH.
[x] `tests/Shared.Tests/ChangeAmendmentTests.fs` — ``applyPosted deletes the older TRASH Directory and keeps the incoming name``. The incoming Directory keeps `docs`. The older Directory and its child leave ownership.
[x] `tests/Shared.Tests/DeleteOpsTests.fs` — ``planDeleteOps second Directory with same name as one already in TRASH applies`` keeps `docs` on the incoming Directory. The older Directory is absent from TRASH.
[x] `tests/Shared.Tests/ChangeAmendmentTests.fs` — ``applyPosted rejects a name conflict outside TRASH``. `amended` is false. The result is Invalid and the message contains `name conflict`.
[x] `src/Shared/GraphQuery.fs` and `src/Shared/GraphMutate.fs` — `artifactNameConflict` and `GraphMutate.replace` detect and name artifact collisions introduced beneath an Owned `Normal Node`.
[x] `src/Shared/ViewModelDeleteOps.fs` and `src/Shared/ChangeAmendment.fs` — client planning and `applyPosted` release all colliding older TRASH occupants for direct named Nodes and named artifacts under deleted `Normal Node`s across equal, prefix, reordered, and omitted-occupant TRASH child lists.
[x] `src/Server/DocumentPersistChange.fs` — disk path validation and execution vacate omitted TRASH files (regardless of case) and directories on disk and skip writing unlinked TRASH subtree roots.
[x] `tests/Shared.Tests/ChangeAmendmentTests.fs` — ``applyPosted amends stale TRASH Replace on prefix reorder omit and duplicate`` posts Delete closures whose TRASH Children are a proper prefix, reordered, omitting the occupant, or facing two same-named occupants, plus a non-colliding stale removal, and asserts `ApplyResult.Changed` with `amended` true and incoming name preserved.
[x] `tests/Shared.Tests/ChangeAmendmentTests.fs` — ``applyPosted purges TRASH twins of artifacts under a deleted Normal Node`` deletes an unnamed `Normal Node` owning a File Node and Directory Node against unloaded direct and Normal-nested TRASH twins, asserting `ChangeValidation.applyOps` returns `name conflict` and `applyPosted` unlinks only the colliding occupants while keeping incoming names.
[x] `tests/Shared.Tests/DeleteOpsTests.fs` — ``planDeleteOps Normal Node with named artifacts releases TRASH twins`` plans Delete with loaded direct and Normal-nested TRASH twins through `classifyDeleteForSelection` and `planDeleteOps`, asserting `ApplyResult.Changed`, colliding occupants unlinked, and incoming names unchanged.
[x] `tests/Server.Tests/DocumentPersistChangeTests.fs` — ``Delete replaces colliding TRASH directory and Normal-wrapped file on disk`` runs `planDeleteChildSpan`, `validatePathMoves`, and `persistGraphChange` against a differently cased TRASH file and a populated TRASH directory on disk, asserting `Ok ()` and verifying only incoming contents remain on disk.

## Stop when

[x] Rewrite `03-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the fix needs a file outside Inputs.
[ ] Stop when a named Node moves to TRASH under a numbered name while TRASH already owned that name.
[ ] Stop when hard-delete emits a Replace whose parent is an Unparsed document.
[ ] Stop when a successful Delete would remove a disk file that the post Graph still has.
[ ] Stop when the incoming named Node's name changes.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``Delete of an Unparsed File succeeds when TRASH has that File name``
  - `tests/Shared.Tests`: ``Delete of a File keeps its name when TRASH has that File name``
  - `tests/Server.Tests`: ``Delete replaces the previous TRASH file on disk``
  - `tests/Shared.Tests`: ``planDeleteOps second Directory with same name as one already in TRASH applies``
  - `tests/Shared.Tests`: ``applyPosted amends stale TRASH Replace on prefix reorder omit and duplicate``
  - `tests/Shared.Tests`: ``applyPosted purges TRASH twins of artifacts under a deleted Normal Node``
  - `tests/Shared.Tests`: ``planDeleteOps Normal Node with named artifacts releases TRASH twins``
  - `tests/Server.Tests`: ``Delete replaces colliding TRASH directory and Normal-wrapped file on disk``
[x] All executed tests pass.
[x] Rewrite `03-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
