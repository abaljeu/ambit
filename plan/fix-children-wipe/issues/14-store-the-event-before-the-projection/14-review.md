Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is `origin/staging...HEAD` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3`, [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). HEAD is `6c4d287e`.

One `applyEvent` call runs in this order:

- `CoreEventDispatch.persist` passes `CoreEventDispatch.captureStored` as the store step.
- `DbAgent.processPostEvents` calls `DbAgent.writePendingProjection`, then `DbAgent.applyBatch` builds the next graph in a local value.
- `DbAgent.storeThenPublish` calls the store step (`CoreEventDispatch.withConfirmedOps`, then `CoreEventDispatch.commit`).
- On store Ok, `DbAgent.publishStoredChange` assigns `loaded.state`, calls `DbAgent.rememberFresh`, then `DbAgent.runProjection`.
- A projection Error keeps the `PendingProjection`. The post returns Ok with the stored Event.
- `CoreEventDispatch.afterPersist` calls `CoreEventDispatch.markAcceptedSpecials`.
- On store Error the local graph is dropped. `loaded.state` and the committed projection stay at the pre-post values.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The measure script printed `tests/Server.Tests/PersistApplyTests.fs:690 LONG (114)`. That line is the Outputs name ``a failed projection after a stored event advances the graph and the next edit writes both projections``. The name is 101 characters. New source bindings are 40 lines or under. `DbAgent.publishStoredChange` is 19 lines. `DbAgent.processPostEvents` is 24 lines. `src/Server/Core/DbAgent.fs` is 799 lines. The file limit is 800. Every added line under `src/` is 100 characters or fewer.
- **Hard.** No findings.
- **Judgement — Overcomplication.** `CoreEventDispatch.persist` and `CoreEventDispatch.captureStored` pass a `ref` cell so the stored Event can leave `applyEvent`. [F# source](../../../../.agents/rules/fsharp-source.md) says "Don't use mutable." `LoadedPersist` stores its fields in `ref` cells, and the scanner flags the `mutable` keyword, so this cell is a judgement. The `None` arm is the branch `Error "apply stored no event"`. Each `applyEvent` handler calls the store step on the Ok path. Fix: `applyEvent` returns the store step's Event with the `CoreChangesAccepted`.

```fsharp
let stored = ref None
match context.persist.applyEvent completed skipFile (captureStored context completed stored) with
| Error error -> Error error
| Ok accepted ->
    match stored.Value with
    | Some event -> Ok(event, accepted)
    | None -> Error "apply stored no event"
