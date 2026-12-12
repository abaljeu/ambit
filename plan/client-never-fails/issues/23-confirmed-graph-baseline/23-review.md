# 23 — Confirmed-graph baseline

Ticket: [[23-confirmed-graph-baseline-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

`Op.applyAllowed` in `src/Shared/History.fs` returns `ApplyResult.Unchanged` when the Graph already holds the id, for `Op.NewNode` and for `Op.NewSpecialNode`. `ResidentProjection.undoOnePendingEvent` applies the inverse ops, then removes a created Node with `Op.undo`. An Invalid undo becomes `ResidentProjection.pendingUndoFailure`, and that text names `commandName`. `SyncLogic.undoPendingGraph` returns that failure. `Update.applyFailure` calls `rejectPending`. The sync state becomes `ServerRejected`. `SyncRiskAlert.serverRejectedAlertText` supplies the reload sentence. A reapplied `Op.NewNode` keeps the `updateTime` that `Node.Create` stamps. `Op.invertAll` stays as it is. Miss is empty, so the next step is refactor.

## 1. Standards

1. **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. Every printed binding is within 40 lines. The scanner reads `let internal` as the name `internal`, so the printed span is `ResidentProjection.applyOpAllowing` in `src/Shared/ResidentProjection.fs` (lines 9–33, 26 lines). `Update.applyFailure` is lines 159–164 (6 lines). `ResidentProjection.undoOnePendingEvent` is lines 154–167 (14 lines). No added source line exceeds 100 characters. The scan printed no glossary phrase and no bare id. `src/Shared/History.fs` is 673 lines. `src/Shared/ResidentProjection.fs` is 580 lines. `src/Shared/SyncLogic.fs` is 632 lines. `src/Client/Update.fs` is 735 lines.
2. **Function length.** **Hard.** `Op.applyAllowed` in `src/Shared/History.fs` is lines 313–396 (84 lines). On `origin/staging` the same function is 79 lines. The limit is 40 lines per function. Rule: [[.agents/rules/fsharp-source.md]], "40 lines or less per function." The ticket leaves this length for the refactor step.
3. **Duplicated undo fold.** **Judgement.** Duplicated Code. `ResidentProjection.undoAllPending` in `src/Shared/ResidentProjection.fs` and `SyncLogic.undoPendingGraph` in `src/Shared/SyncLogic.fs` both reverse the pending list, fold `ResidentProjection.undoOnePendingEvent`, and stop at the first failure. Alan decides this item.

```
let step acc event =
    match acc with
    | ApplyResult.Invalid _ -> acc
    | ApplyResult.Changed current
    | ApplyResult.Unchanged current ->
        match undoOnePendingEvent event current with
        | ApplyResult.Invalid (_, reason) ->
            ApplyResult.Invalid(state, reason)
        | ApplyResult.Unchanged _ -> acc
        | ApplyResult.Changed next -> ApplyResult.Changed next
List.fold step (ApplyResult.Unchanged state) events
```

```
pending
|> List.rev
|> List.fold
    (fun acc event ->
        match acc with
        | Error _ -> acc
        | Ok graph -> step graph event)
    (Ok state.graph)
```

## 2. Spec

1. **One job.** No findings. The ticket names no spec story. This score uses the One job and the Design list.
2. **Held creation.** No findings. `Op.applyAllowed` returns `ApplyResult.Unchanged` for an id the Graph already holds, so the Header and the child list stay. ``creation echo keeps later edits`` in `tests/Shared.Tests/SyncLogicTests.fs` reads that Header, including text, classes, name, and `updateTime`, and it reads both Events in `pending`.
3. **Reapplied creation.** No findings. After undo, `SyncLogic.reapplyLeftoverPending` applies `Op.NewNode` again. `Node.Create` stamps `updateTime`. ``creation undo in the Poll reconcile`` compares `{ made with updateTime = header.updateTime }` and reads the created id once in the parent's child list.
4. **Failed undo.** No findings. `ResidentProjection.undoOnePendingEvent` returns `ResidentProjection.pendingUndoFailure`. `Update.applyFailure` calls `rejectPending`. The sync state becomes `ServerRejected`. The pending queue becomes empty. `SyncPlanner.tryStartPoll` emits no Poll. ``failed undo during catch-up stops sync and names the edit`` reads an alert that contains the edit's `commandName` and `Reload the page`.
5. **Catch-up baseline.** No findings. `SyncLogic.reconcileExternalAck` builds `SyncInfo.catchUp` with `SyncLogic.undoPendingGraph`. ``creation undo in the catch-up baseline`` reads a baseline Graph that lacks the created id, and the parent's child list is empty.
6. **Stored Graphs.** No findings. `VM.graph`, `ClientSyncState.graph`, `SyncInfo.catchUp`, and `CatchUpBaseline` stay the stored Graphs. `Op.invertAll` stays as it is.

## 3. Arch

1. **Reconcile modules.** No findings. Arch section 2 item 1 names `src/Shared/SyncLogic.fs` for undo and replay, and `src/Client/Update.fs` for PollDone. Item 3 names `src/Shared/ResidentProjection.fs` for `applyOpAllowing`. Item 8 names `src/Shared/History.fs`. Section 1 item 15 keeps `ServerRejected`. The diff stays in those four files.

## 4. Tests

1. **Targeted run.** This review ran `scripts/agent-test.sh --filter` for the ten tests Outputs names. Shared passed 9, failed 0. Server passed 1, failed 0. The full suite stayed unrun, so `scripts/check-test.sh` has no pid from this review.
2. **Creation echo.** ``creation echo keeps later edits`` in `tests/Shared.Tests/SyncLogicTests.fs` calls `SyncLogic.applySyncResponse` through `requireSync`. It reads the created Node's text, classes, name, the whole Header, and `ClientSyncState.pending`.
3. **Poll reconcile.** ``creation undo in the Poll reconcile`` in `tests/Shared.Tests/SyncLogicTests.fs` calls `SyncLogic.applySyncResponse`. It reads the Header with `{ made with updateTime = header.updateTime }` and the parent's child list. The created id is in that list once.
4. **Catch-up baseline.** ``creation undo in the catch-up baseline`` in `tests/Shared.Tests/AckReconcileTests.fs` calls `SyncLogic.reconcileExternalAck` and reads `catchUp.graph`. The created id is absent from `nodes`. The parent's child list is empty.
5. **Failed undo.** ``failed undo during catch-up stops sync and names the edit`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Update.update` with `PollDone`. It reads `SyncInfo.syncState`, `SyncInfo.pending`, `SyncPlanner.tryStartPoll`, and `SyncRiskAlert.serverRejectedAlertText`. The alert contains `Rename line` and `Reload the page`.
6. **Existing tests.** The diff appends the new tests. These six keep the assertions they had: ``applySyncResponse re-applies trailing pending after precondition undo``, ``consumeCatchUpPoll rewinds to baseline and preserves History``, and ``applySyncResponse re-applies pending after Want rewind`` in `tests/Shared.Tests/SyncLogicTests.fs`; ``externalChanges ACK notes catch-up without rejecting or changing graph`` in `tests/Shared.Tests/AckReconcileTests.fs`; ``create inverse retains detached nodes and Redo reconnects their identities`` in `tests/Shared.Tests/ClientHistoryTests.fs`; ``Ev.inverseOps inverts EventBody ops and drops NewNode`` in `tests/Shared.Tests/OpListApplyTests.fs`.
7. **Helpers.** The new tests use these helpers.
   - `requireSync`, `graphAfterOps`, and `pendingChange` in `tests/Shared.Tests/SyncLogicTests.fs`
   - `clientState`, `sending`, and `expectApplied` in `tests/Shared.Tests/AckReconcileTests.fs`
   - `pollingRootModel`, `residencyFixture`, `modelFor`, and `submitsBatch` in `tests/Server.Tests/BrowserResidencyClientTests.fs`
   - `ClientSyncState.create` in `src/Shared/ActorLive.fs`
   - `ClientHistory.mintChange` and `ClientHistory.clear` in `src/Shared/ClientHistory.fs`
   - `Graph.create`, `Graph.newNode`, `Graph.replace`, and `Graph.children` in `src/Shared/GraphOps.fs`
   - `EventIdFixtures.storedId` in `tests/Shared.Tests/EventIdFixtures.fs`

## 5. Miss

1. No findings.

## 6. Found elsewhere

1. **Ticket 28 build sentence.** Accepted.
   - **Problem.** `plan/client-never-fails/issues/28-undo-succeeds-in-unparsed-document/28-build.md` says `ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph` still keep the prior Graph when an inverse is Invalid.
   - **Fix.** Leave that file as the record of [28 — Undo succeeds inside an unparsed document](../28-undo-succeeds-in-unparsed-document/28-undo-succeeds-in-unparsed-document-ticket.md). This ticket's `ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph` return the failure.
