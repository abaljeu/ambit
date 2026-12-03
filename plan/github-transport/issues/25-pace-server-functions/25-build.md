# 25 — Pace server functions

Ticket: [25 — Pace server functions](../25-pace-server-functions.md)

Check: pass

`ServerRunRegistry.afterSlice` sleeps 100 ms. `ServerRunRegistry.sliceMilliseconds` is 100.

A 5-minute window at 60% CPU is 3 CPU minutes. 100 ms of sleep keeps a slice of up to 150 ms of CPU on that line. A lighter slice sits under that line. These walks are bursts, so the daily average stays under 5%.

Paced sites:

- `ParseThread.loop` after each `parseOne`. `ParseThread.bootCore` passes `afterSlice`. `ParseThread.start` passes a no-op. `ParseThread.startPacedParse` takes the sleep a test supplies.
- `PersistThread.loop` after each `runRequest`. `DbAgent` and `FileAgent` pass `afterSlice` through `PersistThread.startPacedPersist`. `PersistThread.start` passes a no-op.
- `LazyLoadReconciliationServer.postChangeOrders` after each Change order. `reconcileFromChanges` passes `afterSlice`. `reconcileFromChangesWithPace` takes the sleep a test supplies. `reconcileReceivedFiles` uses the same pass.
- `LazyLoadReconciliationServer.postNotices` after each notice.
- `LazyLoadReconciliationServer.postContainerUnparsed` after each posted notice.
- `LazyLoadReconciliationServer.postCurrentUnparsed` after each posted notice.
- `LazyLoadReconciliationServer.postFirstReceipt` after each `NodeReceived`.
- `LazyLoadReconciliationServer.readDirInfoArtifacts` after each directory-file read.
- `WorkspaceGit.resolveUnmergedPaths` after each unmerged path.
- `WorkspaceWebDav.pacedEntries` after each listed entry. `walkIncluded` calls it.

`requeueOnUnparsed` is false.

Changed-list planning is the same pass: File and missing Directory stubs at any depth, and moves and trashes for deleted or renamed paths.

## Tests

- ``parse loop paces between two ids``
- ``persist loop paces between two jobs``
- ``post-pull paces between two Change orders``
- ``requeueOnUnparsed stays false``

The focused filter passed 4, failed 0, skipped 0.

`PersistThreadTests`, `ParseThreadLoadTests`, `LazyLoadReconciliationServerTests`, `WorkspaceWebDavTests`, `GithubTransportLoadPullTests`, and `GraphOnlyChangePostTests` passed 81, failed 0, skipped 0.

`scripts/agent-test.sh --full` passed Server 803, failed 0, skipped 1, total 804. The skip is ``Change.upload structure persistence preserves existing file mtime``.

The same run passed Shared 1948, failed 0, skipped 4, total 1952. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``listForPush without git still returns walk``, and ``recover silently drops a stale Replace and freezes the parent's children empty``.

## At the size limit

The build changes 8 source files. These walks stay a single turn:

- `DailyGitSave.walk` commits one repo root, then the next root.
- `AiExtractPack.writePresent` writes one extract.
- `WorkspaceGit.parseChangedPaths` reads one git name-status buffer.
- `NodeLockPool.ownerChain` walks the ancestors of one node.
- `ParseThread.enqueueIfRequeue` pushes nothing while `requeueOnUnparsed` is false.