```

- **Judgement — Overcomplication.** `DbAgent.writePendingProjection` returns Ok on both arms. `DbAgent.processPostEvents` still matches `Error`. That arm is unreachable. Source: [Smell baseline](../../../context/SMELLS.md).

```fsharp
match writePendingProjection loaded with
| Error err -> Error err
| Ok () ->
```

- **Judgement — Duplicated Code.** `DbAgent.appendPersistedEvent` and the `appendEvent` field in `FileAgent.coreMailboxAccess` each assign the event id only when `Ev.ops` is `None`.
- **Judgement — Duplicated Code.** `DbAgent.appliedPost` calls `accepted` with the live event id when that id equals `pending.stateToStore.eventId`. `DbAgent.acceptedFor` already builds that `CoreChangesAccepted`.
- **Judgement — embedded SQL.** `orderGuardInstall`, `projectionFailInstall`, and `nodeStored` in `tests/Server.Tests/PersistApplyTests.fs` embed the trigger SQL in F# strings. `nodeStored` concatenates the node id into the SQL text. F# source says "Don't embed anything more than tiny amounts of html, CSS, JS or SQL". The tests sentence in that rule sits under the file-size paragraph. Fix: a `.sql` fixture beside the tests, and an `NpgsqlParameter` for the id.

## 2. Spec

- **Write before the projection.** `DbAgent.writePersistedEvent` calls `Database.appendEvent` on its own connection. That write auto-commits. `DbAgent.publishStoredChange` calls `DbAgent.runProjection` after the store step returns Ok.
- **Failed append.** `DbAgent.storeThenPublish` returns the store Error before `DbAgent.publishStoredChange`. `loaded.state`, the `PendingProjection`, and the committed projection stay at the pre-post values.
- **Store lookup Error.** `CoreEventDispatch.commit` returns the `tryStored` Error before `CoreEventDispatch.appendNew`. `DbAgent.storeThenPublish` drops the local graph.
- **Projection Error.** `DbAgent.publishStoredChange` assigns `loaded.state`, calls `DbAgent.rememberFresh`, stashes the record, and returns Ok. `DbAgent.writePendingProjection` writes that record before the next `applyBatch`. A second failure returns Ok from `DbAgent.writePendingProjection`. `DbAgent.publishStoredChange` keeps the stash and folds the new edit in through `DbAgent.keepFailedProjection`. The projection write waits for a later post.
- **File step.** `DbAgent.rememberFresh` runs before `DbAgent.runProjection`. `CoreEventDispatch.persistNew` calls `CoreEventDispatch.afterPersist` when the store returns Ok, and `afterPersist` calls `CoreEventDispatch.markAcceptedSpecials`.
- **Decision 13 — Store the event before the projection.** The append is the first durable write. `DbAgent.validatePostChange` and `FileAgent.validatePostChange` validate. `DbAgent.persistLiveChange` checks that the persist stack is bound. File writes start after the post, through `pushPersist` and `rememberWorkspaces`.
- **Unlimited event history.** The four spec stories stay on the startup and poll paths. The diff leaves `DbAgent.loadReconciled` and `DbAgent.eventsSince` as they stand.
- **Extra — prepared id and stored id.** `CoreEventDispatch.prepare` assigns `EventLog.nextId`. `DbAgent.applyOneEvent` stores that id on the graph. `CoreEventDispatch.appendNew` assigns `EventLog.nextId` again after `catchUpNextId`. The mailbox runs one post at a time, and the apply path appends nothing before the store, so the two ids match on that path. ``a posted Change keeps the projection revision on the stored event id`` checks that match.
- **Extra — FileAgent accepted id.** `FileAgent.processPostEvents` builds `CoreChangesAccepted` from `loaded.state.Value.eventId`, then assigns `newState`. That accepted id is the pre-post id. `DbAgent.acceptedFor` uses `pending.stateToStore.eventId`. `CoreMailboxLoop.replyPosted` replies with the stored Event id. `CoreMailboxApi.acceptedFromIds` rebuilds the ack from the log.
- **Extra — a file-step Error after the store fails the post.** `CoreEventDispatch.afterPersist` returns the `markAcceptedSpecials` Error. The Event is already in the log and `loaded.state` already holds the post-edit graph. A later post with the same submission id hits `tryStored` in `CoreEventDispatch.postEvent` and returns that Event. That return skips `markAcceptedSpecials`. The ticket names the projection Error as Ok. It leaves this file-step Error unnamed.

## 3. Arch

- No findings. Section 4 flow paths (`DbAgent.loadReconciled` startup and the Poll read) stay as written. The write order sits outside those flows.

## 4. Tests

- **Suite.** `scripts/check-test.sh 2887` printed `DONE` and `/tmp/ambit-full-suite-20261208-033006.log`.
- **Server.** Passed 814, failed 0, skipped 1, total 815. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** Passed 1952, failed 0, skipped 4, total 1956. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``listForPush without git still returns walk``, and ``recover silently drops a stale Replace and freezes the parent's children empty``.
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` checks the error text, equal `eventId`, the child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` installs `orderGuardInstall`. The trigger rejects the `events` insert when `graph.revision` is at or past the new id. The test checks `graph.revision` equals the stored id, and that the Change row count rose by one.
- **Projection Error.** ``a failed projection after a stored event advances the graph and the next edit writes both projections`` checks Ok from the first post, the live graph at or past the stored id, `changedVersion` equal to that id, a `NodeUnpersisted` row for the File, an unchanged projection revision, and no `nodes` row. After the second post it checks Ok, both rows, and the write list `[first; second]`.
- **Store lookup Error.** ``a store Error before the append leaves nothing for the next edit to write`` checks the pre-post `eventId`, the first child absent from the live graph and from `nodes`, and the second child projected.
- **Untested.** Outputs leaves two paths unnamed: a second failure of the pending write, and a store Error on `FileAgent`.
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
