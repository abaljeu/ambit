## Signatures

[ ] `LazyLoadReconciliation.ChangedPath` is `Added of string | Deleted of string | Renamed of string * string | Modified of string` in `src/Shared/dotnet/LazyLoadReconciliation.fs`.
[ ] `LazyLoadReconciliation.containingDirectoryIds` is `Graph -> string -> LazyLoadReconciliation.ChangedPath list -> Result<NodeId list, string>` in `src/Shared/dotnet/LazyLoadReconciliation.fs`.
[ ] `LazyLoadReconciliationReport.Report` holds `ops`, `failures`, `unparsedIds`, `parsedDirIds`, `renamedReceivedIds`, and `containingDirIds` in `src/Shared/dotnet/LazyLoadReconciliationReport.fs`.
[ ] `LazyLoadReconciliationReport.planReceivedFiles` is `Graph -> string -> LazyLoadReconciliation.ChangedPath list -> Map<string, string> -> Result<Report, string>` in `src/Shared/dotnet/LazyLoadReconciliationReport.fs`.
[ ] `ActorChanges` holds `postChanges`, `graphAtEvent`, `loadNode`, `postNotice`, `eventsSince`, and `postGraphOnly` in `src/Shared/History.fs`.
[ ] `GithubTransportActor.WorkspaceTarget` is `{ changes: ActorChanges; dataDir: string; workspaceId: NodeId }` in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.LockedWorkspace` is `{ graph: Graph; workspaceId: NodeId; root: string }` in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.markChanged` is `WorkspaceTarget -> string -> LazyLoadReconciliation.ChangedPath list -> Async<Result<Failure list, string>>` (private) in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.finishLoadOn` is `WorkspaceTarget -> string -> LazyLoadReconciliation.ChangedPath list -> Async<Result<unit, string>>` (private) in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.lockMergeAndMark` is `GithubTransportGit -> LockedWorkspace -> WorkspaceTarget -> WorkspaceTrackedBranch -> Async<Result<Failure list, string>>` in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.commitFetchAndMark` is `GithubTransportGit -> LockedWorkspace -> WorkspaceTarget -> string -> Async<Result<WorkspaceTrackedBranch * string, string>>` (private) in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.finishLoadPull` is `LazyLoadReconciliationServer.WorkspaceReconcile -> NodeId -> LazyLoadReconciliation.ChangedPath list -> Async<Result<unit, string>>` in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.runLoad` is `GithubTransportActorDependencies -> string -> CoreChangesDoor -> NodeId -> string -> Async<Result<unit, string>>` in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.runSave` is `GithubTransportActorDependencies -> string -> CoreChangesDoor -> NodeId -> Async<Result<unit, string>>` in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.runSaveBody` is `string -> GithubTransportActorDependencies -> NodeId -> ActorChanges -> Async<Result<unit, string>>` (private) in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.runSaveAfterPersist` is `GithubTransportActorDependencies -> string -> ActorChanges -> LockedWorkspace -> Async<Result<unit, string>>` (private) in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.saveFetched` is `string -> GithubTransportGit -> ActorChanges -> LockedWorkspace -> Async<Result<unit, string>>` (private) in `src/Server/GithubTransportActor.fs`.
[ ] `LazyLoadReconciliationServer.WorkspaceReconcile` is `{ handle: CoreChangesDoor; dataDir: string; workspaceLabel: string }` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `LazyLoadReconciliationServer.reconcileReceivedFiles` is `WorkspaceReconcile -> LazyLoadReconciliation.ChangedPath list -> Async<Result<Failure list, string>>` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `LazyLoadReconciliationServer.reconcileFromChanges` is `ActorChanges -> string -> string -> LazyLoadReconciliation.ChangedPath list -> Async<Result<Failure list, string>>` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `CoreDoor.actorChanges` is `CoreChangesDoor -> ActorChanges` in `src/Server/Core/CoreDoor.fs`.

## Match sites

[ ] `GithubTransportActor.saveActorFunction` calls `runSaveBody` through `actorFunction` in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.runSave` calls `runSaveBody` with `CoreDoor.actorChanges door` in `src/Server/GithubTransportActor.fs`.
[ ] `runSaveBody` calls `persistFocusWhenNotOrdinary`, then `readSaveWorkspace`, then `runSaveAfterPersist` on `Ok (Some place)` in `src/Server/GithubTransportActor.fs`.
[ ] `runSaveAfterPersist` matches `gitRemoteArm` to `GitRemoteArm.Remote`, `GitRemoteArm.Neither`, or `Error message` in `src/Server/GithubTransportActor.fs`.
[ ] `runSaveAfterPersist` calls `saveFetched` on the Remote arm in `src/Server/GithubTransportActor.fs`.
[ ] `saveFetched` builds a `WorkspaceTarget` from `focusChanges`, then calls `commitFetchAndMark`, then `pushAfterMark` on success in `src/Server/GithubTransportActor.fs`.
[ ] `commitFetchAndMark` calls `commitInLock`, then `git.fetchTracked`, then returns tracked and fetch output in `src/Server/GithubTransportActor.fs`.
[ ] `lockMergeAndMark` calls `mergeLocked`, then `markChanged` with `reconcileLabel locked` and `changedPaths heads locked.root` under `NodeLockPool.withLockAsync` in `src/Server/GithubTransportActor.fs`.
[ ] `markChanged` calls `LazyLoadReconciliationServer.reconcileFromChanges` with `target.changes`, `target.dataDir`, `label`, and `changedPaths` in `src/Server/GithubTransportActor.fs`.
[ ] `changedPaths` calls `WorkspaceGit.changedPathsBetween` when both merge heads resolve in `src/Server/GithubTransportActor.fs`.
[ ] `GithubTransportActor.loadActorFunction` calls `runLoadBody` in `src/Server/GithubTransportActor.fs`.
[ ] `runLoadBody` calls `runGitOrNeither` when `readWorkspace workspaceFromFocus` returns a work tree in `src/Server/GithubTransportActor.fs`.
[ ] `runGitOrNeither` calls `runLoadOn` on the Remote arm in `src/Server/GithubTransportActor.fs`.
[ ] `runLoadOn` calls `commitFetchAndMark`, then `startParse` on success in `src/Server/GithubTransportActor.fs`.
[ ] `finishLoadPull` calls `finishLoadOn` with `CoreDoor.actorChanges workspace.handle` in `src/Server/GithubTransportActor.fs`.
[ ] `finishLoadOn` calls `markChanged`, then `startParse` on success in `src/Server/GithubTransportActor.fs`.
[ ] `pushAfterMark` calls `startParse`, then `git.pushTracked` on success in `src/Server/GithubTransportActor.fs`.
[ ] `reconcileFromChanges` calls `reconcileWith` with `changesCaps changes ServerRunRegistry.afterSlice` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `reconcileReceivedFiles` calls `reconcileWith` with `doorCaps workspace.handle` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `reconcileWith` calls `reconcileListed LazyLoadReconciliationReport.planReceivedFiles` after `caps.graphAtEvent` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `reconcileListed` calls `postReconcileReport` on a successful `plan` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `postReconcileReport` calls `postBeforeChange`, optional `postChangeOrders`, then `postAfterChange` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `postAfterChange` calls `postContainerUnparsed` on `childContainerIds report renamedDirIds`, then `postCurrentUnparsed` on `report.unparsedIds`, then `Notice.NodeParsed` for loaded directories in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `postContainerUnparsed` matches each id to a node and posts `Notice.NodeUnparsed` when `documentStateEnum` is not `PullingFile` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `childContainerIds` filters `report.containingDirIds` to ids not in `loadedDirectoryIds` in `src/Server/LazyLoadReconciliationServer.fs`.
[ ] `planReceivedFiles` calls `planChangedPathsWithArtifacts`, then `containingDirectoryIds`, then merges `renamedFileUnparsedOps` into `ops` and `unparsedIds` in `src/Shared/dotnet/LazyLoadReconciliationReport.fs`.
[ ] `containingDirectoryIds` maps each change through `changedFileParents` and `nearestExistingDirectory` in `src/Shared/dotnet/LazyLoadReconciliation.fs`.
[ ] `changedFileParents` returns parent part lists for `Added`, `Deleted`, and `Renamed`, and returns `[]` for `Modified` in `src/Shared/dotnet/LazyLoadReconciliation.fs`.
[ ] `changesCaps.postNotice` and `doorCaps.postNotice` route to `changes.postNotice` and `CoreMailboxApi.postNotice door.host` respectively in `src/Server/LazyLoadReconciliationServer.fs`.

