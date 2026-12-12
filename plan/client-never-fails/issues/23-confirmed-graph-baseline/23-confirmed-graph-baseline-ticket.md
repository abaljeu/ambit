# 23 — Confirmed-graph baseline
**Status**: refactor
One job: The Browser's existing event reconcile (undo pending edits, replay the Server events, reapply the remaining pending edits) gives the same correct Graph when a pending edit created a Node, so a replayed or reapplied Node creation keeps that Node's Header, text, and child list. Alan's rule of 2026-12-11 in [Client never fails on server data](plan/client-never-fails/project.md) is the reason: the event reconcile path stays, and it must be idempotent, or as nearly so as possible. Alan rescoped this ticket on 2026-12-11: for tickets 21–25 nothing should be new or become complicated, so this ticket adds no second stored Graph, keeps the existing reconcile and the catch-up snapshot, and fixes only the concrete idempotence defects in that path. The title stays as it is until Alan chooses a new one; the suggested title is "23 — Idempotent reconcile for Node creations".

Type: bug-fixing
Blockers: [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md)

## Design

[x] No second Graph is added. `VM.graph`, `ClientSyncState.graph`, `SyncInfo.catchUp`, and `CatchUpBaseline` stay as they are.
[x] The existing reconcile stays: undo pending edits to the baseline, replay the Server events, reapply the remaining pending edits.
[x] When the reconcile undoes pending edits, a pending `Op.NewNode` or `Op.NewSpecialNode` is undone too, so the Node it created leaves the Graph, as `Op.undo` already does for a local undo of a creation.
[x] Applying `Op.NewNode` or `Op.NewSpecialNode` for an id that the Graph already holds leaves that Node's Header and child list as they are.
[x] `Op.invertAll` and `Ev.inverseOps` stay as they are, because local undo and redo and the Server use them, and local undo of a creation keeps the detached Node on purpose.
[x] A pending edit that no longer applies stays in the pending queue and is left off the displayed Graph, as today. Reporting and dropping it is not part of this ticket.
[x] Alan, 2026-12-12: during catch-up, undo of a pending edit returns the failure. `ResidentProjection.undoAllPending` and `SyncLogic.undoPendingGraph` return that failure. `Op.withoutCreatedNodes` is removed.
[x] That failure names the edit's `commandName`. `Update.applyFailure` calls `rejectPending`. The sync state becomes `ServerRejected`. `SyncRiskAlert.serverRejectedAlertText` adds the reload sentence.
[x] A reapplied `Op.NewNode` keeps the `updateTime` that `Node.Create` stamps. ``creation undo in the Poll reconcile`` compares `{ made with updateTime = header.updateTime }`.
[x] The length of `Op.applyAllowed` stays for the refactor step.

## Inputs

### Working

