# 17 — Saving a member file marks its Directory Unparsed

**Status:** build
**Type:** coding
**Blocked by:** None — can start immediately

## Context

A Directory shows the slashed-circle marker after a Save of one of its member files, not after a Load of that Directory. The six member files stay listed under it. A later Load of the Directory does not clear the marker.

Residency and parse status are two distinct fields on a Directory Node. Residency is whether the Graph holds the child list (Loaded when the child list is present, including an empty list; Unloaded when it is absent). Parse status is the document state Parsed or Unparsed. The slashed circle is parse status Unparsed. The hollow circle is Unloaded residency. An existing test, `rowChildrenIndicator stays SlashedHollowCircle when Unparsed has resident children` in [ViewModel row state tests](../../../../tests/Shared.Tests/ViewModelRowStateTests.fs), requires the slash to remain when children are already present. [Children indicator](../../../../src/Shared/ViewModelChildrenIndicator.fs) is correct by that design and stays unchanged.

The defect is that saving a child incorrectly writes or flips the parent Directory's parse status. The persist portion of a Save of a member file must not touch the parent Directory's parse status at all. The Directory becomes Unparsed only if files are created or deleted. A Directory's parse status changes only through an explicit parse or Load of that Directory. Making a Directory Parsed merely because its members are listed is not this ticket.

Alan's decision on the two Save cases:

- **Update to an existing file** — The Directory does not change, so the Save has no reason to mark it Unparsed.
- **New file** — Saving a new file is a persist operation, and it changes the Directory. Persist operations still do not mark anything Unparsed.
- **General rule** — A Save is three operations: persist, push and pull. Persist operations do not mark anything Unparsed, and only the persist portion is exempt. The pull portion still marks the files it receives from the remote, and their containing Directories, Unparsed under [Parse thread architecture](../../arch.md) story path 18 items 5 and 6.
- **Pulled-file mark** — A file the persist wrote, and its containing Directory, are not marked Unparsed because of that write, even when the pull's reconcile lists the file as changed. The item 6 mark stays for files the pull receives, on a Save and on a git Load.

That a Load of the Directory did not clear the marker is consistent with Unparsed already being stored. Load marks its subject Unparsed at the entry point ([15 — Load marks its subject Unparsed at the entry point](../15-load-marks-its-subject-unparsed-at-the-entry-point.md)), so a Load does not by itself restore Parsed. [131 — Reconcile parent drops its SetDocumentState](../../../core-refinement/issues/131-reconcile-parent-drops-setdocumentstate.md) is context: after stubs attach, a container Directory that was marked Unparsed is left without `Notice.NodeParsed`.

## Current state

