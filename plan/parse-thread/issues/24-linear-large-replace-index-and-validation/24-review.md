# 24 — Linear large Replace index and validation

Ticket: [[24-linear-large-replace-index-and-validation-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is the working tree on branch `24-linear-large-replace-index-and-validation` against `origin/staging` (`9112067`).

`GraphBuild.replaceOwnerMaps` now precomputes `ownerEdgeCounts updatedChildren` once instead of calling `ownerEdgesTo` per affected child, and `GraphQuery.excludeExistingChildren` provides a single `Set.ofList`-based lookup shared by `GraphQuery.introducedReplaceChildren`, `ChangeValidation.introducedChildren` (dead `removedChildren` removed), and `DocumentOpImpact.introducedChildren` / `removedChildren`.

## 1. Standards

- No findings.
- `python3 scripts/standards-scan.py` exited 0 with zero findings: no `MUTABLE`, no tab, no line over 100 characters, no function over 40 lines, and no glossary phrase hit.
- Line counts: `src/Shared/GraphBuild.fs` 654, `src/Shared/GraphQuery.fs` 517, `src/Shared/ChangeValidation.fs` 273, `src/Shared/DocumentOpImpact.fs` 77, `tests/Shared.Tests/GraphReplaceIndexTests.fs` 397.
- All modified and added functions are between 4 and 18 lines (limit 40).

## 2. Spec

- No findings.
- One job and Process steps of 24 — Linear large Replace index and validation hold on this working tree.
- `GraphBuild.replaceOwnerMaps` precomputes `Map<NodeId, int>` Owner counts over `updatedChildren` and preserves exact parity with `Graph.fromNodes`, including duplicate Owner edges.
- `GraphQuery.introducedReplaceChildren`, `ChangeValidation.introducedChildren`, and `DocumentOpImpact.introducedChildren` / `removedChildren` share `GraphQuery.excludeExistingChildren` with `Set.ofList`, and dead `ChangeValidation.removedChildren` is removed.
- `DocumentOpImpact.documentRootsAffectedByOps` reports both the File Node and its enclosing Workspace Node, matching `DocumentOpImpactTests` and `DocumentPartition.containingDocumentRootIds`.

## 3. Arch

- No findings.
- Story path **Emit Changes** and spec section **Graph indexes** preserve the derived parent map invariants (`parentByChild`, `parentsByChild`, `ownerParentByChild`, `ownerParentsByChild`) in `O(k log k)` time per non-append `Op.Replace`.

## 4. Tests

- Red check before source edits: ``large single-parent non-append Replace matches fromNodes and stays responsive`` in `tests/Shared.Tests/GraphReplaceIndexTests.fs` failed the combined timing bound with `3711ms` (limit `1500ms`).
- Green check after source edits: ``large single-parent non-append Replace matches fromNodes and stays responsive`` passed across `Graph.replace`, `ChangeAmendment.applyForGraphOnly`, and `DocumentOpImpact.documentRootsAffectedByOps` on 5,000 Owned Children (709 ms combined in xUnit Debug, full `Graph.fromNodes` parity, expected `[ wsId; fileId ]` impacted roots).
- `scripts/agent-test.sh` (mapped `DocumentOpImpactTests`, `GraphQueryTests`, `GraphReplaceIndexTests`): 19 passed, 0 failed (3 s).
- `scripts/agent-test.sh --filter "FullyQualifiedName~large single-parent non-append Replace matches fromNodes and stays responsive" shared`: 1 passed, 0 failed (2 s).
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph.replace matches fromNodes for non-append child-list edits" shared`: 1 passed, 0 failed (252 ms).
- `scripts/agent-test.sh --filter "FullyQualifiedName~LargeChangeApplyTests|FullyQualifiedName~ChangeAmendmentTests" shared`: 23 passed, 0 failed (5 s).
- `scripts/check-test.sh 23955` printed `DONE` and `/tmp/ambit-full-suite-20270101-214121.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 866, skipped 1, failed 0 (Duration: 1 m 53 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 2007, skipped 4, failed 0 (Duration: 33 s). The skips are ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, and ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``.
- Helpers `requireReplaced`, `addDetached`, `attach`, `replaceAll`, `reindex`, `assertMatchesFromNodes`, `seedParents`, `wideChildCount`, `WideFixture`, `buildWideFixture`, and `runWideNonAppendReplace` live in `tests/Shared.Tests/GraphReplaceIndexTests.fs`.
- Helper `EventIdFixtures.storedId` lives in `tests/Shared.Tests/EventIdFixtures.fs`.
- Helper `ChangeAmendment.applyForGraphOnly` lives in `src/Shared/ChangeAmendment.fs`.
- Helper `DocumentOpImpact.documentRootsAffectedByOps` lives in `src/Shared/DocumentOpImpact.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.