[x] `SyncLogic.applySyncResponse` in `src/Shared/SyncLogic.fs` (lines 241–255) is the reconcile for a Poll, Load, or Notice-tail reply. It folds events with `foldProjectedEvents`, which undoes pending inside `ResidentProjection.applyOpForSyncAllowing` when an old-value check fails, then reapplies leftover pending when `undidPending` is true.
[x] `SyncLogic.applyWantPreservingPending` in `src/Shared/SyncLogic.fs` (lines 260–266) installs a Want answer on `state.graph` and leaves `pending` as it is.
[x] `SyncLogic.consumeCatchUpPoll` in `src/Shared/SyncLogic.fs` (lines 483–500) is the catch-up reconcile. It starts from `baseline.graph` and `baseline.eventId`, replays the Poll events, and reapplies leftover pending.
[x] `SyncLogic.reconcileExternalAck` in `src/Shared/SyncLogic.fs` (lines 502–523) notes a catch-up baseline. When `syncInfo.catchUp` is `None`, it builds the baseline with `undoPendingGraph state syncInfo.pending`.
[x] `SyncLogic.finishReconcileAck` in `src/Shared/SyncLogic.fs` (lines 571–607) and `SyncLogic.reconcileAck` (lines 609–624) are the acknowledgement reconcile. They match the confirmation and project suffix ops.
[x] `SyncLogic.undoPendingGraph` in `src/Shared/SyncLogic.fs` undoes pending Events in reverse through `ResidentProjection.undoOnePendingEvent`. An Invalid inverse is `Error`. `SyncLogic.reconcileExternalAck` returns `AckReconcile.Rejected` with that error.
[x] `ResidentProjection.undoAllPending` in `src/Shared/ResidentProjection.fs` undoes the other pending Events in reverse through the same function. An Invalid inverse is `ApplyResult.Invalid` with `ResidentProjection.pendingUndoFailure`. `ResidentProjection.applyOpForSyncAllowing` returns that failure and does not apply the Server op.
[x] `ResidentProjection.pendingOps` in `src/Shared/ResidentProjection.fs` (lines 109–115) leaves out the pending Event whose `submissionId` equals the Server Event's `submissionId`, so a Server echo of the client's own edit does not undo that edit.
[x] `ResidentProjection.applyOpForSyncAllowing` in `src/Shared/ResidentProjection.fs` (lines 137–156) retries a Server op after `undoAllPending` when an old-value check fails. `projectChangeApply` in `src/Shared/SyncLogic.fs` (lines 128–147) sets `undidPending` when that retry leaves a note, so leftover pending is reapplied.
[x] `SyncLogic.applyPendingEvent` in `src/Shared/SyncLogic.fs` (lines 215–220) reapplies one pending Event and keeps the Graph when the apply is Invalid.
[x] `SyncLogic.reapplyLeftoverPending` in `src/Shared/SyncLogic.fs` (lines 222–233) folds `applyPendingEvent` over pending Events whose `submissionId` is absent from the played list, leaves `state.pending` unchanged, and writes no report.
[x] `Op.invertAll` in `src/Shared/History.fs` (lines 451–458) drops `Op.NewNode` and `Op.NewSpecialNode`, so undoing a pending Node creation leaves that Node in the Graph. `Ev.inverseOps` (lines 548–549) uses `Op.invertAll`. This drop is on purpose for local undo: `create inverse retains detached nodes and Redo reconnects their identities` in `tests/Shared.Tests/ClientHistoryTests.fs` and `Ev.inverseOps inverts EventBody ops and drops NewNode` in `tests/Shared.Tests/OpListApplyTests.fs` expect it. `ClientHistory.invertAs` and `src/Server/Core/CoreEventDispatch.fs` also read `Ev.inverseOps`.
[x] `Op.undo` in `src/Shared/History.fs` (lines 460–505) removes the Node for `Op.NewNode` and `Op.NewSpecialNode`. The reconcile undos do not use `Op.undo`; they apply inverse ops.
[x] `Op.NewNode` apply in `src/Shared/History.fs` (lines 317–326) and `Op.NewSpecialNode` apply (lines 349–371) call `Graph.addDetachedNode`. `GraphBuild.addDetachedNode` in `src/Shared/GraphBuild.fs` (lines 287–295) replaces the Header when the id is already present and adds `childMap` key `[]` only when the id is new, so a reapplied creation can reset the Header. `Node.Create` stamps `updateTime` with the current time, so the replacement Header also carries a new time.
[x] A Server echo of the client's own `SetText`, `SetClasses`, `SetName`, or `Replace` fails its old-value check, because the edit is already on the displayed Graph. That failure undoes the other pending edits and sets the note, so leftover pending is reapplied afterwards. A Server echo of the client's own `Op.NewNode` or `Op.NewSpecialNode` succeeds instead, because `addDetachedNode` replaces the Header, so no undo and no reapply follow. A later pending edit of that created Node's text, classes, or name is then lost from the displayed Graph while it stays in the pending queue. This is the concrete idempotence defect behind the Header reset.
[x] In `src/Shared`, only the `Op.NewNode` and `Op.NewSpecialNode` applies call `Graph.addDetachedNode`. `DocumentColdParse.stubPasteGraph` in `src/Shared/documents/DocumentColdParse.fs` calls it on a new empty Graph.
[x] `CatchUpBaseline` in `src/Shared/ViewModelSync.fs` (lines 24–26) holds `eventId` and `graph`. `SyncInfo.catchUp` holds it.
[x] `reconcileSubmit` in `src/Client/Update.fs` (lines 59–76) chooses `reconcileExternalAck` or `reconcileAck`.
[x] The model keeps the displayed Graph in `VM.graph` (`src/Shared/ViewModel.fs`) and `ClientSyncState.graph` (`src/Shared/ActorLive.fs`). `clientSyncState` in `src/Client/UpdateHelpers.fs` copies `VM.graph` into a new `ClientSyncState`. Pending edits are already on that Graph. `SyncLogic.applyLocalEvent` leaves `eventId` at the last Server event id.
[x] `SyncInfo.catchUp` is the only stored baseline. `reconcileExternalAck` writes it for an acknowledgement that needs catch-up, and builds it with `undoPendingGraph` when `catchUp` is `None`. `StatusView.renderSyncStatus`, `Update.pollWhileSettled`, and `SyncPlanner.tryStartPoll` read `catchUp` as the signal that a catch-up Poll is owed.
[x] The build of 2026-12-11 stopped before a second stored Graph. It counted 11 source files for the confirmed Graph, over the limit of 10. Its record is [23 — Confirmed-graph baseline build](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-build.md).
[x] This rebuild changes 4 source files: `src/Shared/History.fs`, `src/Shared/ResidentProjection.fs`, `src/Shared/SyncLogic.fs`, and `src/Client/Update.fs`.

### Reference

