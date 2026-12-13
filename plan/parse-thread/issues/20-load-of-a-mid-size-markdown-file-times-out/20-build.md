# 20 — Load of a mid-size markdown File times out build

Ticket: [20 — Load of a mid-size markdown File times out](20-load-of-a-mid-size-markdown-file-times-out-ticket.md)

## Index

`Graph.ownerParentsByChild` maps each child id to every Owner parent. A repeated parent stays in the list. A missing key means that child has no Owner edge. `ownerParentByChild` still keeps one parent, the highest parent id.

[Graph build](../../../../src/Shared/GraphBuild.fs) `fromNodes` and `fromExtracted` fill that map in `buildParentMaps`, in the same fold that fills `ownerParentByChild`. `appendChildren` adds each appended Owner parent with `addAppendedOwnerParents`. A Replace that removes an Owner edge goes through `fromNodes`, so the map is rebuilt from the child lists.

## Check

[Change validation](../../../../src/Shared/ChangeValidation.fs) `validateOwnershipSemantics` reads `ownerParentsByChild` for the children in scope.

- A scope keeps the ids in that scope that are children in `parentByChild`.
- No scope checks every child in `parentByChild`.
- The File and Directory placement scan and the duplicate-name scan stay on the no-scope call.

A second Owner parent is an error. A missing Owner is an error. A shape Change keeps its scope, so a distant ownership error stays outside that Change.

## Tests

- ``ownerParentsByChild records an added Owner edge and validateOwnership rejects a second Owner and a missing Owner`` passed. After an append, the map lists that parent. A second Owner edge is an error. Removing that edge drops the child from the map. A Ref with a Loaded claimed owner and no Owner edge is a missing Owner.
- `scripts/agent-test.sh --filter FullyQualifiedName~validateOwnership shared` passed 8.
- `scripts/agent-test.sh --filter FullyQualifiedName~childOwnership shared` passed 1.
- `FullyQualifiedName~distant|FullyQualifiedName~second Owner edge|FullyQualifiedName~dual-Owned|FullyQualifiedName~local shape op` passed 5. These names sit outside the two filters and cover a distant ownership error and a second Owner edge on apply.
- `FullyQualifiedName~Graph parent indexes|FullyQualifiedName~fromNodes is idempotent|FullyQualifiedName~LargeChangeApply` passed 8. These cover `ownerParentByChild` after the shared fold.

Source files under `src/`: 3. Test files changed: 1.

## Check

Check: pass
