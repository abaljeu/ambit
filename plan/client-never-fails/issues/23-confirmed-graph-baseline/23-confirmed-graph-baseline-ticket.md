# 23 — Confirmed-graph baseline
**Status**: build
One job: The Browser shows the Graph as the Server last confirmed it, with the edits still waiting for confirmation applied on top, so reapplying the same Server reply changes nothing and a pending edit that no longer applies is reported and dropped. Alan's rule of 2026-12-11 in [Client never fails on server data](plan/client-never-fails/project.md) is the reason: the event reconcile path stays, and it must be idempotent, or as nearly so as possible.

Type: bug-fixing
Blockers: [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md)

## Design

[ ] The Browser keeps a confirmed Graph at the last confirmed event id.
[ ] Server events, acknowledgements, and fill-only Want answers apply only to the confirmed Graph.
[ ] The displayed Graph is the confirmed Graph with the pending edits applied on top. No inversion of pending edits is needed.
[ ] Applying the same Server reply twice gives the same result.
[ ] A pending edit that no longer applies to the confirmed Graph is reported to the outliner and dropped, so the displayed Graph and the pending queue never disagree.
[ ] The four reconcile paths and the catch-up snapshot become one path.

## Inputs

### Working

[ ] `SyncLogic.applySyncResponse` in `src/Shared/SyncLogic.fs` (lines 241–255) is the reconcile for a Poll, Load, or Notice-tail reply. It folds events with `foldProjectedEvents`, which undoes pending inside `ResidentProjection.applyOpForSyncAllowing` when an old value does not match, then reapplies leftover pending when `undidPending` is true.
[ ] `SyncLogic.applyWantPreservingPending` in `src/Shared/SyncLogic.fs` (lines 260–266) installs a Want answer on `state.graph` and leaves `pending` as it is.
[ ] `SyncLogic.consumeCatchUpPoll` in `src/Shared/SyncLogic.fs` (lines 483–500) is the catch-up reconcile. It starts from `baseline.graph` and `baseline.eventId`.
[ ] `SyncLogic.reconcileExternalAck` in `src/Shared/SyncLogic.fs` (lines 502–523) notes a catch-up baseline. When `syncInfo.catchUp` is `None`, it builds the baseline with `undoPendingGraph state syncInfo.pending`.
[ ] `SyncLogic.finishReconcileAck` in `src/Shared/SyncLogic.fs` (lines 571–607) and `SyncLogic.reconcileAck` (lines 609–624) are the acknowledgement reconcile. They match the confirmation and project suffix ops.
[x] `SyncLogic.undoPendingGraph` in `src/Shared/SyncLogic.fs` (lines 196–213) is one inverse-op undo. It applies `Ev.inverseOps` in reverse order and keeps the Graph as it was when an inverse is Invalid.
[x] `ResidentProjection.undoAllPending` in `src/Shared/ResidentProjection.fs` (lines 117–127) is the second inverse-op undo. It applies `Op.invertAll pendingOps` and returns Unchanged when that fails.
[x] `ResidentProjection.applyOpForSyncAllowing` in `src/Shared/ResidentProjection.fs` (lines 137–156) retries a Server op after `undoAllPending` when an old-value check fails.
[ ] `SyncLogic.applyPendingEvent` in `src/Shared/SyncLogic.fs` (lines 215–220) reapplies one pending Event and keeps the Graph when the apply is Invalid.
[ ] `SyncLogic.reapplyLeftoverPending` in `src/Shared/SyncLogic.fs` (lines 222–233) folds `applyPendingEvent` over pending Events whose `submissionId` is absent from the played list, leaves `state.pending` unchanged, and writes no report.
[x] `Op.invertAll` in `src/Shared/History.fs` (lines 451–458) drops `Op.NewNode` and `Op.NewSpecialNode`, so undoing a pending Node creation leaves that Node in the Graph.
[x] `Op.NewNode` apply in `src/Shared/History.fs` (lines 317–326) calls `Graph.addDetachedNode`. `GraphBuild.addDetachedNode` in `src/Shared/GraphBuild.fs` (lines 287–295) replaces the Header when the id is already present and adds `childMap` key `[]` only when the id is new, so a reapplied creation can reset the Header.
[x] `CatchUpBaseline` in `src/Shared/ViewModelSync.fs` (lines 24–26) holds `eventId` and `graph`. `SyncInfo.catchUp` holds it.
[ ] `reconcileSubmit` in `src/Client/Update.fs` (lines 59–76) chooses `reconcileExternalAck` or `reconcileAck`.
[x] The audit's source files for this change are `src/Shared/SyncLogic.fs`, `src/Shared/ResidentProjection.fs`, `src/Shared/ActorLive.fs`, `src/Shared/ViewModelSync.fs`, `src/Shared/SyncPlanner.fs`, `src/Client/Update.fs`, `src/Client/UpdateWorkspaceSync.fs`, `src/Client/SyncAnswer.fs`, and `src/Client/UpdateHelpers.fs`. That is 9 source files.
[x] The model keeps the displayed Graph in `VM.graph` (`src/Shared/ViewModel.fs`) and `ClientSyncState.graph` (`src/Shared/ActorLive.fs`). `clientSyncState` in `src/Client/UpdateHelpers.fs` copies `VM.graph` into a new `ClientSyncState`. Pending edits are already on that Graph. `SyncLogic.applyLocalEvent` leaves `eventId` at the last Server event id.
[x] `SyncInfo.catchUp` is the only stored baseline. `reconcileExternalAck` writes it for an acknowledgement that needs catch-up, and builds it with `undoPendingGraph` when `catchUp` is `None`. `StatusView.renderSyncStatus`, `Update.pollWhileSettled`, and `SyncPlanner.tryStartPoll` read `catchUp` as the signal that a catch-up Poll is owed.
[x] Callers of `applySyncResponse` read the returned `graph` as the displayed Graph: `submitPendingAfterNotices` and `bootGraphApplied` in `src/Client/Update.fs`, `withAppliedSync` in `src/Client/UpdateActorLive.fs` (used by `applyPollDataOutdated`, `pollWhileUploading`, `applyEmptyCatchUp`, and `applyUnstatedPoll`), and `Program.applyBootNovel`.
[x] Callers of `applyWantPreservingPending` read the returned `graph` as the displayed Graph: `applyIgnoredSubmitAnswer` and `finishAppliedSubmit` in `src/Client/Update.fs`, `applyCatchUpAnswer` in `src/Client/Update.fs`, and `applyAndPostSync` in `src/Client/UpdateWorkspaceSync.fs`.
[x] `applyCatchUpEvents` reads the `consumeCatchUpPoll` result through `applyCatchUpAnswer`, which copies `answeredState.graph` onto `VM.graph`.
[x] `reconcileSubmit` and `reconcileWorkspaceAck` read the acknowledgement result Graph as the displayed Graph. `reconcileExternalAck` returns the Graph it was given. `finishReconcileAck` returns that Graph after suffix ops.
[x] `adjustModeAfterServerApply` in `src/Client/UpdateHelpers.fs` reads the displayed Graph from before the reply on the Poll, Load, and catch-up paths.

