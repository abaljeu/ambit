# 21 — Warm markdown reload times out build

Ticket: [21 — Warm markdown reload times out](21-warm-markdown-reload-times-out-ticket.md)

## Index

A non-append `GraphMutate.replace` calls `GraphBuild.replaceChildren`. That helper writes `childMap` for the edited parent, then rewrites `parentsByChild`, `parentByChild`, `ownerParentByChild`, `ownerParentsByChild`, and `node.owner` for the children named by the old list and the new list.

`parentsByChild` maps each child to every structural parent and that parent's first index of the child. `fromNodes` and `fromExtracted` build that map from `childMap`. `appendChildren` adds the appended edges. `replaceChildren` drops the edited parent's old edges and writes the new edges. A removal then reads the lowest remaining structural parent, and the first index on that parent, from `parentsByChild`.

`parentByChild` keeps the lowest parent id and the first index on that parent. `ownerParentByChild` keeps the highest Owner parent. `ownerParentsByChild` lists every Owner parent in parent-id descending order, and a repeated parent stays listed. `node.owner` follows `ownerParentByChild`, and a child with no Owner edge keeps its prior owner. Root owner stays root. `replaceChildren` keeps `focus`. Live edits keep focus. `fromNodes` sets `focus = None`.

An append still uses `GraphBuild.appendChildren`.

## Tests

- ``Graph.replace matches fromNodes for non-append child-list edits`` passed. Removals, an empty child list, a reorder, a mid-list insert, Owner to Ref, Ref to Owner, a remaining Ref under another parent, two Owner parents, removing the last Owner edge, a self-Ref, a duplicate child id, dropping the lowest of two structural parents, and a removal on a Graph whose `childMap` holds 2,000 loaded filler nodes each match `Graph.fromNodes`.
- ``warm nested parse Replace Change stays responsive`` passed. A warmup Change runs first. A Change of 40 branch Replace ops and one document-root Replace then drops old children and inserts new NodeIds on a Graph whose `childMap` holds 20,000 loaded filler nodes. Elapsed time stays under 300 ms. The dropped leaf and the dropped branch leave `parentByChild`. The indexes match `Graph.fromNodes`.
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph.replace matches fromNodes|FullyQualifiedName~warm nested parse Replace|FullyQualifiedName~LargeChangeApply" shared` passed 8.
- `scripts/agent-test.sh --filter FullyQualifiedName~ownerParentsByChild shared` passed 1.
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph parent indexes" shared` passed 1.

Forty removal Replaces on a loaded `childMap` took 8 ms at 20,084 nodes, 1 ms at 300,084 nodes, and 1 ms at 1,000,084 nodes. Those Graphs matched `Graph.fromNodes` on `nodes`, `childMap`, `parentByChild`, `parentsByChild`, `ownerParentByChild`, and `ownerParentsByChild`.

Source files under `src/`: 2. Test files changed: 1.

## Check

Check: pass
