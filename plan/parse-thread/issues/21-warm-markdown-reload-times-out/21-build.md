# 21 — Warm markdown reload times out build

Ticket: [21 — Warm markdown reload times out](21-warm-markdown-reload-times-out-ticket.md)

## Index

A non-append `GraphMutate.replace` now calls `GraphBuild.replaceChildren`. That helper writes `childMap` for the edited parent, then rewrites the derived indexes for the children named by the old list and the new list.

`parentByChild` keeps the lowest parent id and the first index on that parent. A child that leaves this parent and whose recorded parent was this parent is looked up again in `childMap`. `ownerParentByChild` keeps the highest Owner parent. `ownerParentsByChild` lists every Owner parent in parent-id descending order, and a repeated parent stays listed. `node.owner` follows `ownerParentByChild`, and a child with no Owner edge keeps its prior owner. Root owner stays root. `focus` stays.

An append still uses `GraphBuild.appendChildren`.

When a removed child still appears under another parent, `replaceChildren` walks `childMap` once for those child ids. A reorder or a mid-list insert stays on the edited parent's lists.

## Tests

- ``Graph.replace matches fromNodes for non-append child-list edits`` passed. Removals, an empty child list, a reorder, a mid-list insert, Owner to Ref, Ref to Owner, a remaining Ref under another parent, two Owner parents, removing the last Owner edge, a self-Ref, and a duplicate child id each match `Graph.fromNodes`.
- ``warm nested parse Replace Change stays responsive`` passed. A Change of 41 warm Replace ops on a 20,000-node filler Graph finished under 300 ms, and the indexes match `Graph.fromNodes`. The same test took 1,197 ms on the prior `fromNodes` path.
- `scripts/agent-test.sh --filter FullyQualifiedName~LargeChangeApply shared` passed 6.
- `scripts/agent-test.sh --filter FullyQualifiedName~ownerParentsByChild shared` passed 1.
- `scripts/agent-test.sh --filter FullyQualifiedName~Graph parent indexes shared` passed 1.

Source files under `src/`: 2. Test files changed: 2.

## Check

Check: pass
