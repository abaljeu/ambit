Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Second-opinion review after the refactor round. The range is `origin/staging...HEAD` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3`, [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). HEAD is `d542b860`.

The post order is:

- `CoreEventDispatch.persistNew` sends an event with ops to `CoreEventDispatch.persist`. `persist` calls `applyEvent` with `CoreEventDispatch.captureStored` as the store step.
- `DbAgent.processPostEvents` writes a stashed `PendingProjection`, then `applyBatch` builds the next graph in a local value.
- `DbAgent.finishAppliedPostChange` validates. `DbAgent.storeThenPublish` calls the store step (`withConfirmedOps`, then `commit`).
- On store Error the local graph is dropped. On store Ok, `DbAgent.publishStoredChange` runs `DbAgent.runProjection`, then assigns `loaded.state`.
- A projection Error keeps the stash. The next edit's `DbAgent.writePendingProjection` writes it first.
- `FileAgent.processPostEvents` calls the store step after validation, then assigns `loaded.state`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. It printed `tests/Server.Tests/PersistApplyTests.fs:664 LONG (114)`. The F# source rule leaves the line limit off tests. The longest new binding is `DbAgent.publishStoredChange` at 27 lines. `src/Server/Core/DbAgent.fs` grows from 695 to 778 lines. No added `src/` line is over 100 characters.
- **Hard.** No findings.
- **Judgement — Overcomplication.** `CoreEventDispatch.persist` and `CoreEventDispatch.captureStored` pass a `ref` cell into the store step to carry the stored `Ev` out of `applyEvent`. [F# source](.agents/rules/fsharp-source.md) says "Don't use mutable". `LoadedPersist` uses `ref` fields by house style, so this is a judgement. The cell makes the branch `Error "apply stored no event"` necessary, and no handler reaches that branch. Fix: `applyEvent` returns the store step's `Ev` with the `CoreChangesAccepted`.

```fsharp
let stored = ref None
match context.persist.applyEvent completed skipFile (captureStored context completed stored) with
| Error error -> Error error
| Ok accepted ->
    match stored.Value with
    | Some event -> Ok(event, accepted)
    | None -> Error "apply stored no event"
