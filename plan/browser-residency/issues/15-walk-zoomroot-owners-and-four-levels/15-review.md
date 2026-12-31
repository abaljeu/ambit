# 15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want

Ticket: [[15-walk-zoomroot-owners-and-four-levels-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is the 15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want working-tree diff on branch `23-lazy-load-reconcile-ownership-chunks` against `origin/staging` (`15a8355`).

`Serialization.encodeNode` and `Serialization.nodeFromFields` (`src/Shared/Serialization.fs`) encode `"owner"` on `Node` and optionally decode it defaulting to `NodeId Guid.Empty`. `IncludedDescendantIds` (`src/Shared/IncludedDescendantIds.fs`) extracts `directChildrenNotIn` and exposes `breadthFirstChildLevels`. `Want` (`src/Shared/Want.fs`) walks visible `Included` Nodes, transitive `zoomRoot` owners up to `ROOT`, and four breadth-first child levels below `Included`, exposing `composeExcluding`. `UpdateHelpers.completeZoomIngress` (`src/Client/UpdateHelpers.fs`) runs from `rebasedSiteMap` when `zoomChanged` is false to complete `zoomIngress` along newly arrived owner ancestors toward `ROOT` while preserving any `Ref` prefix.

## 1. Standards

- **Judgement** — Duplicate import: `src/Client/UpdateHelpers.fs` repeats `open Gambol.Shared` on lines 6 and 8, and `tests/Shared.Tests/SerializationTests.fs` repeats `open Gambol.Shared` on lines 4 and 5 (pre-existing). Remove both in refactor.
- `python3 scripts/standards-scan.py` exited 0 with zero findings: no `MUTABLE`, no line over 100 characters, no function over 40 lines, and no glossary phrase hit.
- Source file sizes stay well under 800 lines: `Serialization.fs` (473), `IncludedDescendantIds.fs` (88), `Want.fs` (90), `UpdateHelpers.fs` (609).
- New and modified functions stay concise: `decodeOptionalOwner` (4), `directChildrenNotIn` (24), `plusChildrenOfEach` (4), `breadthFirstChildLevels` (13), `ownerParentOf` (8), `ownerChainIds` (20), `composeExcluding` (11), `compose` (6), `completeZoomIngress` (22).

## 2. Spec

- No findings.
- Solution 3 **Auto wants** is extended per Alan's 2026-12-31 architecture lock: visible `Included` Nodes, then transitive `zoomRoot` owners toward `ROOT`, then four breadth-first child levels below `Included`, with `composeExcluding` skipping excluded ids before capping at 100.
- `Serialization.encodeNode` emits `"owner"` and legacy payloads omitting `"owner"` still decode with `NodeId Guid.Empty`.
- `UpdateHelpers.completeZoomIngress` stops at `ROOT`, prevents cycles via `seen`, and preserves any `Ref` ingress prefix.

## 3. Arch

- No findings.
- Story path 3 **Framing path** now completes progressively as owner ancestors arrive on Poll even when `zoomRoot` was entered before its ancestors were Resident.
- `IncludedDescendantIds.directChildrenNotIn` avoids re-walking previously visited frontier parents across ranks.

## 4. Tests

- `scripts/check-test.sh 296432` printed `DONE` and `/tmp/ambit-full-suite-20261231-194632.log`.
- `tests/Server.Tests` passed 858, skipped 1, failed 0 (Duration: 2 m 4 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 2003, skipped 4, failed 1 (Duration: 36 s). The skips are ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, and ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``. The single failure was wall-clock flake ``LargeChangeApplyTests.bulk NewNode apply does not cost a full graph rebuild per op`` (`341ms` vs `< 300L`), which passed on immediate rerun (`scripts/agent-test.sh --filter "FullyQualifiedName~bulk NewNode apply does not cost a full graph rebuild per op" shared`: 1 passed, 0 failed, Duration: 336 ms).
- All 5 named tests passed in targeted runs (see [15 — Build](15-build.md)) and check what Outputs specifies.
- Helper `buildSiteMapFrom` lives in [ViewModelSiteMap](../../../../src/Shared/ViewModelSiteMap.fs).
- Helpers `setChildren`, `addDetachedMany`, and `absentUnloaded` live in [GraphChildMapHelpers](../../../../tests/Shared.Tests/GraphChildMapHelpers.fs).
- Helper `roundTrip` lives in [SerializationTests](../../../../tests/Shared.Tests/SerializationTests.fs).
- Helpers `owned`, `requireOk`, and `addChain` live in [WantTests](../../../../tests/Shared.Tests/WantTests.fs).
- Helpers `modelFor`, `requireOk`, `wireRoundTripNode`, and `pollAnswerFor` live in [BrowserResidencyClientTests](../../../../tests/Server.Tests/BrowserResidencyClientTests.fs).

## 5. Miss

- No findings.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** ``LargeChangeApplyTests.bulk NewNode apply does not cost a full graph rebuild per op`` in `tests/Shared.Tests/LargeChangeApplyTests.fs` (lines 90–98) asserts a strict 300 ms wall-clock ceiling, which flaked to `341ms` under full-suite CPU load.
- **Fix.** Keep the microbenchmark in a dedicated perf check or relax the CI threshold / warm up before measuring.
- **Problem.** `GraphBuild.addDetachedNode` resets a newly inserted node's `owner` to `graph.root` (unlike `ResidentProjection.installWantAnswer`, which preserves `node.owner`).
- **Fix.** Leave `addDetachedNode` for `NewNode` creation and document in test helpers that Resident Nodes arriving from the Server must install through `ResidentProjection.installWantAnswer`.