[x] [Size limit](plan/context/size-limit.md) caps a ticket at 8 source files and 4 tests added or changed. This rebuild changes 4 source files. It adds 1 test and updates 1 test.
[x] The 2026-12-11 Notes bullet in `plan/client-never-fails/project.md` states that the reconcile path stays and must be idempotent. The bullet names that path as undo to baseline, replay of Server events, and reapply of remaining client edits.
[x] Alan's rule of 2026-12-11 for tickets 21–25: these tickets correct behavior. Nothing should be new or become complicated. Prefer simplifying and removing over adding mechanism.

## Do not load

[x] Closed: the fill-only rule itself. [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) builds it, and this ticket uses it.
[x] Closed: parse-state representations. [25 — One parse-state representation](plan/client-never-fails/issues/25-one-parse-state-representation/25-one-parse-state-representation-ticket.md) changes them.
[x] Closed: local undo and redo in `SyncLogic.applyLocalUndo` and `applyLocalRedo`, and `Op.invertAll`. They stay.
[x] Closed: a second stored Graph, a confirmed Graph, and joining the reconcile paths into one path.
[x] Closed: reporting and dropping a pending edit that no longer applies.
[x] Closed: Server code.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Change the `Op.NewNode` and `Op.NewSpecialNode` applies in `src/Shared/History.fs` so that an id the Graph already holds leaves that Node as it is.
3. [x] Change `ResidentProjection.undoAllPending` so an Invalid inverse is returned, and a successful undo removes each created Node with `Op.undo`.
4. [x] Change `SyncLogic.undoPendingGraph` the same way. `SyncLogic.reconcileExternalAck` returns `AckReconcile.Rejected` for that failure. `Update.applyFailure` calls `rejectPending`.
5. [x] Add the tests named in Outputs.
6. [x] Run the tests named in Outputs. ``creation undo in the Poll reconcile`` also counts the created id once.

## Outputs

[x] The defect fixes in `src/Shared/History.fs`, `src/Shared/ResidentProjection.fs`, `src/Shared/SyncLogic.fs`, and `src/Client/Update.fs`.
[x] Test — creation echo keeps later edits: a pending Node creation, followed by a pending text edit of the created Node, then a Server reply that carries the client's own creation Event, leaves the created Node with the later text, and leaves both edits in the pending queue.
[x] That test calls `SyncLogic.applySyncResponse` and reads the created Node's text, classes, and name on `ClientSyncState.graph`, and `ClientSyncState.pending`.
[x] Test — creation undo in the Poll reconcile: a pending Node creation attached under a parent, then a Server Event from another client that changes that parent's child list, leaves the displayed Graph equal to the Server Graph with the creation and its attachment reapplied, with the created Node's Header as the client made it.
[x] That test calls `SyncLogic.applySyncResponse` and reads the created Node's Header and its parent's child list on `ClientSyncState.graph`. The created id is in that child list once. The Header check is `{ made with updateTime = header.updateTime }`.
[x] Test — failed undo during catch-up stops sync and names the edit: a pending `Op.SetText` whose inverse is Invalid, then a Server `Op.SetText` that fails its old-text check, leaves `ServerRejected`, an empty pending queue, no further Poll, and an alert that names the edit and says to reload.
[x] That test calls `Update.update` with `PollDone` and reads `SyncInfo.syncState`, `SyncInfo.pending`, `SyncPlanner.tryStartPoll`, and `SyncRiskAlert.serverRejectedAlertText`.
[x] Test — creation undo in the catch-up baseline: an acknowledgement that needs catch-up while a Node creation is pending notes a baseline that does not hold the created Node.
[x] That test calls `SyncLogic.reconcileExternalAck` and reads `catchUp.graph` on the returned `SyncInfo`.
[x] Existing tests that stay unchanged and keep passing: `applySyncResponse re-applies trailing pending after precondition undo` and `consumeCatchUpPoll rewinds to baseline and preserves History` and `applySyncResponse re-applies pending after Want rewind` in `tests/Shared.Tests/SyncLogicTests.fs`, and `externalChanges ACK notes catch-up without rejecting or changing graph` in `tests/Shared.Tests/AckReconcileTests.fs`. Also unchanged: `create inverse retains detached nodes and Redo reconnects their identities` in `tests/Shared.Tests/ClientHistoryTests.fs` and `Ev.inverseOps inverts EventBody ops and drops NewNode` in `tests/Shared.Tests/OpListApplyTests.fs`.
[x] `plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md`

## Stop when

[x] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs more than 10 source files, and report the count.
[ ] Stop when the design needs a wire change.
[ ] Stop when a Want answer would alter a held Node.
[ ] Stop when the edit removes the reconcile of Server events with pending edits.
[ ] Stop when the edit adds a second stored Graph or changes `Op.invertAll`.
[ ] Stop when an existing test named in Outputs fails, and report which one.

## Check

[x] Run `scripts/agent-test.sh --filter` for each test the ticket names in Outputs, new and existing. The builder runs targeted tests only.
[x] All executed tests pass.
[x] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
