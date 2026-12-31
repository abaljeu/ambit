# 15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want build

Ticket: [15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want](15-walk-zoomroot-owners-and-four-levels-ticket.md)

## Index

`Serialization.encodeNode` and `Serialization.nodeFromFields` (`src/Shared/Serialization.fs`) encode `"owner"` on every `Node` and decode optional `"owner"` (defaulting to `NodeId Guid.Empty`) via `decodeOptionalOwner`. `IncludedDescendantIds` (`src/Shared/IncludedDescendantIds.fs`) extracts `directChildrenNotIn`, keeps `plusChildrenOfEach` delegating to it, and exposes `breadthFirstChildLevels` so each frontier parent is visited at most once. `Want` (`src/Shared/Want.fs`) walks visible `Included` Nodes, then transitive `zoomRoot` owners up to `ROOT` (following `ownerParentByChild` else `node.owner`, stopping at `ROOT`, `Guid.Empty`, cycle, or an Absent id after emitting it), then four breadth-first child levels below `Included`, and exposes `composeExcluding`. `UpdateHelpers.completeZoomIngress` (`src/Client/UpdateHelpers.fs`) runs from `rebasedSiteMap` when `zoomChanged` is false to complete `zoomIngress` along arrived owner ancestors toward `ROOT` while preserving any `Ref` ingress prefix.

## Tests

- Red check before `Serialization.fs` edit: ``Node round-trip preserves non-empty owner id`` failed (`Expected: NodeId a686da73-...`, `Actual: NodeId 00000000-...`).
- Red check before `Want.fs` / `IncludedDescendantIds.fs` edit: ``compose walks zoomRoot owner chain transitively toward ROOT`` failed (`Actual: []`) and ``compose wants three ranks past a folded loaded child in breadth-first order`` failed (`Actual: [b2Id]` instead of `[b2Id; a4Id]`).
- Red check before `UpdateHelpers.fs` edit: ``Poll arrivals complete zoomIngress breadcrumb to ROOT along zoomRoot owner chain`` failed (`Actual: []` instead of `[parentId]`).
- Test setup note: `compose walks zoomRoot owner chain transitively toward ROOT` initially called `addDetachedMany` (`GraphBuild.addDetachedNode`), which resets a new node's `owner` to `graph.root`; switched setup to `ResidentProjection.installWantAnswer` to match Resident Nodes arriving from the Server.
- `scripts/agent-test.sh`: `tests/Server.Tests` passed 46, skipped 0, failed 0 (6 s); `tests/Shared.Tests` passed 131, skipped 0, failed 0 (1 s).
- `scripts/agent-test.sh --filter` (`shared`): ``Node round-trip preserves non-empty owner id``, ``compose walks zoomRoot owner chain transitively toward ROOT``, ``compose wants three ranks past a folded loaded child in breadth-first order``, and ``composeExcluding skips unanswered ids and returns the next 100 Absent ids`` passed 4, failed 0 (1 s).
- `scripts/agent-test.sh --filter` (`server`): ``Poll arrivals complete zoomIngress breadcrumb to ROOT along zoomRoot owner chain`` passed 1, failed 0 (379 ms).

Source files changed: 4 (`src/Shared/Serialization.fs`, `src/Shared/IncludedDescendantIds.fs`, `src/Shared/Want.fs`, `src/Client/UpdateHelpers.fs`). Test files changed: 3 (`tests/Shared.Tests/SerializationTests.fs`, `tests/Shared.Tests/WantTests.fs`, `tests/Server.Tests/BrowserResidencyClientTests.fs`). Named tests added: 5.

## Check

Check: pass
