Check: pass

# 14 — Store the event before the projection

Ticket: [[14-store-the-event-before-the-projection-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [14: Split DbAgent and group the stamp arguments](https://github.com/abaljeu/ambit/pull/687). The head is [14: Remove timing sensitivity from DbAgent startup sweep FIFO test](https://github.com/abaljeu/ambit/commit/386c14d2d41ec9d56b313cc05b520f57f9c2c228).

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. Added lines stay within 100 characters. Measured bindings in this diff stay at or under 40 lines.
- `DbAgent.fs` is 182 lines. `DbAgentLoaded.fs` is 305 lines. `DbAgentPost.fs` is 334 lines.
- `Database.stampPosted` and `Database.appendStampedEvent` take one `Database.EventStampHold`. `Database.executeAppend` takes one private `AppendedEvent`. `Database.appendEvent` takes four arguments.
- No findings.

## 2. Spec

- **All history kept.** This diff leaves `Database.clearEvents` on the recover path.
- **No history at startup.** `DbAgent.createLoaded` calls `DbAgentLoaded.loadReconciled`. That calls `DbAgentHistory.reconcileStartup`.
- **Old client catches up.** `DbAgentPost.eventsSince` calls `DbAgentHistory.eventsSince`.
- **Read on demand.** `DbAgentHistory.eventsSince` reads the database when the hot window misses the cursor.
- **Decision 13 — Store the event before the projection.** `DbAgentPost.storeThenPublish` runs the store step. `DbAgentPost.publishStoredChange` assigns `loaded.state` after that store returns Ok. A store Error returns before that assignment.
- **Unnamed — EventStampHold.** `Database.EventStampHold` is a public record with `connectionString` and `stamp`. The ticket and the spec leave that record unnamed.

## 3. Arch

- No findings. Section 4 startup runs through `DbAgentLoaded.loadReconciled`. The poll path runs through `DbAgentPost.eventsSince`.

## 4. Tests

- **Run.** `scripts/agent-test.sh --full` started pid 2975. `scripts/check-test.sh 2975` printed `DONE` and `/tmp/ambit-full-suite-20261208-210742.log`.
- **Server.** Passed 825, Failed 0, Skipped 1, Total 826. Duration 3 m 52 s.
- **Shared.** Passed 1953, Failed 0, Skipped 4, Total 1957. Duration 28 s.
- **CloudAgents.** `scripts/agent-test.sh --full` stops after Shared. The CloudAgents run set `AMBIT_FULL_SUITE=1` and ran `dotnet test tests/CloudAgents.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1`. Passed 62, Failed 0, Skipped 0, Total 62. Duration 1 s. Log `/tmp/ambit-cloudagents-suite.log`. Exit 0.
- **FIFO test.** ``DbAgent serves reads while sweep buffers FIFO mutations then trims`` in `tests/Server.Tests/DbAgentTests.fs` passed inside the Server run.
- **Gates.** `entered` and `release` are `TaskCompletionSource<unit>` with `RunContinuationsAsynchronously`. The sweep calls `entered.TrySetResult`, then blocks on `release.Task.Wait` with no time bound. The test awaits `entered.Task`, queues both posts, awaits the reads, then calls `release.TrySetResult`. The `finally` block calls `release.TrySetResult`.
- **Delays.** That test contains no `Task.Delay`, no timed `Wait`, and no spin.
- **Reads during the sweep.** `getStateFrom` and `CoreMailboxApi.getEventId` complete before `release`. `CoreMailboxApi.isReady` is false. The orphan remains in the graph. The revision equals `EventIdFixtures.storedId 4`. Both post tasks report `IsCompleted` false.
- **Queue.** `Async.StartImmediate` runs `CoreDoor.postEvents` until `MailboxHost.postForReplies` posts. Both messages sit in the mailbox before the reads start. `CoreMailboxLoop.isStartupRead` serves `GraphAtEvent`, `LastEventId`, and `EventsSince`. A posted Change stays queued until the sweep returns.
- **FIFO.** `CoreEventDispatch.appendNew` assigns `EventLog.nextId` when the mailbox stores the event. The test checks `EventId.value firstId < EventId.value secondId`.
- **Log order.** `EventLog.append` stores newest-head. `EventLog.since` keeps that order, so `CoreMailboxApi.getEventsSince` lists the second Change ahead of the first. The test sorts those Change rows by `EventId.value`, then expects submission ids `firstSubmission` then `secondSubmission`. The compared order is store order.
- **Trim.** After both posts, `CoreMailboxApi.isReady` is true, the orphan is absent, and both children are in the graph.
- **Hang points.** The suite finished. A hang in this test would sit on `entered.Task`, `getStateFrom`, `CoreMailboxApi.getEventId`, or a post result.
- **Helper.** `stateWithDetachedNode`, `host`, and `getStateFrom` live in `tests/Server.Tests/DbAgentTests.fs`.
- **Helper.** `admittedHostDb` and `admittedChanges` live in `tests/Server.Tests/TestBackend.fs`.
- **Helper.** `DbAgent.createForTest` lives in `src/Server/Core/DbAgent.fs`. The empty connection string makes `DbAgentPost.appendPersistedEvent` remember the event in memory.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `DbAgentPost.persistGraphProjection` calls `Map.toList` on `newState.graph.nodes` to test emptiness.
- **Fix.** Test emptiness with `Map.isEmpty`.
- **Accepted.** This ticket leaves the line.
