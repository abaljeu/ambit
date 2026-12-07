Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `20a9fa5d` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3` is [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). The range is `origin/staging...HEAD`. The merge base is `b32f2a78`. `origin/staging` is `9165e8ca`. That tip merges cleanly with this branch.

The post order is:

- An event with ops goes through `CoreEventDispatch.persist`. `persist` calls `applyEvent` with `captureStored`.
- `captureStored` calls `store` (`withConfirmedOps`, then `commit`).
- `DbAgent.processPostEvents` writes a stashed projection, then `applyBatch` builds the next graph in a local value.
- `DbAgent.storeThenPublish` calls that store step with the confirmed ops.
- On store Error the local graph is dropped. `loaded.state` stays at the pre-post value. `PendingProjection` stays empty.
- On store Ok, `DbAgent.publishStoredChange` runs `persistGraphProjection`, then assigns `loaded.state`.
- A projection Error assigns `loaded.state` and keeps the stash. The next edit's `DbAgent.writePendingProjection` writes that stash before its own apply.
- An event with no ops stores through `CoreEventDispatch.store` in `persistNew`, then `afterPersist`.
- `FileAgent.processPostEvents` calls the store step after its local apply, then assigns `loaded.state`.
- `DbAgent.stashPendingProjection` takes the `PendingProjection` record.
- The Change row is written once on the success path.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. `measure-fs-size.py` printed `tests/Server.Tests/PersistApplyTests.fs:654 LONG (114)`. The F# source rule leaves the line limit off tests. `DbAgent.publishStoredChange` is 34 lines. `DbAgent.processPostEvents` is 23 lines. `src/Server/Core/DbAgent.fs` is 799 lines. The scan printed no `OVER`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Hard.** No findings.
- **Judgement.** Argument Count. `DbAgent.finishAppliedPostChange` and `DbAgent.appliedPost` take the `PendingProjection` fields as separate arguments. [Smell baseline](../../../context/SMELLS.md) says a function that takes more than four positional arguments, or repeats the same argument tuple, wants a record. `storeThenPublish` already takes the record.

```fsharp
finishAppliedPostChange
    loaded
    graphOnly
    newState
    confirmations
    (freshConfirmations events confirmations)
    externalChanges
    store
