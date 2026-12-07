Check: fail: a store Error before append leaves the pending projection, and the next edit can commit that projection with no stored Event.

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `4c228c93` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3` is [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). The range is `origin/staging...HEAD`. The merge base is `b32f2a78`. `origin/staging` has since moved to `9165e8ca`.

The post order is:

- `CoreEventDispatch.persistNew` calls `persist`, then `store`.
- `persist` calls `DbAgent.processPostEvents`.
- `DbAgent.applyBatch` builds the next graph in a local value.
- `DbAgent.stashPendingProjection` holds that graph in `PendingProjection`. `loaded.state` stays at the pre-post value.
- `store` calls `appendEvent`.
- `DbAgent.appendPersistedEvent` writes the row with `Database.appendEvent` on a new connection. That statement auto-commits.
- `DbAgent.rememberPersistedEvent` puts the row in `loaded.eventLog`.
- `DbAgent.publishAppendedEvent` calls `DbAgent.commitPostChange`.
- `DbAgent.commitPostChange` runs `DbAgent.persistGraphProjection`, then assigns `loaded.state`.
- An append Error inside `DbAgent.appendPersistedEvent` clears the stash and returns before that commit.
- A projection Error after that append assigns `loaded.state` to the post-edit graph and leaves the stash in place.
- The next edit's `DbAgent.writePendingProjection` writes that stash, then the edit writes its own projection.
- `DbAgent.stashPendingProjection` takes the `PendingProjection` record.
- The Change row is written once on the success path.
- `FileAgent.processPostEvents` stays as it is.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. `measure-fs-size.py` printed `tests/Server.Tests/PersistApplyTests.fs:604 LONG (114)`. [F# source](../../../../.agents/rules/fsharp-source.md) says the line limit does not apply to tests. `DbAgent.processPostEvents` is 40 lines. The tool marks a function over 40, and this one has no `OVER` line. `src/Server/Core/DbAgent.fs` is 786 lines. The scan printed no `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Hard.** No findings.
- **Judgement.** Argument Count. The same `PendingProjection` fields pass as six positional arguments. [Smell baseline](../../../context/SMELLS.md) says a function that takes more than four positional arguments, or repeats the same argument tuple, wants a record. `DbAgent.publishAppendedEvent` already holds the record.

```fsharp
commitPostChange
    loaded
    pending.graphOnly
    pending.fresh
    pending.stateToStore
    pending.confirmations
    pending.externalChanges
```

- **List.** [Ticket rules](../../../context/ticket-rules.md) says a Status change updates [Projects overview](../../../index.md) following [Stage](../../../../doc/agents/project-status.md). The ticket says Status `review`. The row in [slices](../../slices.md) says `review`. Next ticket is the earliest `defined` ticket. The empty Next ticket on the Fix children wipe row matches that rule.
- **Rules.** The source diff matches the F# source rule on line length, function length, and file length for `src/`. Added source lines stay within 100 characters. New functions stay private. The diff matches [Core API](../../../../.agents/rules/core-api.md): stored ids still come from `EventLog.nextId`. The plan diff matches [Writing markdown](../../../../.agents/rules/writing-markdown.md) and [Refer by name](../../../../.agents/rules/refer-by-name.md).

## 2. Spec

- **All history kept.** Startup still leaves rows at or before the checkpoint in the `events` table. This diff leaves that path in place.
- **No history at startup.** The hot window is still the suffix after the checkpoint. This diff leaves `Database.getMaxEventId` and `Database.getEventsAfter` in place.
- **Old client catches up.** A Poll cursor still reads the hot window or the database. This diff leaves that path in place.
- **Read on demand.** A cursor outside the hot window still reads the database. This diff leaves that read in place.
- **Write before the projection.** `Database.appendEvent` auto-commits on its own connection. `DbAgent.publishAppendedEvent` calls `DbAgent.persistGraphProjection` only after that write returns Ok. The projection transaction starts after the Event row is stored.
- **Failed append inside `DbAgent.appendPersistedEvent`.** The Error branch clears `pendingProjection` and returns. `DbAgent.commitPostChange` stays uncalled, so `loaded.state` and the committed projection stay at the pre-post values.
- **Projection Error after a stored Event.** `DbAgent.commitPostChange` assigns `loaded.state` from `stateToStore`, returns the Error, and leaves the stash. `DbAgent.writePendingProjection` writes that stash on the next edit before `DbAgent.applyBatch` builds the next one. A second failure of that write returns Error from `DbAgent.processPostEvents`.
- **Decision 13 — Store the event before the projection.** [Fix children wipe](../../project.md) says a crash or a failed append leaves the graph and the projection level with or behind the log. The tested append Error and the tested projection Error do that.
- **Wrong.** `DbAgent.stashPendingProjection` runs in `DbAgent.processPostEvents` before `CoreEventDispatch.store`. `CoreEventDispatch.commit` can then return from `tryStored` without calling `appendEvent`. `DbAgent.appendPersistedEvent` is the only clear of that stash, and it runs only after `appendEvent` is called. `DbAgent.writePendingProjection` commits the stash on the next edit. The Event is absent from `loaded.eventLog` and from `events`. A crash after that commit, or a failed append of the next edit, leaves the projection ahead of the log. The test belongs in `tests/Server.Tests/PersistApplyTests.fs`.
- **Extra.** A projection Error returns from `CoreEventDispatch.store` before `markAcceptedSpecials`. `DbAgent.commitPostChange` calls `rememberWorkspaces` only on projection Ok. `DbAgent.writePendingProjection` writes the SQL projection and does not queue the file diff. The ticket leaves that file-diff path unnamed.

