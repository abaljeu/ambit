# 24 — Linear large Replace index and validation build

Ticket: [24 — Linear large Replace index and validation](24-linear-large-replace-index-and-validation-ticket.md)

## Index

- `src/Shared/GraphBuild.fs`: added `incrementCount` and `ownerEdgeCounts`, reused `incrementCount` in `countsOfOwners`, and updated `replaceOwnerMaps` to compute `ownerEdgeCounts updatedChildren` once and pass it into `updateChildOwners` (replacing per-child `ownerEdgesTo` scans).
- `src/Shared/GraphQuery.fs`: added `excludeExistingChildren` using `Set.ofList existing` with an empty-list fast path, and delegated `introducedReplaceChildren` to it when `fullList` is true.
- `src/Shared/ChangeValidation.fs`: delegated `introducedChildren` to `GraphQuery.excludeExistingChildren` and removed unused `removedChildren`.
- `src/Shared/DocumentOpImpact.fs`: delegated `introducedChildren` and `removedChildren` to `GraphQuery.excludeExistingChildren`.

## Tests

- Red check before source edits: ``large single-parent non-append Replace matches fromNodes and stays responsive`` failed the timing bound with `large single-parent non-append Replace took 3711ms` (over the 1,500 ms combined bound across 5,000 Owned Children).
- Profile after source edits via `dotnet fsi` against `Gambol.Shared.dll` (Debug) confirmed linear `O(k log k)` scaling:
  - At 5,000 Children: `Graph.replace` 194 ms, `ChangeAmendment.applyForGraphOnly` 341 ms, `DocumentOpImpact.documentRootsAffectedByOps` 49 ms (sum 584 ms; 709 ms combined inside xUnit Debug).
  - At 10,000 Children: `Graph.replace` 392 ms (2.02x), `ChangeAmendment.applyForGraphOnly` 728 ms (2.13x), `DocumentOpImpact.documentRootsAffectedByOps` 95 ms (1.94x).
- `scripts/agent-test.sh` (mapped `DocumentOpImpactTests`, `GraphQueryTests`, `GraphReplaceIndexTests`): 19 passed, 0 failed (3 s).
- `scripts/agent-test.sh --filter "FullyQualifiedName~large single-parent non-append Replace matches fromNodes and stays responsive" shared`: 1 passed, 0 failed (2 s).
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph.replace matches fromNodes for non-append child-list edits" shared`: 1 passed, 0 failed (252 ms).
- `scripts/agent-test.sh --filter "FullyQualifiedName~LargeChangeApplyTests|FullyQualifiedName~ChangeAmendmentTests" shared`: 23 passed, 0 failed (5 s).

Source files changed: 4 (`src/Shared/GraphBuild.fs`, `src/Shared/GraphQuery.fs`, `src/Shared/ChangeValidation.fs`, `src/Shared/DocumentOpImpact.fs`). Test files changed: 1 (`tests/Shared.Tests/GraphReplaceIndexTests.fs`). Named tests added: 1.

## Check

Check: pass