1. **Indicator** — The slashed circle reads parse status Unparsed. It does not mean "no children loaded." Children can be present while the Directory stays Unparsed.
2. **Persist of the focus does not write the parent's parse status** — [Persist thread](../../../../src/Server/Core/PersistThread.fs) posts `Notice.NodePersisting`, `Notice.NodePersisted`, or `Notice.PersistFailed` for the node it writes. [Git transport actor](../../../../src/Server/GithubTransportActor.fs) `persistFocus` posts `Notice.NodeUnpersisted` and `Notice.NodeParsed` for the Save focus only, and only when that focus is not an ordinary node. Neither posts `Notice.NodeUnparsed` for a containing Directory. [Daily git save](../../../../src/Server/DailyGitSave.fs) commits repositories and posts no parse-status Notice.
3. **Live persist may rewrite the parent Directory File** — [Document partition](../../../../src/Shared/DocumentPartition.fs) `containingDocumentRootIds` includes the enclosing Directory when the touched node is itself a document root, such as a File. [Document persist change](../../../../src/Server/DocumentPersistChange.fs) `persistGraphOps` and `persistGraphChange` can therefore rewrite that Directory's `.amb` when a child File is saved. That is a disk write. It is not a parse-status write.
4. **Git Save with a remote reuses the Load pull reconcile, and that reconcile writes the parent's parse status** — When a remote exists, `runSaveAfterPersist` calls `saveFetched`, which calls `commitFetchAndMark`, then `lockMergeAndMark`, then `markChanged`. `markChanged` is `LazyLoadReconciliationServer.reconcileFromChanges`, the same function git Load uses after a pull. [Reconciliation report](../../../../src/Shared/dotnet/LazyLoadReconciliationReport.fs) `planReceivedFiles` records `containingDirIds` from [Lazy load reconciliation](../../../../src/Shared/dotnet/LazyLoadReconciliation.fs) `containingDirectoryIds`: the containing Directory, or the nearest ancestor that exists, for an added, removed, or renamed path. A modified path adds none, per [13 — Git pull marks containing Directories Unparsed](../13-git-pull-marks-containing-directories-unparsed.md). [Lazy load reconciliation server](../../../../src/Server/LazyLoadReconciliationServer.fs) `postAfterChange` calls `postContainerUnparsed` with those container ids, and `postBeforeChange` calls `postContainerUnparsed` with `parsedDirIds` (a Directory File this reconcile parses). Both post `Notice.NodeUnparsed` through core. After stubs attach, ticket 131 leaves that Directory without `Notice.NodeParsed`. A test covers this mark on git Load (`git Load pull marks a received file and its directory Unparsed`). The git Save test (`git Save pull marks a received file Unparsed before push`) asserts the received file only.
5. **Git Save then Loads the Workspace** — After that mark, `pushAfterMark` calls `startParse`, which calls `loadNode` on the Workspace. That Load marks the Workspace Unparsed at the entry point (ticket 15, `markUnparsedThenPush` in [Core mailbox files axis](../../../../src/Server/Core/CoreMailboxFilesAxis.fs) and [Core mailbox load](../../../../src/Server/Core/CoreMailboxLoad.fs)). That write is the Workspace, not a nested Directory, unless the Workspace is the containing node.
6. **Neither and no-remote Save** — A repository with no remote, or a directory that is not a repository, commits only through `commitSaveRepository` and does not call `markChanged` or `startParse`.

The build should confirm, on the Directory Load and Save path through `GithubTransportActor` and `LazyLoadReconciliationServer`, which of the `Notice.NodeUnparsed` posts in item 4 fired for a Save of a member file, including whether the saved file or a rewritten parent Directory File was classified as added, removed, renamed, or as a parsed Directory File.

## What to build

Stop the persist portion of the Save path from modifying the parent Directory's parse status. A Directory's parse status changes only through an explicit parse or Load of that Directory.

1. [ ] **Parent parse status stays put** — A Save of a member File, when the pull receives nothing into that Directory, leaves its containing Directory's parse status unchanged. Parsed stays Parsed. Unparsed stays Unparsed.
2. [ ] **Notices stay on core** — Any Notice still goes through core. Only core issues Notices.
3. [ ] **Client marker unchanged** — Do not change [Children indicator](../../../../src/Shared/ViewModelChildrenIndicator.fs) or the slashed-circle test named above.
4. [ ] **Out of scope** — Do not add a rule that a Directory whose members are listed is marked Parsed. That is not this ticket.
5. [ ] **Test** — A Save of a member File, when the pull receives nothing into that Directory, leaves the containing Directory's parse status unchanged. The client indicator tests still pass.
6. [ ] **Received files stay marked** — The existing git Save pull test (`git Save pull marks a received file Unparsed before push`) still passes: a received file is marked Unparsed. A Save's pull still marks the containing Directory of a file it receives as added, removed, or renamed.

## See also

- [131 — Reconcile parent drops its SetDocumentState](../../../core-refinement/issues/131-reconcile-parent-drops-setdocumentstate.md)
- [13 — Git pull marks containing Directories Unparsed](../13-git-pull-marks-containing-directories-unparsed.md)
- [15 — Load marks its subject Unparsed at the entry point](../15-load-marks-its-subject-unparsed-at-the-entry-point.md)
