# 31 — Split test crashes on the new line

## Verdict

The test expectation contradicts the decided undo behavior. The code matches that behavior.

## Cause

``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` applies a pending split, then a server merge whose old child list is the pre-split list.

The pending split is `Op.NewNode` with text `lo`, a child-list insert, and `Op.SetText` from `hello` to `hel`. `middleSplitOps` in `tests/Shared.Tests/SplitOriginFixtures.fs` builds those ops.

The server ops are a `Replace` to `[helloId; suffixId; sibId]` and `Op.SetText` to `hel`.

The old child list fails its check, because the pending split is already on the Graph. `ResidentProjection.applyOpForSyncAllowing` undoes the pending edit, then applies the server ops.

`Op.invertAll` drops `Op.NewNode`. `ResidentProjection.undoOnePendingEvent` then calls `Op.undo` on that `Op.NewNode`. `Op.undo` removes the id from `nodes`.

The server `Replace` then puts `suffixId` on the child list. `GraphMutate.replace` allows that id when the Header is absent.

The test's child-list assertion and the `hel` assertion both pass. Line 216 then reads `next.graph.nodes.[suffixId]` and throws `KeyNotFoundException`.

The text `lo` lives only on the pending `Op.NewNode`.

[23 — Confirmed-graph baseline](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) decided this undo. The Catch-up section of [Multi-client sync](doc/current/sync-mvp.md) records it: `ResidentProjection.undoOnePendingEvent` applies the inverse ops, then `Op.undo` removes a Node created by `Op.NewNode`.

Before that commit, `undoAllPending` applied `Op.invertAll` and left the created Node in `nodes`. The same test then found text `lo`.

`SyncLogic.applySyncResponse` reapplies leftover pending after this function returns. This test calls `ResidentProjection.applyOpsForSync`. The created Node returns on the reapply path, through `Op.NewNode`, which adds a Header when the id is absent.

## Files and functions

- ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in [SplitOriginTraceTests](tests/Shared.Tests/SplitOriginTraceTests.fs)
- `middleSplitOps` in [SplitOriginFixtures](tests/Shared.Tests/SplitOriginFixtures.fs)
- `Op.invertAll` and `Op.undo` in [History](src/Shared/History.fs)
- `ResidentProjection.undoOnePendingEvent`, `ResidentProjection.undoCreations`, `ResidentProjection.applyOpForSyncAllowing`, and `ResidentProjection.applyOpsForSync` in [ResidentProjection](src/Shared/ResidentProjection.fs)
- `GraphMutate.replace` in [GraphMutate](src/Shared/GraphMutate.fs)
- `SyncLogic.reapplyLeftoverPending` and `SyncLogic.applySyncResponse` in [SyncLogic](src/Shared/SyncLogic.fs)

## Commit

`ed9cef8dd31ac66b829a9bebd578ee6e94a9c0bd` is the commit that made the test fail. The subject is `23 — Confirmed-graph baseline (#715)`.

The parent `6087b08b17fd6f60f7279e6f433b9d2df78d98a1` passes this test. That parent is the first parent of `ed9cef8d`. The test file is unchanged in `ed9cef8d`.

`git diff ed9cef8d HEAD` is empty for `src/Shared/ResidentProjection.fs`, `src/Shared/History.fs`, `src/Shared/GraphMutate.fs`, `src/Shared/SyncLogic.fs`, and `tests/Shared.Tests/SplitOriginTraceTests.fs`.

HEAD is `6c36f358`, subject `11 — Type while others change (#726)`. That commit leaves this path as `ed9cef8d` left it. The failure is present in `ed9cef8d` and stays through 11 — Type while others change (#726).

A search of `*.fs` on the parent and on `ed9cef8d` finds `Op.withoutCreatedNodes` only under `plan/`. The landed change is the call to `Op.undo` after the inverse ops. The quiet fallback, an Invalid undo returned as `Unchanged`, is also gone in that commit. This failure is the success path: undo removes the Node, and the server `Replace` applies.

## Smallest fix

Change line 216 of `tests/Shared.Tests/SplitOriginTraceTests.fs`.

- Keep the assertion that the child list is `[helloId; suffixId; sibId]`.
- Keep the assertion that `helloId` text is `hel`.
- Replace `Assert.Equal("lo", next.graph.nodes.[suffixId].text)` with an assertion that `Map.tryFind suffixId next.graph.nodes` is `None`.

The test name stays on `applyOpsForSync`. A check for text `lo` belongs on `SyncLogic.applySyncResponse`, after `reapplyLeftoverPending`. That is a larger change of seam.

## Evidence

On this branch, `scripts/agent-test.sh --filter "FullyQualifiedName~SplitOriginTraceTests" shared` ran 6 tests. Passed: 5. Failed: 1.

The failure is `KeyNotFoundException` at `tests/Shared.Tests/SplitOriginTraceTests.fs:line 216`.

These tests in the same file passed.

- ``stale installWantAnswer keeps the held split and fills an Absent Node``
- ``compose after Loaded split does not want the parent``
- ``applyLoadResponse answer-only with pending applies the Load reply``
- ``applyLoadResponse applies a Notice with a nodes-only Load answer``
- ``applySyncResponse stale Want re-applies the pending split for visibility``

On parent `6087b08b`, `scripts/agent-test.sh --filter "FullyQualifiedName~applyOpsForSync Replace mismatch" shared` passed. Passed: 1. Failed: 0.

[Projects overview](plan/index.md) stays on [11 — Type while others change](plan/client-never-fails/issues/11-type-while-others-change/11-type-while-others-change-ticket.md). 31 — Split test crashes on the new line is later in the list, and 11 — Type while others change is still the next ticket.