```

- **Judgement — Duplicated Code.** `DbAgent.storeThenPublish` and `DbAgent.publishStoredChange` each build `accepted loaded pending.stateToStore.eventId pending.confirmations pending.externalChanges`. Fix: one `acceptedFor loaded pending`.
- **Judgement — Duplicated Code.** `DbAgent.appendPersistedEvent` and the `appendEvent` field in `FileAgent.coreMailboxAccess` each hold the same rule: assign the event id only when `Ev.ops` is `None`.
- **Judgement — embedded SQL.** `orderGuardInstall` and `projectionFailInstall` in `tests/Server.Tests/PersistApplyTests.fs` embed about 40 lines of PL/pgSQL. F# source says "Don't embed anything more than tiny amounts of ... SQL". Its tests exception sits under the file-size paragraph. `nodeStored` concatenates the Guid into the SQL text. Fix: a `.sql` fixture beside the tests, and an `NpgsqlParameter` for the id.

## 2. Spec

- **Write before the projection.** `Database.appendEvent` auto-commits on its own connection inside `commit`. `DbAgent.publishStoredChange` opens the projection transaction only after the store step returns Ok.
- **Failed append.** `DbAgent.storeThenPublish` returns the store Error before `publishStoredChange`. `loaded.state`, `PendingProjection` and the committed projection keep the pre-post values.
- **Store lookup Error before the append.** `CoreEventDispatch.commit` returns the `tryStored` Error before `appendNew`. The local graph is dropped.
- **Projection Error after a stored event.** `DbAgent.publishStoredChange` assigns `loaded.state`, stashes the record and returns the Error. `DbAgent.writePendingProjection` writes it before the next `applyBatch`. A second failure returns Error from `DbAgent.processPostEvents`, and that edit is not stored.
- **Decision 13 — Store the event before the projection.** Nothing durable runs before the append. `DbAgent.validatePostChange` and `FileAgent.validatePostChange` only validate. `DbAgent.persistLiveChange` only checks that the persist stack is bound. File writes start after the post through `pushPersist` and `rememberWorkspaces`.
- **Extra — a stored Change skips the file persist path.** On a projection Error, `CoreEventDispatch.persistNew` returns before `afterPersist`. That skips `markAcceptedSpecials`, so no `NodeUnpersisted` notice is logged and nothing is pushed to the persist stack. `DbAgent.publishStoredChange` skips `rememberWorkspaces` on the Error arm. `DbAgent.writePendingProjection` writes only the SQL projection. The Change is in the log and the live graph, but the owning document stays `Persisted` and its file is not queued. The next edit in the same workspace queues that workspace. An edit in another workspace does not. A disk read of that file in between sees the old text. The ticket leaves this path unnamed. Fix options: on a projection Error after a stored event, run `markAcceptedSpecials` and `rememberWorkspaces`, then return the Error; or have `DbAgent.writePendingProjection` call `rememberWorkspaces` with `pending.fresh` on success.
- **Extra — the reply is Error for a stored Change.** After a projection Error the caller gets Error, but the Change is stored and live. A retry with the same submission id returns the stored `Ev` through `tryStored` in `CoreEventDispatch.postEvent`. Ticket step 5 implies this. The ticket does not name the reply.
- **Extra — the live event id comes from `prepare`.** `DbAgent.applyOneEvent` sets `eventId` to the id that `CoreEventDispatch.prepare` assigned. `DbAgent.notePersistedEventId` now runs only for an event with no ops, so the stored id no longer overwrites it. `CoreEventDispatch.appendNew` assigns the stored id from `EventLog.nextId` after another `catchUpNextId`. The two ids match only while nothing appends between `prepare` and `appendNew`. The mailbox runs one post at a time and the apply path makes no append, so they match today. ``a posted Change keeps the projection revision on the stored event id`` checks them on one path.
- **Extra — FileAgent accepted id.** `FileAgent.processPostEvents` builds `CoreChangesAccepted` before it assigns `newState`, so its `eventId` is the pre-post id. `DbAgent` uses `pending.stateToStore.eventId`. `CoreMailboxApi.acceptedFromIds` rebuilds the reply from the log, so no client sees this id.

## 3. Arch

- No findings. Section 4 flow paths (`DbAgent.loadReconciled` startup and the Poll read) stay as written. The write order sits outside those flows.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2602` printed `Permission denied`. `bash scripts/check-test.sh 2602` printed `DONE` and `/tmp/ambit-full-suite-20261208-025644.log`.
- **Server.** `scripts/agent-test.sh --full` passed 814, failed 0, skipped 1, total 815. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** Passed 1952, failed 0, skipped 4, total 1956. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files`` and ``listForPush without git still returns walk``.
- **Named tests.** `scripts/agent-test.sh --filter` on the four Outputs tests passed 4, failed 0, skipped 0.
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` exists. It checks the error text, equal `eventId`, the child absent from the live graph, equal `graph.revision` and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` exists. A before-insert trigger on `events` rejects the row when `graph.revision` is at or past the new id, so the test fails when the projection commits first. It checks `graph.revision` equals the stored id.
- **Weak assertion.** In that test, `Assert.Single` and `Assert.Equal(storedId, changeRow.event_id)` run on rows already filtered by `storedId`. A second append gets a new id, so both always hold. Ticket step 4, "The event is appended once", is observed only by `Assert.Single rows` in the projection-failure test. Fix: assert that the `events` row count rose by one.
- **Projection Error.** ``a failed projection after a stored event advances the graph and the next edit writes both projections`` exists. It checks the live graph at the stored id, the unchanged projection revision, no `nodes` row for the first child, then both rows and the write list `[first; second]` after the second post.
- **Store lookup Error.** ``a store Error before the append leaves nothing for the next edit to write`` exists. It checks the pre-post `eventId`, the first child absent, and only the second child projected.
- **Untested.** No test fails the pending write twice (ticket step 6). No test gives `FileAgent` a store Error. Outputs names neither test.
- **Helper.** `postBody`, `stateOf`, `addRootChild`, `appendRootChild`, `keepStore`, `appendStore`, `execSql`, `scalar`, `projectionRevision`, `eventRowCount`, `nodeStored`, `projectionWrites`, `hostWithAppend` and `hostWithFirstStoreLookup` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedCredentials` and `cannedHandlers` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `Database.getConnection` and `Database.getEvents` live in `src/Server/Database.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** F# source names `Map.toList graph.nodes` as a scan to avoid. The line is unchanged at HEAD.
- **Problem.** `scripts/check-test.sh` is stored in git as mode `100644`. The [TDD skill](.agents/skills/tdd/SKILL.md) Full suite section runs it as the script path, and that prints `Permission denied`. This review found it. The PR body does not list it.
- **Fix.** `git update-index --chmod=+x scripts/check-test.sh`.
