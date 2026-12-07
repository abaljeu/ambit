Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `64fafcc6` on `cursor/startup-sweep-deletes-unlinked-nodes-39b3` is [14: Store the event before the projection](https://github.com/abaljeu/ambit/pull/674). The range is `origin/staging...HEAD`. The merge base is `51dc7f73`.

The post order is:

- `CoreEventDispatch.persistNew` calls `persist`, then `store`.
- `persist` calls `DbAgent.processPostEvents`.
- `DbAgent.stashPendingProjection` holds the new graph. `loaded.state` stays at the pre-post value.
- `store` calls `appendEvent`.
- `DbAgent.appendPersistedEvent` writes the row with `Database.appendEvent`.
- `DbAgent.publishAppendedEvent` calls `DbAgent.commitPostChange`.
- `DbAgent.commitPostChange` runs `DbAgent.persistGraphProjection`, then assigns `loaded.state`.
- An append Error clears the stash and returns before that commit.
- The Change row is written once.
- `FileAgent.processPostEvents` stays as it is.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are under the 40-line limit. The longest new function is `DbAgent.stashPendingProjection` at 23 lines. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line. `src/Server/Core/DbAgent.fs` is 772 lines, up from 695. The file stays under the 800-line limit in [F# source](../../../../.agents/rules/fsharp-source.md).
- **Hard.** [Ticket rules](../../../context/ticket-rules.md) says a Status change, or an added ticket, updates [Projects overview](../../../index.md). [Stage](../../../../doc/agents/project-status.md) says the issues-list Status is the ticket Status, and Next ticket is the earliest `defined` ticket. [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md) says Status `coded`. The issues table in [Fix children wipe](../../project.md) says `defined` for that ticket. With the table at `coded`, the empty Next ticket on the Fix children wipe row matches Stage.
- **Judgement.** Argument Count. `DbAgent.stashPendingProjection` takes six positional arguments. `PendingProjection` already holds that same tuple, and `DbAgent.commitPostChange` plus `DbAgent.finishAppliedPostChange` take the same list. Source: [Smell baseline](../../../context/SMELLS.md).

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

- **Rules.** The source diff matches [F# source](../../../../.agents/rules/fsharp-source.md) on line length, function length, and file length. Added lines stay within 100 characters. New functions stay private. The diff matches [Core API](../../../../.agents/rules/core-api.md): stored ids still come from `EventLog.nextId`. The plan diff matches [Writing markdown](../../../../.agents/rules/writing-markdown.md) and [Refer by name](../../../../.agents/rules/refer-by-name.md).

## 2. Spec

- **Write before the projection.** `Database.appendEvent` auto-commits on its own connection. `DbAgent.publishAppendedEvent` calls `DbAgent.persistGraphProjection` only after that write returns Ok. The projection transaction starts after the event row is stored.
- **Failed append.** `DbAgent.appendPersistedEvent` clears `pendingProjection` and returns the Error. `DbAgent.commitPostChange` stays uncalled, so `loaded.state` and the projection transaction stay at the pre-post values.
- **Decision 12 — Store the event before the projection.** A crash after the append and before `tx.Commit`, or an append Error, leaves the log ahead of the graph and the projection. The live graph assignment is `loaded.state.Value <- stateToStore` inside `DbAgent.commitPostChange`, after the append Ok.
- **Unlimited event history.** The four stories stay on the existing startup and poll paths. This diff leaves [Unlimited event history](../../spec.md) and those read paths as they are.
- **Extra.** A projection Error after a successful append returns Error from `DbAgent.appendPersistedEvent`. `DbAgent.takePendingProjection` has already cleared the stash. The event row stays in the database and in `loaded.eventLog`. `CoreEventDispatch.postEvent` then returns that stored event for the same submission id and skips `persistNew`. `loaded.state` stays at the pre-post graph for the rest of the process. The next process runs `DbAgentHistory.reconcileStartup`, which applies events after the projection checkpoint to the in-memory graph. That startup path leaves `graph.revision` at the pre-post value until a later successful `DbAgent.persistGraphProjection`. The ticket and Decision 12 — Store the event before the projection leave this projection-Error path unnamed.

## 3. Arch

- No findings. [Unlimited event history architecture](../../arch.md) section 4 still matches the code. Startup stays `Database.loadPersistedStateFor`, `Database.getMaxEventId`, `Database.getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. Poll stays the hot window or `Database.getEventsAfter`. The write order is outside those two flows.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2966` printed `Permission denied`. `bash scripts/check-test.sh 2966` printed `DONE` and `/tmp/ambit-full-suite-20261207-163620.log`.
- **Server.** `scripts/agent-test.sh --full` passed 809, failed 0, skipped 1. Total 810. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1952, failed 0, skipped 4. Total 1956. The skips are ``listForPush without git still returns walk``, ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, and ``planServerFilePresentOps transitions only matching absent files``.
- **Failed append.** ``a failed append leaves the projection and the graph unchanged`` in `tests/Server.Tests/PersistApplyTests.fs` posts one Change through `CoreMailboxApi.postEvent` with `appendEvent` returning Error. It checks the error text, equal `eventId`, the new child absent from the live graph, equal `graph.revision`, and equal `events` row count.
- **Revision on the stored id.** ``a posted Change keeps the projection revision on the stored event id`` posts one Change on `admittedHostDb`. A before-insert trigger rejects the row when `graph.revision` is already at or past the new event id. After the post, `graph.revision` equals the stored event id, and that id has one `events` row.
- **Helpers.** `postBody`, `stateOf`, `addRootChild`, and `requireOk` live in `tests/Server.Tests/PersistApplyTests.fs`. `requireDbConnStr`, `resetTestDatabase`, `admittedHostDb`, `admittedCredentials`, and `testCaller` live in `tests/Server.Tests/TestBackend.fs`. `Database.getConnection` and `Database.getEvents` live in `src/Server/Database.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `Map.toList` on `newState.graph.nodes` to test emptiness. That walks every node on each projection commit.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** [F# source](../../../../.agents/rules/fsharp-source.md) names `Map.toList graph.nodes` as a full-graph scan to avoid. The call sits in `DbAgent.persistGraphProjection`. This ticket leaves that line. The fix keeps the write order.