### Reference

[x] [Size limit](plan/context/size-limit.md) caps a ticket at 8 source files. [Slicing work 2](plan/context/slicing-work2.md) allows about 10 distinct source files. This ticket names 9 source files, which is over the size limit and within the slicing limit. If the build needs more than 10, it stops and reports the count to Alan.
[x] The 2026-12-11 Notes bullet in `plan/client-never-fails/project.md` states that the reconcile path stays and must be idempotent. The bullet names that path as undo to baseline, replay of Server events, and reapply of remaining client edits.

## Do not load

[x] Closed: the fill-only rule itself. [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) builds it, and this ticket uses it.
[x] Closed: parse-state representations. [25 — One parse-state representation](plan/client-never-fails/issues/25-one-parse-state-representation/25-one-parse-state-representation-ticket.md) changes them.
[x] Closed: local undo and redo in `SyncLogic.applyLocalUndo` and `applyLocalRedo`. They stay.
[x] Closed: Server code.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Expand the client state with the confirmed Graph and its confirmed event id.
3. [ ] Change the Poll, Load, acknowledgement, and catch-up replies so each applies its Server events and its fill-only Want answer to the confirmed Graph only.
4. [ ] Change the displayed Graph so it is the confirmed Graph with the pending edits applied on top, in queue order.
5. [ ] Change the pending reapply so a pending edit that no longer applies is reported in the model's result message and dropped from the pending queue.
6. [ ] Contract: remove the inverse-op undo of pending edits from the reconcile, the catch-up snapshot `CatchUpBaseline`, and the separate reconcile paths that the one path replaces.
7. [ ] Add the tests named in Outputs.

## Outputs

[ ] The confirmed Graph and one reconcile path in the files Inputs names.
[ ] Test — precision per edit kind: for each edit kind (text, classes, name, Node creation, and child-list Replace), a Server reply that confirms that edit leaves the displayed Graph equal to the Server Graph with the remaining pending edits applied.
[ ] That test calls `SyncLogic.applySyncResponse` once per edit kind and reads `ClientSyncState.graph`.
[ ] Test — Node creation: a pending Node creation that the Server confirms keeps its Header, text, and child list.
[ ] That test calls `SyncLogic.applySyncResponse` for a pending `Op.NewNode` and reads the Header, text, and child list on `ClientSyncState.graph`.
[ ] Test — idempotence: applying the same Server reply twice gives the same displayed Graph, the same confirmed Graph, and the same pending queue as applying it once.
[ ] That test calls `SyncLogic.applySyncResponse` twice and compares `ClientSyncState.graph`, the confirmed Graph on that record, and `ClientSyncState.pending`.
[ ] Test — conflict drop: a pending edit whose old value no longer matches the confirmed Graph is reported and removed from the pending queue, and the displayed Graph equals the confirmed Graph with the other pending edits applied.
[ ] That test calls `SyncLogic.applySyncResponse` and reads `ClientSyncState.applyDetail`, `ClientSyncState.pending`, and `ClientSyncState.graph`.
[ ] Test — catch-up equivalence: an acknowledgement that needs catch-up, followed by the catch-up Poll, gives the same displayed Graph as applying the same Server events in one reply.
[ ] That test calls `SyncLogic.reconcileExternalAck` and then `SyncLogic.consumeCatchUpPoll`, calls `SyncLogic.applySyncResponse` with the same Server events, and compares the two `ClientSyncState.graph` values.
[ ] Test — selection stays put: through Enter and Backspace with Server replies arriving between edits, the selected row stays the row being edited.
[ ] That test calls `Update.update` for the Enter and Backspace edits and for `SysMsg.PollDone`, and reads `VM.selectedNodes`.
[ ] `plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md`

## Stop when

[x] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[x] Stop when the edit needs more than 10 source files, and report the count.
[ ] Stop when the design needs a wire change.
[ ] Stop when a Want answer would alter a held Node.
[ ] Stop when the edit removes the reconcile of Server events with pending edits.

## Check

[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names in Outputs. The builder runs targeted tests only.
[ ] All executed tests pass.
[ ] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
