# 23 — Lazy Load reconcile uses ownership-complete chunks
**Status**: build
One job: The Server posts Lazy Load reconciliation ops in ownership-complete chunks so a mid-reconcile chunk failure or stop leaves every committed Node Owned with no detached stubs. Story path 17 **Emit Changes** in [Parse thread architecture](plan/parse-thread/arch.md) and the Found elsewhere item from [22 — Pace File Parse posts in ownership-complete chunks](../22-pace-file-parse-posts-in-ownership-complete-chunks/22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md) are the reason.

Type: coding
Blockers: 22 — Pace File Parse posts in ownership-complete chunks

## Inputs

### Working

[x] **Naive chunk call** — `postReconcileReport` in `src/Server/LazyLoadReconciliationServer.fs` (lines 206–232) calls `postChangeOrders listed (GraphOnlyChangeChunks.split ops)`. `listed.graph` holds the pre-reconcile `Graph`.
[x] **Ownership-complete chunker** — `GraphOnlyChangeChunks.splitOwnershipComplete` in `src/Shared/GraphOnlyChangeChunks.fs` has type `Graph -> Op list -> Op list list`. Every prefix attaches every created Node under `ownerParentByChild`, keeps every chunk `<= GraphOnlyChangeChunks.maxOps`, and keeps existing structural deletes and reparents atomic.
[x] **Chunk posting helper** — `postChangeOrders` in `src/Server/LazyLoadReconciliationServer.fs` (lines 192–204) posts each chunk via `GraphOnlyChangePost.postChunks` with `commandName = "Parse"` and calls `listed.pace ()` after each accepted chunk.
[x] **Reconcile callers** — `reconcileFromChanges`, `reconcileFromChangesWithPace`, and `reconcileReceivedFiles` in `src/Server/LazyLoadReconciliationServer.fs`, called by `src/Server/GithubTransportActor.fs`, `tests/Server.Tests/LazyLoadReconciliationServerTests.fs`, and `tests/Server.Tests/NodeEventExpandTests.fs`.
[x] **Existing pacing test** — ``post-pull paces between two Change orders`` in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` (lines 220–259) adds 90 files via `reconcileFromChangesWithPace` and asserts at least two paced Change orders.
[x] **Shared detached helper** — `ParseChunkTestHelpers.detachedCreated` in `tests/Shared.Tests/ParseChunkTestHelpers.fs` (linked into `Gambol.Server.Tests`) returns created Node ids missing from `ownerParentByChild`.

### Reference

[ ] [Parse thread spec](plan/parse-thread/spec.md) item 12 **File Parse posts**
[ ] [Size limit](plan/context/size-limit.md)
[ ] `GLOSSARY.md` terms Parse, File Node, Directory Node, Graph, Load, Notice

## Do not load

[ ] Removing `GraphOnlyChangeChunks.split` if other callers or unit tests still reference it.
[ ] Changing `LazyLoadReconciliation` planning rules or git pull marking behavior.
[ ] Changing `ParseThread` chunking or `DocumentParseLimits`.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Change `postReconcileReport` in `src/Server/LazyLoadReconciliationServer.fs` to pass `GraphOnlyChangeChunks.splitOwnershipComplete listed.graph ops` instead of `GraphOnlyChangeChunks.split ops` to `postChangeOrders`.
3. [ ] Add a test in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` verifying that a multi-chunk reconcile of more than `GraphOnlyChangeChunks.maxOps` added files applies every intermediate chunk with zero detached created Nodes (`ownerParentByChild`) and still paces between chunks. Write `23-build.md`.

## Outputs

[ ] `src/Server/LazyLoadReconciliationServer.fs` — `postReconcileReport` chunks via `GraphOnlyChangeChunks.splitOwnershipComplete listed.graph ops`.
[ ] `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` — ``post-pull reconcile chunks keep every created node owned across prefixes`` (`server`).
[ ] `23-build.md` with Size limit source file count (1) and test count (1).

## Stop when

[ ] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `server`: ``post-pull reconcile chunks keep every created node owned across prefixes``
  - `server`: ``post-pull paces between two Change orders``
[ ] All executed tests pass.
[ ] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
