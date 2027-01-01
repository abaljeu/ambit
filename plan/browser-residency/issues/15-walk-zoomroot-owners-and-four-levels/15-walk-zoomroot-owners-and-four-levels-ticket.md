# 15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want
**Status**: try
One job: `Node` JSON carries `owner` on the wire so a Resident Node knows its Owner parent before that parent is Resident, `Want` walks visible `Included` Nodes, `zoomRoot`'s transitive `owner` chain up to `ROOT`, and four breadth-first child levels below `Included` (with `composeExcluding` ready for unanswered-id paging), and `UpdateHelpers.withSiteMapAfterServerSync` completes `zoomIngress` to `ROOT` as owner ancestors arrive. [Browser residency spec](plan/browser-residency/spec.md) Solution 3 **Auto wants** and story path 3 **Framing path** in [Browser residency architecture](plan/browser-residency/arch.md) are the reason.

Type: coding
Blockers: none

## Inputs

### Working

[x] `Serialization.encodeNode` (lines 135–154) and `Serialization.nodeFromFields` (lines 171–207) in `src/Shared/Serialization.fs` omit `node.owner`. `Node.Create` defaults `owner` to `NodeId Guid.Empty`, and `GraphBuild.applyOwnerField` in `src/Shared/GraphBuild.fs` (lines 279–295) preserves `node.owner` when `ownerParentByChild` has no entry yet.
[x] `Want.walkIds` and `Want.compose` in `src/Shared/Want.fs` (lines 16–40) walk `IncludedDescendantIds.throughChildrenOfExpandedNodes graph siteMap zoomRoot` plus three `IncludedDescendantIds.plusChildrenOfEach` ranks, filter by `headerIsAbsent`, and keep `List.truncate 100`, with no upward `owner` walk from `zoomRoot` and no `excluded` id set.
[x] `IncludedDescendantIds.plusChildrenOfEach` in `src/Shared/IncludedDescendantIds.fs` (lines 46–63) re-walks the entire `found` list on every rank instead of advancing only the frontier.
[x] `UpdateHelpers.rebasedSiteMap` in `src/Client/UpdateHelpers.fs` (lines 463–483) recomputes `zoomIngress` via `ViewModel.ownerPathIngress model.graph zoomRoot` only when `zoomChanged` is true, leaving `model.zoomIngress` incomplete if `zoomRoot` was entered before its owner ancestors arrived.
[x] Existing tests in `tests/Shared.Tests/SerializationTests.fs` (``Node round-trip with Empty name`` at lines 34–39) and `tests/Shared.Tests/WantTests.fs` (``compose wants two ranks past a folded loaded child`` at lines 218–253 and ``compose returns the first 100 Absent ids in walk order`` at lines 255–276).

### Reference

[x] `GLOSSARY.md` terms Browser, Graph, Node, Owned, Ref, ROOT, Included context, Want, Zoom

## Do not load

[x] `SyncInfo.unansweredWantIds` or `Update.fs` Poll triggers (covered by [16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy](plan/browser-residency/issues/16-responsive-unanswered-safe-want-poll-loop/16-responsive-unanswered-safe-want-poll-loop-ticket.md)).

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Change `Serialization.encodeNode` and `Serialization.nodeFromFields` in `src/Shared/Serialization.fs` to encode `"owner", encodeNodeId node.owner` and decode optional `"owner"` (`get.Optional.Field "owner" decodeNodeId`, defaulting to `NodeId Guid.Empty`).
3. [x] Extract `directChildrenNotIn` and add `breadthFirstChildLevels` in `src/Shared/IncludedDescendantIds.fs` (keeping `plusChildrenOfEach` delegating to `directChildrenNotIn`) so breadth-first expansion visits each frontier parent once.
4. [x] Change `Want.walkIds` in `src/Shared/Want.fs` so the distinct walk order is visible `Included` Nodes (`throughChildrenOfExpandedNodes`), then transitive `owner` hops starting from `zoomRoot` (following `ownerParentByChild` else `node.owner`, stopping at `graph.root`, `NodeId Guid.Empty`, cycle, or an Absent id after emitting that Absent id), then four breadth-first child levels via `IncludedDescendantIds.breadthFirstChildLevels`; expose `composeExcluding (excluded: Set<NodeId>) (graph: Graph) (siteMap: SiteMap) (zoomRoot: NodeId) : NodeId list` capped at 100, with `compose` calling `composeExcluding Set.empty`.
5. [x] Change `UpdateHelpers.rebasedSiteMap` in `src/Client/UpdateHelpers.fs` so when `zoomChanged` is false, `zoomRoot <> model.graph.root`, and `model.zoomIngress` does not yet end at `(model.graph.root, _)`, it appends `ViewModel.ownerPathIngress model.graph topId` (from `zoomRoot` when `zoomIngress` is empty, or from the last tuple's `parentId` when non-empty), preserving any existing `Ref` ingress prefix.
6. [x] Add tests in `tests/Shared.Tests/SerializationTests.fs`, `tests/Shared.Tests/WantTests.fs`, and `tests/Server.Tests/BrowserResidencyClientTests.fs` covering `Node.owner` round-trip, transitive `zoomRoot` owner walk, four breadth-first levels, `composeExcluding`, and `zoomIngress` completion on Poll arrival. Write `15-build.md`.

## Outputs

[x] `src/Shared/Serialization.fs` — encodes and optionally decodes `owner` on `Node`.
[x] `src/Shared/IncludedDescendantIds.fs` — extracts `directChildrenNotIn` and exposes `breadthFirstChildLevels`.
[x] `src/Shared/Want.fs` — walks `zoomRoot` transitive `owner` chain toward `ROOT`, walks four breadth-first child levels below `Included`, and exposes `composeExcluding`.
[x] `src/Client/UpdateHelpers.fs` — `rebasedSiteMap` completes `zoomIngress` to `ROOT` as owner ancestors arrive.
[x] `tests/Shared.Tests/SerializationTests.fs` — ``Node round-trip preserves non-empty owner id`` (`shared`).
[x] `tests/Shared.Tests/WantTests.fs` — ``compose walks zoomRoot owner chain transitively toward ROOT`` (`shared`), ``compose wants three ranks past a folded loaded child in breadth-first order`` (`shared`), and ``composeExcluding skips unanswered ids and returns the next 100 Absent ids`` (`shared`).
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` — ``Poll arrivals complete zoomIngress breadcrumb to ROOT along zoomRoot owner chain`` (`server`).
[x] `15-build.md` with the build result and targeted test counts.

## Stop when

[x] Rewrite `15-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `shared`: ``Node round-trip preserves non-empty owner id``
  - `shared`: ``compose walks zoomRoot owner chain transitively toward ROOT``
  - `shared`: ``compose wants three ranks past a folded loaded child in breadth-first order``
  - `shared`: ``composeExcluding skips unanswered ids and returns the next 100 Absent ids``
  - `server`: ``Poll arrivals complete zoomIngress breadcrumb to ROOT along zoomRoot owner chain``
[x] All executed tests pass.
[x] Rewrite `15-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
