# 23 — Lazy Load reconcile uses ownership-complete chunks build

Ticket: [23 — Lazy Load reconcile uses ownership-complete chunks](23-lazy-load-reconcile-uses-ownership-complete-chunks-ticket.md)

## Index

`LazyLoadReconciliationServer.postReconcileReport` in `src/Server/LazyLoadReconciliationServer.fs` now passes `GraphOnlyChangeChunks.splitOwnershipComplete listed.graph ops` instead of `GraphOnlyChangeChunks.split ops` to `postChangeOrders`. Every post-pull reconciliation chunk stays within `GraphOnlyChangeChunks.maxOps` and keeps every created Node Owned on `ownerParentByChild` across intermediate chunks.

## Tests

- Red check before edit: ``post-pull reconcile chunks keep every created node owned across prefixes`` failed under naive `GraphOnlyChangeChunks.split` with one detached created Node on chunk 1.
- ``post-pull reconcile chunks keep every created node owned across prefixes`` passed (1 rename + 90 added files, multiple chunks `<= GraphOnlyChangeChunks.maxOps`, pacing between chunks, zero detached created Nodes on every chunk prefix, 91 final children, renamed file preserved).
- ``post-pull paces between two Change orders`` passed.
- `scripts/agent-test.sh` (mapped `LazyLoadReconciliationServerTests`): 6 passed, 0 failed (4 s).
- `scripts/agent-test.sh --filter "FullyQualifiedName~post-pull reconcile chunks keep every created node owned across prefixes|FullyQualifiedName~post-pull paces between two Change orders" server`: 2 passed, 0 failed (1 s).

Source files changed: 1 (`src/Server/LazyLoadReconciliationServer.fs`). Test files changed: 1 (`tests/Server.Tests/LazyLoadReconciliationServerTests.fs`). Named tests added: 1.

## Check

Check: pass