## Existing tests

[ ] `git Save pull marks a received file Unparsed before push` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` calls `GithubTransportActor.runSave` with a stub pull that adds `docs/extra.txt`, and asserts the new file is `ParseState.Unparsed` inside the stub `pushTracked` callback before push runs.
[ ] `git Load pull marks a received file and its directory Unparsed` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` calls `GithubTransportActor.runLoad` with the same stub pull helper and only asserts `Ok` from the actor, with no graph parse-state checks.
[ ] `fetch completes before the workspace lock then the pull merges and marks` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` calls `GithubTransportActor.lockMergeAndMark` and asserts a `postNotice` ran under the workspace lock during merge-and-mark.
[ ] `git Load and git Save wait while the Workspace lock is held` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` exercises `runLoad` and `runSave` lock ordering with stub git and does not assert pull mark rules.
[ ] `git pull add marks the containing directory Unparsed` in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` calls `LazyLoadReconciliationServer.reconcileReceivedFiles` with `Added "docs/extra.txt"` and asserts workspace child names only, not Directory parse state.
[ ] `git pull marks received files at any depth and does not discover` in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` calls `reconcileReceivedFiles` with Modified paths and asserts received files are Unparsed while the containing `docs` Directory stays Current.
[ ] `received file add marks the containing directory Unparsed` in `tests/Shared.Tests/LazyLoadReconciliationTests.fs` calls `planReceivedFiles` and asserts `containingDirIds` and expected `Notice.NodeUnparsed` for the container before apply.
[ ] `received file removal marks the containing directory Unparsed` in `tests/Shared.Tests/LazyLoadReconciliationTests.fs` plans a Deleted path and asserts container `Notice.NodeUnparsed`.
[ ] `received file rename marks both directories Unparsed` in `tests/Shared.Tests/LazyLoadReconciliationTests.fs` plans a Renamed path and asserts two container notices.
[ ] `received file modification leaves the containing directory Current` in `tests/Shared.Tests/LazyLoadReconciliationTests.fs` plans a Modified path and asserts empty `containingDirIds` and Current directory after ops.
[ ] `git load reconcile leaves an Unparsed parent Unparsed without NodeParsed` in `tests/Server.Tests/NodeEventExpandTests.fs` calls `pullReceived` (wrapper over `reconcileReceivedFiles`) for `Added "docs/extra.txt"` and asserts no `Notice.NodeParsed` on the parent Directory.
[ ] `git Load reconcile posts NodeUnparsed then the Change then NodeParsed` in `tests/Server.Tests/NodeEventExpandTests.fs` exercises directory-file Modified plus child Added paths through `pullReceived` and checks notice order.
[ ] `persist of an existing member file leaves the Directory parse status` in `tests/Server.Tests/DocumentPersistChangeTests.fs` calls `DocumentPersistChange.persistNode` and asserts the enclosing Directory parse state is unchanged ([17 — Saving a member file marks its Directory Unparsed](../issues/17-saving-a-member-file-marks-its-directory-unparsed/17-saving-a-member-file-marks-its-directory-unparsed-ticket.md)).
[ ] `persist of a new member file leaves the Directory parse status` in `tests/Server.Tests/DocumentPersistChangeTests.fs` covers a new owned file persist and asserts the Directory parse state is unchanged for [17 — Saving a member file marks its Directory Unparsed](../issues/17-saving-a-member-file-marks-its-directory-unparsed/17-saving-a-member-file-marks-its-directory-unparsed-ticket.md).

