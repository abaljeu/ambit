Check: pass

The cause of the reload alert differs from the File-only gate in [03 — Delete succeeds when trash has a same-named file](03-delete-when-trash-has-same-name-ticket.md). The empty File takes the File purge branch when its TRASH twin's Header is in the client Graph. The alert is the plan that runs when that Header is absent.

## Cause

[ ] The empty File in this trace is a File with `Filename.Ok "notes.txt"`, document state Unparsed, and text `""`.
[ ] `deleteChildSpan` in `src/Client/UpdateOps.fs` calls `classifyDeleteForChildSpan`, then `planDeleteChildSpan`, then `applyAndPost`.
[ ] `classifyDeleteForChildSpan` returns `MoveToTrash`.
[ ] `isFileNode` in `src/Shared/ViewModelDeleteOps.fs` matches `Special File`.
[ ] `claimTrashFileName` calls `trashFileWithName` only when that File's Header is present and the lowercase name is free in this plan.
[ ] `trashFileWithName` reads `GraphQuery.ownedArtifactsInUniquenessScope` and keeps a child only when `Map.tryFind` returns a File Header whose `Filename.Ok` matches.
[ ] `Api.getState` in `src/Server/Api.fs` serves `BootstrapScope.RootClosure` as `ResidentProjection.visibleClosureGraph`.
[ ] `loadedParentIds` includes `Graph.trashId`. `wantAnswer` returns the TRASH child ids and the TRASH Header. A TRASH child's Header is in that package only when the child is the Zoom node or a Zoom ancestor.
[ ] The client TRASH list is Loaded and contains the occupant id. The occupant Header is absent. `ownedNameTaken` uses the same Header skip, so `buildTrashRenameOps` emits no `Op.SetName`.
[ ] `trashPhaseOps` then emits the workspace removal and `buildTrashOp`. The TRASH removal is absent.
[ ] `applyAndPost` applies that plan on the client Graph. The result is Changed.
[ ] `ChangeValidation.applyOps` on the server Graph, which has the Header, reaches `GraphMutate.replace`. The full-list Replace matches on child ids. `siblingOwnedNameConflict` fails.
[ ] `formatNameConflict` returns `name conflict: 'notes.txt' under 'TRASH' (00000001)`. `SyncRiskAlert.serverRejectedAlertText` adds the reload sentence. The parent label is the TRASH `Filename`, `TRASH`.

## File branch when the Header is present

[ ] The same empty File, with both Headers in the Graph, plans the TRASH removal. Apply is Changed. The previous File leaves TRASH. The incoming File keeps `notes.txt`.
[ ] `releaseReplaceAllowed` skips a Replace whose parent is the Unparsed File. The TRASH removal's parent is TRASH. TRASH is a Current Directory. The removal stays in the plan.
[ ] `Filename` compare uses `ToLowerInvariant` in `trashFileWithName` and in `nameLowerOk`.

## Running build

[ ] Commit `05aa4b41` (2026-12-12 11:20:42 -0500) is 721 — Delete succeeds when trash has a same-named file. This tree contains that commit. The absent-Header plan still returns the name conflict.
[ ] `window.__PAGE_BUILD__` is the newest wwwroot file time from `RouteAppShell.pageArtifactUtc`, shown in America/Toronto. `window.__BUILD__` is the later of the server assembly time and that page time, frozen at process start.
[ ] A page time before 2026-12-12 11:20:42 ET is a build from before `05aa4b41`.
[ ] With both Headers loaded, a build before that commit renames a Current File (`notes.txt` to `notes1.txt`) and refuses an Unparsed File with `operation cannot modify an unparsed document; parse it first`. A build that contains the commit keeps the name and drops the previous File.

## Server check when the purge is in the plan

[ ] `trashPhaseOps` order is renames, then `subtreeReleaseOps`, then `trashListAfterRelease`, then `buildTrashOp`. `Op.applyAll` applies that order. When the child ids match and the purged id is the server's `notes.txt`, apply is Changed.
[ ] `DocumentPersistChange.validateDestinationAvailable` returns `disk path already exists: {path}` after the Graph apply succeeds. The alert text is `formatNameConflict`.
[ ] A server Graph with the same child ids and a different surviving Header named `notes.txt` still returns name conflict. The client purge drops the id it named `notes.txt`. The server's other child keeps that Filename. The append then fails `siblingOwnedNameConflict`.
[ ] [11 — Type while others change](../../../client-never-fails/issues/11-type-while-others-change/11-type-while-others-change-ticket.md) posts `Op.SetText` from `commitTextEdit` through `RunEditCommit.commitTextOps`. `GraphMutate.setText` leaves `Filename` unchanged.
[ ] [23 — Confirmed-graph baseline](../../../client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) replays from `CatchUpBaseline.graph` in `SyncLogic.consumeCatchUpPoll`. That Graph is the client Graph. A TRASH Header the closure omitted stays absent.

## Fix

[ ] The client Graph holds a Header for each owned TRASH child before `planDeleteChildSpan`. `visibleClosureGraph` is the boot package that supplies those Headers. Each child's own child list stays Unloaded.
[ ] `Want.compose` requests an absent Header on the expanded walk. A folded TRASH stays omitted, so expansion is the wrong place to load these Headers.
[ ] `claimTrashFileName` and `trashFileWithName` release the owned TRASH Node for every incoming Node with `Filename.Ok`. The gate is that Filename. The incoming Node keeps its name.
[ ] A second Node in the same plan that claims the released name still uses `buildTrashRenameOps`.
[ ] `GraphMutate` stays the reject when the server Graph still owns that Filename after the removal.

## Evidence

[ ] `scripts/agent-test.sh --filter "FullyQualifiedName~probe empty File delete when the TRASH Header is absent" shared` passed 1.
[ ] The client half used `visibleClosureGraph` zoomed at the incoming File. The incoming Header was present. The TRASH Header was absent. The occupant id stayed in the TRASH child list. The plan had no `Op.SetName` and no TRASH removal. Client apply was Changed. Server apply was Invalid and the message contained `name conflict`, `notes.txt`, and `TRASH`.
[ ] The full-Graph half of that probe, both Headers present, was Changed. The incoming File kept `notes.txt`. The previous File left TRASH.
[ ] A second probe planned the purge, then applied those ops on a server Graph with the same child ids and another Header still named `notes.txt`. Client apply was Changed. Server apply was Invalid and the message contained `name conflict`.
[ ] The probes are absent from the tree.

## Reproduction

[ ] Build a server Graph where a Workspace owns an Unparsed File `notes.txt` with text `""`, and TRASH owns another Unparsed File `notes.txt`.
[ ] Set the client Graph to `ResidentProjection.visibleClosureGraph` with Zoom on the incoming File.
[ ] Call `classifyDeleteForChildSpan` and `planDeleteChildSpan` on the client Graph.
[ ] Apply those ops with `ChangeValidation.applyOps` on the client Graph, then on the server Graph.
[ ] Client result: Changed. Server result: `name conflict: 'notes.txt' under 'TRASH' (00000001)`.
