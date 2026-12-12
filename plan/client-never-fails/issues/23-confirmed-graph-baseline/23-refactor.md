# 23 — Confirmed-graph baseline

Check: pass

Ticket: [23 — Confirmed-graph baseline](23-confirmed-graph-baseline-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

Review: [23 — Review](23-review.md)

## Stage

[x] Stage is refactor in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. applyAllowed length

[x] Alan on 2026-12-12: shorten `Op.applyAllowed` in `src/Shared/History.fs` to 40 lines or fewer by extracting helpers.
[x] `Op.addDetachedWhenAbsent` is lines 315–327 (13 lines). `Node.Create` runs only when the id is absent, so `updateTime` stays the stamp of that call.
[x] `Op.applyNewNode` is lines 328–342 (15 lines).
[x] `Op.applyNewSpecialNode` is lines 343–372 (30 lines).
[x] `Op.applyReplace` is lines 373–395 (23 lines).
[x] `Op.applySetUpdateTime` is lines 396–414 (19 lines).
[x] `Op.applyAllowed` is lines 415–440 (26 lines).

## 2. One pending-undo fold

[x] Alan on 2026-12-12: merge the duplicated pending-undo fold. An Invalid undo is returned.
[x] `ResidentProjection.undoPendingEvents` in `src/Shared/ResidentProjection.fs` is lines 170–184 (15 lines).
[x] That fold undoes the edits from last to first and stops at the first Invalid undo.
[x] An Invalid undo is `ApplyResult.Invalid` on the starting Graph.
[x] `ResidentProjection.undoAllPending` filters out the Server echo, then calls `ResidentProjection.undoPendingEvents`.
[x] `SyncLogic.undoPendingGraph` calls `ResidentProjection.undoPendingEvents` and returns that failure as `Error`.

## 3. Behavior held

[x] `Op.invertAll` stays as it is.
[x] `VM.graph`, `ClientSyncState.graph`, `SyncInfo.catchUp`, and `CatchUpBaseline` stay the stored Graphs.
[x] A reapplied `Op.NewNode` keeps the `updateTime` that `Node.Create` stamps.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 1.
[x] The new bindings are within 40 lines. `Op.applyAllowed` is 26 lines. `src/Shared/History.fs` is 717 lines.
[x] The scanner reads `let internal` as the name `internal`, so the printed span is `ResidentProjection.applyOpAllowing` in `src/Shared/ResidentProjection.fs` (lines 9–34, 26 lines).
[x] `ResidentProjection.undoPendingEvents` is lines 170–184 (15 lines). `ResidentProjection.undoAllPending` is lines 185–193 (9 lines). `SyncLogic.undoPendingGraph` is lines 196–208 (13 lines).
[x] `src/Shared/ResidentProjection.fs` is 586 lines. `src/Shared/SyncLogic.fs` is 623 lines.
[x] The scan exits 1 on `23-review.md` line 51 at four bare section ids, and on line 76 at `Ticket 28`.

## 5. Tests

[x] `scripts/agent-test.sh --filter` for the tests Outputs names passed. Shared passed 9, failed 0. Server passed 1, failed 0.
[x] The filter covers these tests:
    - ``creation echo keeps later edits``
    - ``creation undo in the Poll reconcile``
    - ``creation undo in the catch-up baseline``
    - ``applySyncResponse re-applies trailing pending after precondition undo``
    - ``consumeCatchUpPoll rewinds to baseline and preserves History``
    - ``applySyncResponse re-applies pending after Want rewind``
    - ``externalChanges ACK notes catch-up without rejecting or changing graph``
    - ``create inverse retains detached nodes and Redo reconnects their identities``
    - ``Ev.inverseOps inverts EventBody ops and drops NewNode``
    - ``failed undo during catch-up stops sync and names the edit``
[x] The full suite stayed unrun.

## 6. Overview

[x] [Projects overview](../../../index.md) keeps this ticket as the next ticket.