```

- **Judgement.** Duplicated Code. `DbAgent.publishStoredChange` and `DbAgent.writePendingProjection` each call `persistGraphProjection` inside `CoreMailboxEvents.runBounded` with the same timeout and the same pending fields.
- **List.** [Ticket rules](../../../context/ticket-rules.md) says a Status change updates [Projects overview](../../../index.md) following [Stage](../../../../doc/agents/project-status.md). The ticket says Status `refactor`. The row in [slices](../../slices.md) says `refactor`. Next ticket is the earliest `defined` ticket. The empty Next ticket on the Fix children wipe row matches that rule. The row stays first.
- **Rules.** The source diff matches [F# source](../../../../.agents/rules/fsharp-source.md) on line length, function length, and file length for `src/`. Added source lines stay within 100 characters. New functions stay private. The diff matches [Core API](../../../../.agents/rules/core-api.md): stored ids still come from `EventLog.nextId`. The plan diff matches [Writing markdown](../../../../.agents/rules/writing-markdown.md) and [Refer by name](../../../../.agents/rules/refer-by-name.md).

## 2. Spec

- **All history kept.** Startup still leaves rows at or before the checkpoint in the `events` table. This diff leaves that path in place.
- **No history at startup.** The hot window is still the suffix after the checkpoint. This diff leaves `Database.getMaxEventId` and `Database.getEventsAfter` in place.
- **Old client catches up.** A Poll cursor still reads the hot window or the database. This diff leaves that path in place.
- **Read on demand.** A cursor outside the hot window still reads the database. This diff leaves that read in place.
- **Write before the projection.** `Database.appendEvent` auto-commits on its own connection. `DbAgent.publishStoredChange` calls `DbAgent.persistGraphProjection` only after `store` returns Ok. The projection transaction starts after the Event row is stored.
- **Failed append.** `DbAgent.storeThenPublish` returns on store Error before `publishStoredChange`. `loaded.state` and the committed projection stay at the pre-post values.
- **Store lookup Error before the append.** `CoreEventDispatch.commit` returns that Error before `appendNew`. The local graph is dropped. The next edit writes its own projection.
- **Projection Error after a stored Event.** `DbAgent.publishStoredChange` assigns `loaded.state` from `stateToStore`, returns the Error, and leaves the stash. `DbAgent.writePendingProjection` writes that stash on the next edit before `applyBatch`. A second failure of that write returns Error from `DbAgent.processPostEvents`.
- **Decision 13 — Store the event before the projection.** [Fix children wipe](../../project.md) says a crash or a failed append leaves the graph and the projection level with or behind the log. The tested append Error, the tested store lookup Error, and the tested projection Error do that.
- **Extra.** `FileAgent.processPostEvents` builds the returned `CoreChangesAccepted` from the pre-post `loaded.state` event id, then the store step assigns `newState`. `CoreMailboxLoop.replyPosted` replies with the stored `Ev` id from `CoreEventDispatch.captureStored`. The ticket leaves that acceptance id unnamed.
- **Extra.** A projection Error returns from `CoreEventDispatch.persist` before `markAcceptedSpecials`. `DbAgent.publishStoredChange` calls `rememberWorkspaces` on projection Ok. `DbAgent.writePendingProjection` writes the SQL projection. The ticket leaves that file-diff path unnamed.

## 3. Arch

- No findings. Section 4 still matches the code. Startup stays `Database.loadPersistedStateFor`, `Database.getMaxEventId`, `Database.getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. Poll stays the hot window or `Database.getEventsAfter`. The write order sits outside those two flows.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2893` printed `Permission denied`. `bash scripts/check-test.sh 2893` printed `DONE` and `/tmp/ambit-full-suite-20261207-204507.log`.
- **Server.** `scripts/agent-test.sh --full` passed 814, failed 0, skipped 1. Total 815. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1952, failed 0, skipped 4. Total 1956.
- **Skip.** ``listForPush without git still returns walk``
- **Skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Skip.** ``reuses existing owned path without duplicating``
- **Skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` posts one Change through `CoreMailboxApi.postEvent` with `appendEvent` returning Error. It checks the error text, equal `eventId`, the new child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` posts one Change on `admittedHostDb`. A before-insert trigger rejects the row when `graph.revision` is already at or past the new event id. After the post, `graph.revision` equals the stored event id, and that id has one `events` row.
- **Projection Error.** ``a failed projection after a stored event advances the graph and the next edit writes both projections`` rejects the first graph upsert. The live graph holds the first node at the stored event id. The projection revision stays at the pre-post value. The second post commits that projection, then the projection for the second Change. The writes list is the stored id, then the second id.
- **Store lookup Error.** ``a store Error before the append leaves nothing for the next edit to write`` makes `findSubmissionEvent` return Error on the first post's store lookup. The live graph stays at the pre-post event id and omits the first child. The second post's projection revision is the second event id. The first child has no `nodes` row. The second child has one.
- **Helper.** `postBody`, `stateOf`, `addRootChild`, `requireOk`, `execSql`, `scalar`, `projectionRevision`, `eventRowCount`, `nodeStored`, `projectionWrites`, `hostWithAppend`, and `hostWithFirstStoreLookup` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedCredentials`, and `testCaller` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `Database.getConnection` and `Database.getEvents` live in `src/Server/Database.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** The F# source rule names `Map.toList graph.nodes` as a full-graph scan to avoid. The call sits in `DbAgent.persistGraphProjection`. This ticket leaves that line. `Map.isEmpty` keeps the write order.
