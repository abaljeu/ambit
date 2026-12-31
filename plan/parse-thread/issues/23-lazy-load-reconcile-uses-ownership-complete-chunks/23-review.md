# 23 — Lazy Load reconcile uses ownership-complete chunks

Ticket: [[23-lazy-load-reconcile-uses-ownership-complete-chunks-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is the uncommitted working tree on branch `23-lazy-load-reconcile-ownership-chunks` against `origin/staging` (`15a8355`).

`LazyLoadReconciliationServer.postReconcileReport` in [Lazy load reconciliation server](src/Server/LazyLoadReconciliationServer.fs) now passes `GraphOnlyChangeChunks.splitOwnershipComplete listed.graph ops` instead of `GraphOnlyChangeChunks.split ops` to `postChangeOrders`. Post-pull reconciliation now emits ownership-complete chunks capped at `GraphOnlyChangeChunks.maxOps`, keeping every created Node Owned on `ownerParentByChild` after every chunk prefix while retaining pacing between chunks.

## 1. Standards

- No findings.
- `python3 scripts/standards-scan.py` exited 0 with zero findings: no `MUTABLE`, no line over 100 characters, no function over 40 lines, and no glossary phrase hit.
- `src/Server/LazyLoadReconciliationServer.fs` changes lines 221–223 only (1 line replaced by 3 wrapped lines inside `postReconcileReport`, lines 206–234, 29 lines total; file is 456 lines total).
- [Parse and persist](doc/current/parse-persist.md) notes the `splitOwnershipComplete` call on `postReconcileReport`, linked from [23 — Doc](23-doc.md).

## 2. Spec

- No findings.
- One job and Process steps 1–3 of 23 — Lazy Load reconcile uses ownership-complete chunks hold on this working tree.
- `postReconcileReport` passes `listed.graph` and `ops` to `GraphOnlyChangeChunks.splitOwnershipComplete`.
- `GraphOnlyChangeChunks.split` remains untouched for callers and unit tests that reference it.
- Pacing between chunks in `postChangeOrders` remains unchanged.

## 3. Arch

- No findings.
- Story path 17 **Emit Changes** continues to post reconciliation ops through the Graph-only Change door using ownership-complete chunks.

## 4. Tests

- Red check before edit: ``post-pull reconcile chunks keep every created node owned across prefixes`` in [Lazy load reconciliation server tests](tests/Server.Tests/LazyLoadReconciliationServerTests.fs) failed under naive `GraphOnlyChangeChunks.split` with one detached created Node on chunk 1.
- Green check after edit: ``post-pull reconcile chunks keep every created node owned across prefixes`` passed, checking 1 renamed file plus 90 added files across multiple chunks `<= GraphOnlyChangeChunks.maxOps`, pacing between chunk 0 and chunk 1, zero detached created Nodes (`ownerParentByChild`) on every prefix, 91 final children, and preserved rename target.
- `scripts/agent-test.sh` (mapped `LazyLoadReconciliationServerTests`): 6 passed, 0 failed (4 s).
- `scripts/agent-test.sh --filter "FullyQualifiedName~post-pull reconcile chunks keep every created node owned across prefixes|FullyQualifiedName~post-pull paces between two Change orders" server`: 2 passed, 0 failed (1 s).
- `scripts/check-test.sh 132465` printed `DONE` and `/tmp/ambit-full-suite-20261230-134826.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 856, skipped 1, failed 0 (Duration: 1 m 50 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1999, skipped 4, failed 0 (Duration: 23 s). The skips are ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``, and ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``.
- Helper `requireOk`, `applyAll`, and `applyGraphOnlyChunk` live in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs`.
- Helper `ParseChunkTestHelpers.detachedCreated` lives in [Parse chunk test helpers](tests/Shared.Tests/ParseChunkTestHelpers.fs).
- Helper `FileNodeOps.planCreateWorkspace` and `planCreateOwnedFile` live in [File node ops](src/Shared/FileNodeOps.fs).
- Helper `ChangeAmendment.applyForGraphOnly` lives in [Change amendment](src/Shared/ChangeAmendment.fs).
- Helper `newTempDir` lives in [Test backend](tests/Server.Tests/TestBackend.fs).

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` has a duplicate `open Gambol.Shared` on lines 9–10 (pre-existing).
- **Fix.** Remove the duplicate `open` line in a cleanup or when next editing that file.
- **Problem.** Open pull request [Auto-reconcile pull-marked Directories on a paced background queue](https://github.com/abaljeu/ambit/pull/751) also claims number 23 under `plan/parse-thread/issues/` because it branched before `22 — Pace File Parse posts in ownership-complete chunks` merged.
- **Fix.** Renumber that pull request's ticket folder to the next free ticket number when landing it.
