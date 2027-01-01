# Multi-client sync

Category: Capability

See Also

[Server](server.md)

[Persistence model](persistence-model.md)

[HTTP contract](http-contract.md)

Endpoint and JSON detail for the implemented API.

[Undo](doc/undo.md)

Multi-client sync is last-write-wins by arrival order on the server, and the running server and client use this baseline.

## Job

[x] The server applies the last write by arrival order.
[x] The client does not merge.
[x] A later submit can overwrite a concurrent edit from another client.
[ ] Graph-to-Browser residency: want-driven.

## Protocol

[x] The client posts events and a want list to `POST /ambit/changes`. Wire: [HTTP contract](http-contract.md).
[o] The server applies each new event in order. The same `submissionId` returns the stored event.
[ ] The server applies each new event in order. The same `orderId` returns the stored event. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 16 Order carries its envelope fields.
[x] When the graph changes, the server appends the event and auto-persists affected document artifacts under `DataDir`. Detail: [Persistence model](persistence-model.md).
[x] The Browser uses the changes response and the poll response on separate paths.
[x] The Browser skips any incoming Event whose event id is at or below its current event pointer, applies higher-id Events in stored order, and installs any Want answer afterward so prefix-capable Replace ops never append twice.
[x] The Browser polls `POST /ambit/poll` on a 5 second interval, on window focus, and when activity wakes an inactive poll. Wire: [HTTP contract](http-contract.md).
[x] When the client is behind, poll returns the event tail. `Update.applyPollDataOutdated` in `src/Client/Update.fs` applies a non-empty tail when `pending` is empty. It applies a non-empty Notice-only tail when `pending` is non-empty, keeps that queue, and `SyncPlanner.tryStartSubmit` submits it. A tail with any other body, or an empty tail, while `pending` is non-empty stays `DataOutdated`. An `Error` from `SyncLogic.applySyncResponse` stays `DataOutdated`, except a failed undo of one pending edit during catch-up. The graph comes from `GET /ambit/state` on initial load or on resync.
[x] `pollDone` in `src/Client/Update.fs` calls `appendStartedSubmit` after the Poll settles. `SyncPlanner.tryStartSubmit` posts `pending` when the resulting `syncState` is `Idle` and that queue is not empty.
[x] That tail is every Event after the client event id. An id from before this process returns those Events.
[ ] Multi-document routes live under `/documents/{docId}`.
[ ] The server can push on a WebSocket instead of poll, or in addition to poll.

## Catch-up

Catch-up undoes pending edits, applies the Server events, and reapplies the remaining pending edits.

[x] `SyncLogic.applySyncResponse` in `src/Shared/SyncLogic.fs`: a failed old-value check undoes the other pending edits in `ResidentProjection.applyOpForSyncAllowing`, applies the Server op, then `SyncLogic.reapplyLeftoverPending` reapplies each pending edit whose `submissionId` is absent from the played events.
[x] `SyncLogic.consumeCatchUpPoll`: replay starts from `CatchUpBaseline.graph` and `CatchUpBaseline.eventId`, then leftover pending is reapplied.
[x] `SyncLogic.reconcileExternalAck` notes `SyncInfo.catchUp`. When `catchUp` is absent, `SyncLogic.undoPendingGraph` builds that baseline.
[x] `CatchUpBaseline` in `src/Shared/ViewModelSync.fs` holds `eventId` and `graph`. The displayed Graph stays `VM.graph` and `ClientSyncState.graph`.
[x] `ResidentProjection.undoPendingEvents` in `src/Shared/ResidentProjection.fs` undoes the edits from last to first and returns the first Invalid undo on the starting Graph. `ResidentProjection.undoAllPending` skips the Server echo, then calls that fold. `SyncLogic.undoPendingGraph` calls that fold and returns `Error` for an Invalid undo.
[x] `ResidentProjection.undoOnePendingEvent` applies the inverse ops, then `Op.undo` removes a Node created by `Op.NewNode` or `Op.NewSpecialNode`.
[x] A pending edit that fails to apply stays in `pending` and stays off the displayed Graph. `SyncLogic.applyPendingEvent`.
[x] A failed undo names the edit: `Undo of pending edit '{commandName}' failed: {reason}`. `ResidentProjection.pendingUndoFailure`.
[x] `Update.applyFailure` in `src/Client/Update.fs` calls `rejectPending` for that text. `rejectPending` clears `pending` and sets `syncState` to `ServerRejected` when `pending` holds the failed edit. `SyncPlanner.tryStartPoll` emits no Poll.
[x] `SyncLogic.reconcileExternalAck` returns `AckReconcile.Rejected` when the baseline undo fails. `Update.applySubmitResponse` calls `rejectPending`.
[x] `SyncRiskAlert.serverRejectedAlertText` in `src/Shared/SyncRiskAlert.fs` adds `Reload the page to resync. Your unsaved changes will be lost.`
[x] A reapplied `Op.NewNode` or `Op.NewSpecialNode` keeps the `updateTime` that `Node.Create` stamps. [Op](op.md).

## Endpoints

[x] State, poll, changes, load, and the change-success JSON: [HTTP contract](http-contract.md).
[ ] Sync uses sequence-based concurrency and returns 409 for a stale response.
[o] Undo and redo stay on the client. The client posts undo and redo events.
[ ] Undo and redo stay on the client. The client places `Order.Undo` or `Order.Redo` of the target `EventId`. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 1 Logged as placed.
[ ] The server exposes undo and redo endpoints with explicit conflict rules.

## State

[x] The server cursor is the event id. The HTTP names are on [HTTP contract](http-contract.md).
[x] `graph`: the current authoritative Graph.
[x] `history`: the in-process change history. It mirrors applied ops.

## Message log

[x] The append-only Event sequence is the PostgreSQL `events` table.
[x] On startup the server replays from the log after the stored revision checkpoint.
[x] In-process `History` mirrors applied changes for the running process. `History` is not the durable store.
[o] After each accepted change, the server commits to the database and auto-persists correlated document artifacts under `DataDir`.
[x] Persistence runs automatically after an accepted change.

## Explanation

A changes response carries the want answer, so the body stays smaller than a full graph.

[o] Undo and redo server endpoints are deferred, so history stays on the client and inverse ops travel in a normal event.
[ ] History stays on the client. The client places `Order.Undo` or `Order.Redo` of the target `EventId`. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 1 Logged as placed.

Fewer than five clients edit, and edits are infrequent, so the MVP accepts that overwrite.
