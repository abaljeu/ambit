Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is `origin/staging...HEAD` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3`, [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). The reviewed code is `e9ae73e4`.

One `applyEvent` call runs in this order:

- `CoreEventDispatch.persist` passes `CoreEventDispatch.captureStored` as the store step.
- `DbAgent.processPostEvents` calls `DbAgent.writePendingProjection`, then `DbAgent.applyBatch` builds the next graph in a local value.
- `DbAgent.storeThenPublish` calls the store step (`CoreEventDispatch.withConfirmedOps`, then `CoreEventDispatch.commit`, then `Database.appendEvent` on its own connection).
- On store Ok, `DbAgent.publishStoredChange` assigns `loaded.state`, calls `DbAgent.rememberFresh`, then `DbAgent.runProjection`.
- A projection Error keeps the `PendingProjection` through `DbAgent.keepFailedProjection`. The post returns Ok with the stored Event.
- `CoreEventDispatch.deliverFileStep` arms the file step and returns that Event. `CoreMailboxLoop.finishFileSteps` promotes the step on the store turn. The next turn that did not store runs `CoreEventDispatch.runFileStep` after that turn replies.
- `DbAgent.graphAtEvent` calls `DbAgent.flushRemember`, which runs `DbAgent.rememberWorkspaces`.
- `CoreMailboxLoop.logFileStepError` sends a file-step Error to `onError`. `DbAgent.logUnhandledException` and `FileAgent.createWithDependencies` append that Error to `errors.log` as `FILE-STEP` when the agent has a data directory.
- On store Error, `DbAgent.storeThenPublish` returns before `DbAgent.publishStoredChange`. `loaded.state` and the committed projection stay at the pre-post values.
- An Event with no ops stores in `CoreEventDispatch.persistNew`. `DbAgent.appendPersistedEvent` then sets the live event id.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The measure script printed `tests/Server.Tests/PersistApplyTests.fs:690 LONG (114)`. New source bindings are 40 lines or under. `DbAgent.publishStoredChange` is 19 lines. `DbAgent.processPostEvents` is 22 lines. `src/Server/Core/DbAgent.fs` is 800 lines. The file limit is 800.
- **Hard.** `tests/Server.Tests/PersistApplyTests.fs` line 690 is 114 characters. [F# source](../../../../.agents/rules/fsharp-source.md) says 100 characters or less per line on source code. The Outputs name ``a failed projection after a stored event advances the graph and the next edit writes both projections`` is 101 characters. A refactor that keeps that name leaves this `let` line over 100 characters.
- **Hard.** `orderGuardInstall` and `projectionFailInstall` in `tests/Server.Tests/PersistApplyTests.fs` embed the trigger scripts in F# strings. F# source limits an embedded SQL string to a tiny amount. The fix is a `.sql` fixture beside the tests.
- **Judgement — Overcomplication.** `CoreEventDispatch.persist` and `CoreEventDispatch.captureStored` pass a `ref` cell so the stored Event can leave `applyEvent`. F# source says pure functional F#. `LoadedPersist` already stores its fields in `ref` cells, and the scanner flags the `mutable` keyword, so this cell is a judgement. The `None` arm is the branch `Error "apply stored no event"`. Each `applyEvent` handler calls the store step on the Ok path. Fix: `applyEvent` returns the store step's Event with the `CoreChangesAccepted`. Source: [Smell baseline](../../../context/SMELLS.md).

```fsharp
let stored = ref None
match context.persist.applyEvent completed skipFile (captureStored context completed stored) with
| Error error -> Error error
| Ok accepted ->
    match stored.Value with
    | Some event -> Ok(event, accepted)
    | None -> Error "apply stored no event"
```

- **Judgement — Duplicated Code.** `DbAgent.appendPersistedEvent` and the `appendEvent` field in `FileAgent.coreMailboxAccess` each set the live event id only when `Ev.ops` is `None`.

```fsharp
match Ev.ops persisted with
| Some _ -> Ok ()
| None ->
    notePersistedEventId loaded persisted
    Ok ()
```

```fsharp
match Ev.ops event with
| None ->
    loaded.state.Value <-
        { loaded.state.Value with eventId = event.id }
| Some _ -> ()
```

- **Judgement — Overcomplication.** `DbAgent.deferredRemember` is a process-wide dictionary from `LoadedPersist` to the remember queue. `LoadedPersist` already holds `pendingProjection` for the same agent lifetime. The dictionary keeps every loaded agent. Fix: a field on `LoadedPersist`.

```fsharp
let private deferredRemember =
    ConcurrentDictionary<LoadedPersist, PendingProjection list ref>()
```

- **Judgement — Overcomplication.** `CoreMailboxLoop.laterSteps` and `CoreMailboxLoop.laterArmed` are process-wide dictionaries keyed by `MailboxContext`. The file-step queue has the same lifetime as that context. The dictionaries keep every context. Fix: fields on `MailboxContext`.

```fsharp
let private laterSteps =
    ConcurrentDictionary<MailboxContext, ResizeArray<LaterStep>>()

