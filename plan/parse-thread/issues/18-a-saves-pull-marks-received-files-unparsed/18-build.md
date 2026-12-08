# 18 — A Save's pull marks received files Unparsed build

Ticket: [18 — A Save's pull marks received files Unparsed](18-a-saves-pull-marks-received-files-unparsed-ticket.md)

## Pull mark

A Save with a remote uses the same pull mark as git Load. This build changes no file under `src/`.

[Git transport actor](../../../../src/Server/GithubTransportActor.fs) `runSave` calls `runSaveBody`. An ordinary focus skips persist. `runSaveAfterPersist` calls `saveFetched` on the remote arm. `saveFetched` calls `commitFetchAndMark`, then `pushAfterMark`.

`commitFetchAndMark` calls `commitFetched`, then `lockMergeAndMark`. `lockMergeAndMark` merges with `pullTracked`, then calls `markChanged` with the paths from `changedPaths`. `changedPaths` reads `WorkspaceGit.changedPathsBetween`.

`markChanged` calls [Lazy load reconciliation server](../../../../src/Server/LazyLoadReconciliationServer.fs) `reconcileFromChanges`. That plans with [Lazy load reconciliation report](../../../../src/Shared/dotnet/LazyLoadReconciliationReport.fs) `planReceivedFiles`.

## Directory rule

[Lazy load reconciliation](../../../../src/Shared/dotnet/LazyLoadReconciliation.fs) `changedFileParents` returns the parent of an added file and of a removed file. A renamed file returns both parents. A modified file returns none. `containingDirectoryIds` maps those parents through `nearestExistingDirectory`.

`postAfterChange` posts `Notice.NodeUnparsed` for each containing Directory that this reconcile does not finish as a loaded directory. A received file that is already Current is posted `Notice.NodeUnparsed` by `postCurrentUnparsed`. A file the pull creates arrives Unparsed on the Change.

`reconcileFromChanges` posts those Notices through `ActorChanges.postNotice`. [Core door](../../../../src/Server/Core/CoreDoor.fs) `actorChanges` binds that to `CoreMailboxApi.postNotice`.

## Tests

`tests/Server.Tests/GithubTransportLoadPullTests.fs` calls `GithubTransportActor.runSave`. The push callback reads the graph after the mark.

- ``git Save pull marks a received file Unparsed before push`` passed.
- ``git Save pull marks the containing Directory Unparsed for an added file`` — the new file and its Directory are Unparsed.
- ``git Save pull marks the containing Directory Unparsed for a removed file`` — the Directory is Unparsed and a sibling file stays Current.
- ``git Save pull marks both Directories Unparsed for a renamed member file`` — both Directories and the file at the new path are Unparsed.
- ``git Save pull leaves the containing Directory Current for a modified member file`` — the Directory stays Current and the file is Unparsed.

[17 — Saving a member file marks its Directory Unparsed](../17-saving-a-member-file-marks-its-directory-unparsed/17-saving-a-member-file-marks-its-directory-unparsed-ticket.md) stays covered by `tests/Server.Tests/DocumentPersistChangeTests.fs`.

Source files under `src/`: 0. Test files changed: 1.

## Check

Check: pass

`scripts/agent-test.sh --filter FullyQualifiedName~git Save pull` on the server project passed 5, failed 0.

`scripts/agent-test.sh --filter FullyQualifiedName~git Save pull|FullyQualifiedName~DocumentPersistenceTests` passed 62, skipped 1, failed 0.

`scripts/agent-test.sh` with no arguments ran `FullyQualifiedName~GithubTransportLoadPullTests` and passed 16, failed 0.

Full suite, `AMBIT_FULL_SUITE=1`: Server passed 816, skipped 1, total 817, failed 0. Shared passed 1953, skipped 4, total 1957, failed 0.
