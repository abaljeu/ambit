Check: pass

# 23 — Confirmed-graph baseline

## 1. Current

[[../../../../doc/current/sync-mvp.md]]

[x] Catch-up undoes pending edits, applies the Server events, and reapplies the remaining pending edits.
[x] A failed undo of one pending edit names that edit, clears `pending`, and sets `syncState` to `ServerRejected`. Poll stops.
[x] The alert adds `Reload the page to resync. Your unsaved changes will be lost.`
[x] A reapplied `Op.NewNode` or `Op.NewSpecialNode` keeps the `updateTime` that `Node.Create` stamps.

[[../../../../doc/current/op.md]]

[x] NewNode and NewSpecialNode: an id the Graph already holds leaves that Node's Header and its child list. `Node.Create` runs only when the id is absent.

[[../../../../doc/current/http-contract.md]]

[x] Poll: an `Error` from `SyncLogic.applySyncResponse` stays `DataOutdated`, except a failed undo of one pending edit during catch-up.

## 2. User

[[../../../../doc/user/guide/multi-client-sync.md]]

[x] A failed undo of one unsent edit during catch-up stops sync.
[x] The error names that edit.
[x] The error tells you to reload the page.
[x] The error says your unsaved changes will be lost.

## 3. Found elsewhere

[x] [23 — Review](23-review.md) accepts leaving [28 — Undo succeeds inside an unparsed document](../28-undo-succeeds-in-unparsed-document/28-build.md) as that ticket's build record. `ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph` return the failure. This step leaves that file as it is.

## 4. Stage

[x] Stage is doc in [CONTEXT.md](CONTEXT.md).
[x] Status stays `doc` until Alan tries the program.
[x] [Projects overview](../../../index.md) stays on [23 — Confirmed-graph baseline](23-confirmed-graph-baseline-ticket.md).
