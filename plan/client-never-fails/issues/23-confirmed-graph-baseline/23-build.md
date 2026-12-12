# 23 — Confirmed-graph baseline build

STOP: a durable confirmed Graph is a second stored Graph, and the edit needs 11 source files.

No source file was edited. The scope pass is in [23 — Confirmed-graph baseline](23-confirmed-graph-baseline-ticket.md).

## Why this stops

[ ] `VM.graph` and `ClientSyncState.graph` are the displayed Graph. Pending edits are already applied there.
[ ] `SyncInfo.catchUp` stores a baseline only while a catch-up Poll is owed. `reconcileExternalAck` builds that baseline with `undoPendingGraph`.
[ ] `clientSyncState` builds a new `ClientSyncState` from the VM on every reply. A confirmed Graph has to be copied in and written back, or the next reply loses it.
[ ] `VM.eventId` already stays at the last Server event id across `applyLocalEvent`. The new stored value is a second Graph.
[ ] Replacing `CatchUpBaseline` removes the graph snapshot and leaves the owed-Poll signal. `StatusView.renderSyncStatus`, `Update.pollWhileSettled`, and `SyncPlanner.tryStartPoll` read `catchUp.IsSome` for that signal.
[ ] `SearchDialog.installCarried` writes `VM.graph` only. A later reconcile that rebuilds the display from the confirmed Graph drops those carried Headers.
[ ] Alan's note for this run: stop when the confirmed Graph adds a concept, a type, or a path beyond replacing the current ones, or when the code becomes larger or harder to follow. This edit adds a Graph field and a write-back at every caller that copies `state.graph` onto `VM.graph`.

## Source files

The count is 11.

- `src/Shared/SyncLogic.fs` — one apply onto the confirmed Graph, then pending on top
- `src/Shared/ResidentProjection.fs` — remove the inverse undo inside `applyOpForSyncAllowing`
- `src/Shared/ActorLive.fs` — carry the confirmed Graph on `ClientSyncState`
- `src/Shared/ViewModelSync.fs` — store that Graph on `SyncInfo` and remove `CatchUpBaseline`
- `src/Shared/SyncPlanner.fs` — poll from the confirmed event id when catch-up is owed
- `src/Client/Update.fs` — Poll, Load, acknowledgement, catch-up, `stateLoaded`, and `bootGraphApplied`
- `src/Client/UpdateWorkspaceSync.fs` — `reconcileWorkspaceAck` and `applyAndPostSync`
- `src/Client/SyncAnswer.fs` — Want install on the confirmed Graph
- `src/Client/UpdateHelpers.fs` — `clientSyncState` copies the confirmed Graph in
- `src/Client/StatusView.fs` — the owed-Poll signal after `CatchUpBaseline` is gone
- `src/Client/SearchDialog.fs` — `installCarried` fills the confirmed Graph

`src/Client/App.fs` can stay. `stateLoaded` can set the confirmed Graph to the loaded Server Graph, and `mergePendingAfterLoad` already keeps the rest of `syncInfo` while it puts pending edits on `VM.graph`.

## Tests the ticket does not name

These facts would fail under the new rule. The ticket does not say to change them. They were left as they are.

- ``applySyncResponse re-applies trailing pending after precondition undo`` in `tests/Shared.Tests/SyncLogicTests.fs` keeps the conflicting edit in `pending` while `graph` shows the Server text
- ``externalChanges ACK notes catch-up without rejecting or changing graph`` in `tests/Shared.Tests/AckReconcileTests.fs` reads `catchUp.graph` for the undone text
- ``consumeCatchUpPoll rewinds to baseline and preserves History`` in `tests/Shared.Tests/SyncLogicTests.fs` passes a separate `CatchUpBaseline`
- ``applySyncResponse re-applies pending after Want rewind`` in `tests/Shared.Tests/SyncLogicTests.fs` expects a Want answer with an empty event list to leave pending on the displayed Graph

## Ask

Keep the inverse undo, and store the confirmed Graph in a later ticket that is allowed a second Graph and these 11 files? Or name a smaller cut that deletes the inverse undo without a second Graph?
