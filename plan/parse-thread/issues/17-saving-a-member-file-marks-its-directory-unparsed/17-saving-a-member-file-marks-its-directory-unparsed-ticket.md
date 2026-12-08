# 17 — Saving a member file marks its Directory Unparsed

**Status:** build
**Type:** coding
**Blocked by:** None — can start immediately

## Context

This ticket specifies what a Save does to parse status. A Save of a member file leaves its containing Directory's parse status as it was, apart from what the Save's pull receives.

Residency and parse status are two distinct fields on a Directory Node. Residency is whether the Graph holds the child list (Loaded when the child list is present, including an empty list; Unloaded when it is absent). Parse status is the document state Parsed or Unparsed. The slashed circle is parse status Unparsed. The hollow circle is Unloaded residency. An existing test, `rowChildrenIndicator stays SlashedHollowCircle when Unparsed has resident children` in [ViewModel row state tests](../../../../tests/Shared.Tests/ViewModelRowStateTests.fs), requires the slash to remain when children are already present. [Children indicator](../../../../src/Shared/ViewModelChildrenIndicator.fs) is correct by that design and stays unchanged.

## Rules

- **A Save is three operations** — A Save is persist, push and pull.
- **Persist marks nothing** — Persist operations do not mark anything Unparsed. This holds for a Save of an existing file and for a Save of a new file. A new file changes the Directory, but its persist still marks nothing.
- **Only persist is exempt** — Only the persist portion of a Save is exempt from the containing-Directory mark in [Parse thread architecture](../../arch.md) story path 18 item 6. A file the persist wrote, and its containing Directory, are not marked Unparsed because of that write, even when the pull's reconcile lists the file as changed.
- **The pull still marks** — The pull portion of a Save marks the files it receives from the remote, and their containing Directories, Unparsed under [Parse thread architecture](../../arch.md) story path 18 items 5 and 6. The item 6 mark applies on a Save and on a git Load.
- **When a Directory becomes Unparsed** — A Directory becomes Unparsed only if files in it are created or deleted, other than by the Save's own persist. Apart from that, only an explicit parse or Load of that Directory changes its parse status.
- **Residency** — A Save leaves the Directory's residency unchanged.
- **Out of scope** — Making a Directory Parsed merely because its members are listed is not this ticket.

A Load of a Directory does not restore Parsed by itself. Load marks its subject Unparsed at the entry point ([15 — Load marks its subject Unparsed at the entry point](../15-load-marks-its-subject-unparsed-at-the-entry-point.md)). [131 — Reconcile parent drops its SetDocumentState](../../../core-refinement/issues/131-reconcile-parent-drops-setdocumentstate.md) is context: after stubs attach, a container Directory that was marked Unparsed is left without `Notice.NodeParsed`.

## Where the code is

1. **Indicator** — The slashed circle reads parse status Unparsed. It does not mean "no children loaded." Children can be present while the Directory stays Unparsed.
2. **Persist** — [Persist thread](../../../../src/Server/Core/PersistThread.fs) posts `Notice.NodePersisting`, `Notice.NodePersisted`, or `Notice.PersistFailed` for the node it writes. [Git transport actor](../../../../src/Server/GithubTransportActor.fs) `persistFocus` posts `Notice.NodeUnpersisted` and `Notice.NodeParsed` for the Save focus only, and only when that focus is not an ordinary node. Neither posts `Notice.NodeUnparsed` for a containing Directory. [Daily git save](../../../../src/Server/DailyGitSave.fs) commits repositories and posts no parse-status Notice.
3. **Persist may rewrite the parent Directory File** — [Document partition](../../../../src/Shared/DocumentPartition.fs) `containingDocumentRootIds` includes the enclosing Directory when the touched node is itself a document root, such as a File. [Document persist change](../../../../src/Server/DocumentPersistChange.fs) `persistGraphOps` and `persistGraphChange` can therefore rewrite that Directory's `.amb` when a child File is saved. That is a disk write. It is not a parse-status write.
4. **Save's pull uses the Load pull reconcile** — When a remote exists, `runSaveAfterPersist` calls `saveFetched`, which calls `commitFetchAndMark`, then `lockMergeAndMark`, then `markChanged`. `markChanged` is `LazyLoadReconciliationServer.reconcileFromChanges`, the same function git Load uses after a pull. [Reconciliation report](../../../../src/Shared/dotnet/LazyLoadReconciliationReport.fs) `planReceivedFiles` records `containingDirIds` from [Lazy load reconciliation](../../../../src/Shared/dotnet/LazyLoadReconciliation.fs) `containingDirectoryIds`: the containing Directory, or the nearest ancestor that exists, for an added, removed, or renamed path. A modified path adds none, per [13 — Git pull marks containing Directories Unparsed](../13-git-pull-marks-containing-directories-unparsed.md). [Lazy load reconciliation server](../../../../src/Server/LazyLoadReconciliationServer.fs) `postAfterChange` calls `postContainerUnparsed` with those container ids, and `postBeforeChange` calls `postContainerUnparsed` with `parsedDirIds` (a Directory File this reconcile parses). Both post `Notice.NodeUnparsed` through core. A test covers this mark on git Load (`git Load pull marks a received file and its directory Unparsed`). The git Save test (`git Save pull marks a received file Unparsed before push`) asserts the received file only.
5. **Save then Loads the Workspace** — After that mark, `pushAfterMark` calls `startParse`, which calls `loadNode` on the Workspace. That Load marks the Workspace Unparsed at the entry point (ticket 15, `markUnparsedThenPush` in [Core mailbox files axis](../../../../src/Server/Core/CoreMailboxFilesAxis.fs) and [Core mailbox load](../../../../src/Server/Core/CoreMailboxLoad.fs)). That write is the Workspace, not a nested Directory, unless the Workspace is the containing node.
6. **No-remote Save** — A repository with no remote, or a directory that is not a repository, commits only through `commitSaveRepository` and does not call `markChanged` or `startParse`.

The build confirms which of the `Notice.NodeUnparsed` posts in item 4 can fire for a file the Save's own persist wrote, including whether that file or a rewritten parent Directory File is classified as added, removed, renamed, or as a parsed Directory File, and keeps those posts for files the pull receives.

## What to build

Make the Save path follow the rules above.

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
