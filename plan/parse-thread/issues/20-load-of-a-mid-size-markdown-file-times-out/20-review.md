# 20 — Load of a mid-size markdown File times out

Ticket: [[20-load-of-a-mid-size-markdown-file-times-out-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [20: Load of a mid-size markdown File times out](https://github.com/abaljeu/ambit/pull/731) against `origin/staging`, through `818819d5`.

`Graph.ownerParentsByChild` in [Model](../../../../src/Shared/Model.fs) maps each child id to every Owner parent. A repeated parent stays in the list. A missing key means that child has no Owner edge. `ownerParentByChild` still keeps one parent, the highest parent id.

[Graph build](../../../../src/Shared/GraphBuild.fs) fills the map in the same places that fill `ownerParentByChild`.

- `fromNodes` and `fromExtracted` fill it in `buildParentMaps`.
- `appendChildren` adds each appended Owner parent through `addAppendedOwnerParents`.
- A Replace that removes an Owner edge goes through `fromNodes`, so the map is rebuilt from the child lists.

[Change validation](../../../../src/Shared/ChangeValidation.fs) `validateOwnershipSemantics` reads that map for the children from `childrenInScope`.

- A scope keeps the ids in that scope that are children in `parentByChild`.
- No scope checks every child in `parentByChild`.
- A second Owner parent is an error.
- A missing Owner is an error.
- The File and Directory placement scan and the duplicate-name scan stay on the no-scope call.

## 1. Standards

- **Hard** — [F# source](../../../../.agents/rules/fsharp-source.md) says 100 characters or less per line on source code. [History tests](../../../../tests/Shared.Tests/HistoryTests.fs) line 983 is 125 characters. `python3 scripts/standards-scan.py --diff origin/staging` prints `tests/Shared.Tests/HistoryTests.fs:983 LONG (125)` and exits 1. The line is the fact ``ownerParentsByChild records an added Owner edge and validateOwnership rejects a second Owner and a missing Owner``. That fact name is 112 characters.
- **Hard** — The same rule says 40 lines or less per function. `appendChildren` in Graph build is lines 335–384 (50 lines). On `origin/staging` it is lines 303–349 (47 lines). The added binding is `let ownerParentsByChild = addAppendedOwnerParents parentId appended graph.ownerParentsByChild`.

- `childrenInScope` is lines 8–15 (8 lines).
- `consOwnerParent` is lines 78–88 (11 lines).
- `addAppendedOwnerParents` is lines 89–101 (13 lines).
- `validateOwnershipSemantics` is lines 16–188 (173 lines). On `origin/staging` it is lines 6–194 (189 lines).

## 2. Spec

- No findings.

## 3. Arch

- No findings.

## 4. Tests

- No findings.
- ``ownerParentsByChild records an added Owner edge and validateOwnership rejects a second Owner and a missing Owner`` in History tests calls `Graph.replace` to append an Owner edge, then reads `Graph.ownerParentsByChild`. `ChangeValidation.validateOwnership` returns Ok on that graph. A second Owner edge makes `ChangeValidation.validateOwnershipLocated` return `expected exactly one owner occurrence` for that child id. A Replace that removes the edge drops the child from the map. A Ref whose claimed owner is Loaded and who has no Owner edge makes `ChangeValidation.validateOwnership` return `missing owner`.
- `appendOwnerEdge` and `requireReplaced` live in `tests/Shared.Tests/HistoryTests.fs`.
- `Graph.create`, `Graph.addDetachedNode`, `Graph.replace`, `Graph.children`, `Graph.rootId`, and `Graph.fromNodes` live in `src/Shared/GraphOps.fs`.
- `Node.Create`, `NodeId.New`, `ChildNode.owner`, and `ChildNode.reference` live in `src/Shared/Model.fs`.
- `ChangeValidation.validateOwnership` and `ChangeValidation.validateOwnershipLocated` live in `src/Shared/ChangeValidation.fs`.
- This run keeps the full suite unstarted, so `scripts/check-test.sh` has no pid.
- `scripts/agent-test.sh --filter FullyQualifiedName~ownerParentsByChild|FullyQualifiedName~validateOwnership|FullyQualifiedName~childOwnership shared` passed 9.
- `scripts/agent-test.sh --filter FullyQualifiedName~distant|FullyQualifiedName~second Owner edge|FullyQualifiedName~dual-Owned|FullyQualifiedName~local shape op shared` passed 5.
- `scripts/agent-test.sh --filter FullyQualifiedName~Graph parent indexes|FullyQualifiedName~fromNodes is idempotent|FullyQualifiedName~LargeChangeApply shared` passed 8.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.