let private laterArmed =
    ConcurrentDictionary<MailboxContext, bool>()
```

## 2. Spec

- **Write before the projection.** `DbAgent.writePersistedEvent` calls `Database.appendEvent` on its own connection. That write auto-commits. `DbAgent.publishStoredChange` calls `DbAgent.runProjection` after the store step returns Ok.
- **Failed append.** `DbAgent.storeThenPublish` returns the store Error before `DbAgent.publishStoredChange`. `loaded.state`, the `PendingProjection`, and the committed projection stay at the pre-post values.
- **Store lookup Error.** `CoreEventDispatch.commit` returns the `tryStored` Error before `CoreEventDispatch.appendNew`. `DbAgent.storeThenPublish` drops the local graph.
- **Projection Error.** `DbAgent.publishStoredChange` assigns `loaded.state`, calls `DbAgent.rememberFresh`, stashes the record, and returns Ok. `DbAgent.writePendingProjection` writes that record before the next `applyBatch`. A second failure leaves the record in place. `DbAgent.keepFailedProjection` folds the new edit into that record. The projection write waits for a later post.
- **File step.** The mailbox post uses `CoreEventDispatch.postEventDeferringFile`. The reply returns the stored Event. `DbAgent.rememberWorkspaces` runs on the next `graphAtEvent`. `CoreEventDispatch.markAcceptedSpecials` runs on the next turn that did not store, after that turn replies. A file-step Error goes to `errors.log` as `FILE-STEP` and stays off the post result.
- **Decision 13 — Store the event before the projection.** The append is the first durable write. `DbAgent.validatePostChange` and `FileAgent.validatePostChange` validate. `DbAgent.persistLiveChange` checks that the persist stack is bound.
- **Unlimited event history.** The four spec stories stay on the startup and poll paths. The diff leaves `DbAgent.loadReconciled` and `DbAgent.eventsSince` as they stand.
- **Extra — prepared id and stored id.** `CoreEventDispatch.prepare` assigns `EventLog.nextId`. `DbAgent.applyOneEvent` stores that id on the graph. `CoreEventDispatch.appendNew` assigns `EventLog.nextId` again. The mailbox runs one post at a time, and the file step waits until after the post, so the two ids match on that path. ``a posted Change keeps the projection revision on the stored event id`` checks that match.
- **Extra — FileAgent accepted id.** `FileAgent.accepted` reads `loaded.state.Value.eventId` before `FileAgent.processPostEvents` assigns `newState`. That accepted id is the pre-post id. `DbAgent.acceptedFor` uses `pending.stateToStore.eventId`. `CoreMailboxLoop.replyPosted` replies with the stored Event id.
- **Unnamed — FileStep.** `CoreEventDispatch.FileStep` is a new internal type. The ticket names the file-step behavior and leaves the type unnamed.

## 3. Arch

- No findings. Section 4 flow paths (`DbAgent.loadReconciled` startup and the Poll read) stay as written. The write order sits outside those flows.

## 4. Tests

- **Suite.** `scripts/check-test.sh 2918` printed `DONE` and `/tmp/ambit-full-suite-20261208-052202.log`.
- **Server.** Passed 815, failed 0, skipped 1, total 816. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** Passed 1952, failed 0, skipped 4, total 1956. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``listForPush without git still returns walk``, and ``recover silently drops a stale Replace and freezes the parent's children empty``.
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` checks the error text, equal `eventId`, the child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` installs `orderGuardInstall`. The trigger rejects the `events` insert when `graph.revision` is at or past the new id. The test checks `graph.revision` equals the stored id, and that the Change row count rose by one.
- **Projection Error.** ``a failed projection after a stored event advances the graph and the next edit writes both projections`` checks Ok from the first post, the live graph at or past the stored id, `changedVersion` equal to that id, a `NodeUnpersisted` row for the File, an unchanged projection revision, and no `nodes` row. After the second post it checks Ok, both rows, and the write list `[first; second]`.
- **Store lookup Error.** ``a store Error before the append leaves nothing for the next edit to write`` checks the pre-post `eventId`, the first child absent from the live graph and from `nodes`, and the second child projected.
- **File-step Error.** ``a file step Error after a stored event still returns Ok`` makes `appendEvent` return Error for a Notice. The test checks Ok and the stored Event.
- **Untested.** Outputs leaves two paths unnamed: a second failure of the pending write, and a store Error on `FileAgent.processPostEvents`.
- **Helper.** `postBody`, `stateOf`, `eventsOf`, `addRootChild`, `appendRootChild`, `requireOk`, `execSql`, `scalar`, `projectionRevision`, `eventRowCount`, `changeRowCount`, `nodeStored`, `projectionWrites`, `hostWithAppend`, `hostWithFirstStoreLookup`, `fileUnderNewWorkspace`, `orderGuardInstall`, and `projectionFailInstall` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, and `admittedCredentials` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `Database.getConnection` lives in `src/Server/Database.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** F# source names `Map.toList graph.nodes` as a scan to avoid. The line is outside this diff. This ticket leaves the line.