## Copy-from

[ ] `GithubTransportActor.markChanged` in `src/Server/GithubTransportActor.fs` is the shared pull mark entry both git Load (`lockMergeAndMark` from `runLoadOn`) and git Save Remote (`lockMergeAndMark` from `saveFetched`) already call.
[ ] `GithubTransportActor.finishLoadOn` in `src/Server/GithubTransportActor.fs` is the git Load follow-up that pairs the same `markChanged` with `startParse` and is used by `finishLoadPull` and `runNeither`.
[ ] `LazyLoadReconciliationServer.reconcileFromChanges` in `src/Server/LazyLoadReconciliationServer.fs` is what `markChanged` invokes with `LazyLoadReconciliationReport.planReceivedFiles`.
[ ] `LazyLoadReconciliationServer.reconcileReceivedFiles` in `src/Server/LazyLoadReconciliationServer.fs` is the Core-door twin git Load uses from `finishLoadPull` and from `NodeEventExpandTests.pullReceived`.

## implement

[ ] [18 — A Save's pull marks received files Unparsed](../issues/18-a-saves-pull-marks-received-files-unparsed/18-a-saves-pull-marks-received-files-unparsed-ticket.md) item **Received files marked** matches production wiring: Save Remote already reaches `reconcileFromChanges` through `saveFetched` → `commitFetchAndMark` → `lockMergeAndMark` → `markChanged`, the same chain as git Load `runLoadOn`.
[ ] [18 — A Save's pull marks received files Unparsed](../issues/18-a-saves-pull-marks-received-files-unparsed/18-a-saves-pull-marks-received-files-unparsed-ticket.md) item **Added and removed files mark the Directory** is implemented in `planReceivedFiles` and `postContainerUnparsed`, but no `GithubTransportActor.runSave` test asserts containing Directory parse state after a pull add or remove.
[ ] [18 — A Save's pull marks received files Unparsed](../issues/18-a-saves-pull-marks-received-files-unparsed/18-a-saves-pull-marks-received-files-unparsed-ticket.md) item **Renamed files mark both Directories** is implemented in `containingDirectoryIds` and `renamedFileUnparsedOps`, but no `runSave` integration test covers rename of a member file across two Directory nodes.
[ ] [18 — A Save's pull marks received files Unparsed](../issues/18-a-saves-pull-marks-received-files-unparsed/18-a-saves-pull-marks-received-files-unparsed-ticket.md) item **Modified files leave the Directory** is implemented by empty `containingDirIds` for `Modified` in `changedFileParents`, but no `runSave` integration test asserts the container stays Current when only content changes.
[ ] [18 — A Save's pull marks received files Unparsed](../issues/18-a-saves-pull-marks-received-files-unparsed-ticket.md) item **Notices stay on core** matches code: `reconcileFromChanges` posts through `changes.postNotice`, which `CoreDoor.actorChanges` binds to `CoreMailboxApi.postNotice door.host`.
[ ] [18 — A Save's pull marks received files Unparsed](../issues/18-a-saves-pull-marks-received-files-unparsed/18-a-saves-pull-marks-received-files-unparsed-ticket.md) item **Test** differs from the tree: only `git Save pull marks a received file Unparsed before push` covers Save pull marks, and it checks one received file, not Directory rules.
[ ] Save pull differs from git Load pull sequencing after mark: `pushAfterMark` runs `startParse` before `git.pushTracked`, while `runLoadOn` runs `startParse` immediately after `commitFetchAndMark` with no push; new Save tests should fix the observation point (push callback or post-`runSave` graph) so Directory state is not masked by later parse work.
[ ] A new test `git Save pull marks the containing Directory Unparsed for an added file` should call `GithubTransportActor.runSave` like the existing Save pull test, stub `pullTracked` to add a member file under a Current Directory, and read the graph in `pushTracked` (or after `runSave`) to assert that Directory node is `Unparsed`.
[ ] A new test `git Save pull marks the containing Directory Unparsed for a removed file` should use `runSave` with a stub pull that deletes a tracked member, seeded with a Current Directory and Current sibling file, and assert the Directory is `Unparsed` at the same public seam.
[ ] A new test `git Save pull marks both Directories Unparsed for a renamed member file` should use `runSave` with `Renamed` disk layout from the stub pull (or pre-seeded graph paths under two Directory nodes) and assert both enclosing Directory nodes are `Unparsed` before push.
[ ] A new test `git Save pull leaves the containing Directory Current for a modified member file` should use `runSave` with only a Modified member path, seed a Current Directory and Current file, and assert the Directory node stays `Current` while the file becomes `Unparsed` at the push seam.
[ ] [17 — Saving a member file marks its Directory Unparsed](../issues/17-saving-a-member-file-marks-its-directory-unparsed/17-saving-a-member-file-marks-its-directory-unparsed-ticket.md) requires `tests/Server.Tests/DocumentPersistChangeTests.fs` to keep passing; Save pull tests must not weaken persist-only Directory assertions.