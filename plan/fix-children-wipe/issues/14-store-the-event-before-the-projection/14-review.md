Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `86c06d34` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3` is [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). The range is `origin/staging...HEAD`. The merge base is `b32f2a78`, the tip of `origin/staging`.

The post order is:

- `CoreEventDispatch.persistNew` calls `persist`, then `store`.
- `persist` calls `DbAgent.processPostEvents`.
- `DbAgent.applyBatch` builds the next graph in a local value.
- `DbAgent.stashPendingProjection` holds that graph. `loaded.state` stays at the pre-post value.
- `store` calls `appendEvent`.
- `DbAgent.appendPersistedEvent` writes the row with `Database.appendEvent` on a new connection. That statement auto-commits.
- `DbAgent.publishAppendedEvent` calls `DbAgent.commitPostChange`.
- `DbAgent.commitPostChange` runs `DbAgent.persistGraphProjection`, then assigns `loaded.state`.
- An append Error clears the stash and returns before that commit.
- The Change row is written once.
- `FileAgent.processPostEvents` stays as it is.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are under the 40-line limit. The longest new function is `DbAgent.stashPendingProjection` at 23 lines. The scan printed measure lines only.
- **Hard.** [F# source](../../../../.agents/rules/fsharp-source.md) says group related function parameters into a named, reused type. `DbAgent.stashPendingProjection` takes six positional arguments. `PendingProjection` already holds `graphOnly`, `fresh`, `stateToStore`, `confirmations`, and `externalChanges`. `DbAgent.commitPostChange` and `DbAgent.finishAppliedPostChange` take that same list.

```fsharp
let private stashPendingProjection
    loaded
    graphOnly
    newState
    confirmations
    fresh
    externalChanges
    =
```

- **Judgement.** No findings.
- **List.** [Ticket rules](../../../context/ticket-rules.md) says a Status change, or an added ticket, updates [Projects overview](../../../index.md). [Stage](../../../../doc/agents/project-status.md) says the issues-list Status is the ticket Status, and Next ticket is the earliest `defined` ticket. The ticket says Status `coded`. The row in [slices](../../slices.md) says `coded`. The empty Next ticket on the Fix children wipe row matches Stage.
- **Rules.** The source diff matches the F# source rule on line length, function length, and file length. Added lines stay within 100 characters. New functions stay private. `src/Server/Core/DbAgent.fs` is 772 lines, up from 695. The diff matches [Core API](../../../../.agents/rules/core-api.md): stored ids still come from `EventLog.nextId`. The plan diff matches [Writing markdown](../../../../.agents/rules/writing-markdown.md) and [Refer by name](../../../../.agents/rules/refer-by-name.md).

## 2. Spec

- **All history kept.** Startup still leaves rows at or before the checkpoint in the `events` table. This diff leaves that path in place.
- **No history at startup.** The hot window is still the suffix after the checkpoint. This diff leaves `Database.getMaxEventId` and `Database.getEventsAfter` in place.
- **Old client catches up.** A Poll cursor still reads the hot window or the database. This diff leaves that path in place.
- **Read on demand.** A cursor outside the hot window still reads the database. This diff leaves that read in place.
- **Write before the projection.** `Database.appendEvent` auto-commits on its own connection. `DbAgent.publishAppendedEvent` calls `DbAgent.persistGraphProjection` only after that write returns Ok. The projection transaction starts after the event row is stored.
- **Failed append.** `DbAgent.appendPersistedEvent` clears `pendingProjection` and returns the Error. `DbAgent.commitPostChange` stays uncalled, so `loaded.state` and the committed projection stay at the pre-post values.
- **Decision 13 — Store the event before the projection.** [Fix children wipe](../../project.md) says a crash or a failed append leaves the graph and the projection level with or behind the log. `loaded.state` changes in `DbAgent.commitPostChange` after the append Ok. The in-memory `DbAgent.applyBatch` runs before that append, and its result stays in the stash until the append Ok.
- **Extra.** A projection Error after a successful append returns Error from `DbAgent.appendPersistedEvent`. `DbAgent.takePendingProjection` clears the stash, then `DbAgent.commitPostChange` returns that Error before `loaded.state.Value <- stateToStore`. The event row stays in `events`, and `DbAgent.rememberPersistedEvent` has put it in `loaded.eventLog`. The next `CoreEventDispatch.postEvent` for that submission id returns the stored event from `CoreMailboxEvents.findExisting`, and `CoreEventDispatch.persistNew` stays uncalled. `loaded.state` stays on the pre-post graph. A later post applies on that graph. `DatabaseProjection.plan` writes a patch for the later event only and sets `graph.revision` to the later event id. `DbAgentHistory.reconcileStartup` then reads `Database.getEventsAfter` that checkpoint, so the skipped event stays out of the projection. The ticket and Decision 13 — Store the event before the projection leave this projection-Error path unnamed.

## 3. Arch

- No findings. Section 4 still matches the code. Startup stays `Database.loadPersistedStateFor`, `Database.getMaxEventId`, `Database.getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. Poll stays the hot window or `Database.getEventsAfter`. The write order sits outside those two flows.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2934` printed `Permission denied`. `bash scripts/check-test.sh 2934` printed `DONE` and `/tmp/ambit-full-suite-20261207-173255.log`.
- **Server.** `scripts/agent-test.sh --full` passed 812, failed 0, skipped 1. Total 813. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1952, failed 0, skipped 4. Total 1956.
- **Skip.** ``listForPush without git still returns walk``
- **Skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Skip.** ``reuses existing owned path without duplicating``
- **Skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` posts one Change through `CoreMailboxApi.postEvent` with `appendEvent` returning Error. It checks the error text, equal `eventId`, the new child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` posts one Change on `admittedHostDb`. A before-insert trigger rejects the row when `graph.revision` is already at or past the new event id. After the post, `graph.revision` equals the stored event id, and that id has one `events` row.
- **Helper.** `postBody`, `stateOf`, `addRootChild`, `requireOk`, `execSql`, `scalar`, `projectionRevision`, `eventRowCount`, and `hostWithAppend` live in `tests/Server.Tests/PersistApplyTests.fs`.
- **Helper.** `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedCredentials`, and `testCaller` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `Database.getConnection` and `Database.getEvents` live in `src/Server/Database.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** The F# source rule names `Map.toList graph.nodes` as a full-graph scan to avoid. The call sits in `DbAgent.persistGraphProjection`. This ticket leaves that line. `Map.isEmpty` keeps the write order.