## 3. Arch

- No findings. Section 4 still matches the code. Startup stays `Database.loadPersistedStateFor`, `Database.getMaxEventId`, `Database.getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. Poll stays the hot window or `Database.getEventsAfter`. The write order sits outside those two flows.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2574` printed `Permission denied`. `bash scripts/check-test.sh 2574` printed `DONE` and `/tmp/ambit-full-suite-20261207-183650.log`.
- **Server.** `scripts/agent-test.sh --full` passed 813, failed 0, skipped 1. Total 814. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1952, failed 0, skipped 4. Total 1956.
- **Skip.** ``listForPush without git still returns walk``
- **Skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Skip.** ``reuses existing owned path without duplicating``
- **Skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` posts one Change through `CoreMailboxApi.postEvent` with `appendEvent` returning Error. It checks the error text, equal `eventId`, the new child absent from the live graph, equal `graph.revision`, and equal `events` row count. It stops on that post.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` posts one Change on `admittedHostDb`. A before-insert trigger rejects the row when `graph.revision` is already at or past the new event id. After the post, `graph.revision` equals the stored event id, and that id has one `events` row.
- **Projection Error.** ``a failed projection after a stored event advances the graph and the next edit writes both projections`` rejects the first graph upsert. The live graph holds the first node at the stored event id. The projection revision stays at the pre-post value. The second post commits that projection, then the projection for the second Change. The writes list is the stored id, then the second id.
- **Helper.** `postBody`, `stateOf`, `addRootChild`, `requireOk`, `execSql`, `scalar`, `projectionRevision`, `eventRowCount`, `nodeStored`, `projectionWrites`, and `hostWithAppend` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedCredentials`, and `testCaller` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `Database.getConnection` and `Database.getEvents` live in `src/Server/Database.fs`.

## 5. Miss

- **Wrong.** `DbAgent.writePendingProjection` in `src/Server/Core/DbAgent.fs` commits a `PendingProjection` whose Event `CoreEventDispatch.commit` never appended. The test belongs in `tests/Server.Tests/PersistApplyTests.fs`.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** The F# source rule names `Map.toList graph.nodes` as a full-graph scan to avoid. The call sits in `DbAgent.persistGraphProjection`. This ticket leaves that line. `Map.isEmpty` keeps the write order.

## Fix brief

Read:

- `CoreEventDispatch.postEvent`, `CoreEventDispatch.persistNew`, `CoreEventDispatch.store`, and `CoreEventDispatch.commit` in `src/Server/Core/CoreEventDispatch.fs`
- `DbAgent.processPostEvents`, `DbAgent.stashPendingProjection`, `DbAgent.writePendingProjection`, `DbAgent.appendPersistedEvent`, `DbAgent.publishAppendedEvent`, `DbAgent.commitPostChange`, and `DbAgent.tryPersistedEvent` in `src/Server/Core/DbAgent.fs`

Change `DbAgent.writePendingProjection`. Write the stash when `DbAgent.tryPersistedEvent` finds that submission in `loaded.eventLog`. Otherwise clear the stash and return Ok. Leave `CoreMailboxAccess` as it is.

Add one test in `tests/Server.Tests/PersistApplyTests.fs`. The host delegates `findSubmissionEvent` and returns Error on the second call. `appendEvent` returns Error. The first post fails on the lookup. The second post runs `writePendingProjection`, then fails the append. The live graph, `graph.revision`, the `nodes` row for the new child, and the `events` row count stay at the pre-post values.

The helpers are the ones in section 4.
