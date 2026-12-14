# 01 — Register admin tools and run one

Ticket: [[01-register-admin-tools-and-run-one-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `9f1dfd9c` on `cursor/git-admin-ticket-0043` is pull request [01: Register admin tools and run one](https://github.com/abaljeu/ambit/pull/732). The range is `origin/staging...HEAD`. The merge base is `778f9285`.

`Api.postAdminTool` passes `Some request.toolName` to `MailboxHost.postActorOrder`. `CoreMailboxApi.coreMailboxStartActorFromFunction` passes `None`. `CoreMailboxActors.postBuiltOrder` sets `PlacedOrder.commandName` to `None`. `CoreMailboxLoop.replyAffirmedStart` stores that placed name on the StartActor event. An empty placed name stores `commandName` `""`. `CoreEventDispatch.appendLifecycle` records a non-empty name in a map keyed by the event-log ref. `CoreEventDispatch.actorStop` copies the recorded name and leaves the row.

The prior fix brief is met. `RunAgentActor`, `TestActor`, `SearchActor`, and `GithubTransportActor` have no diff from the parent of `e820da89` to this commit. Their stored stop `commandName` is `""`. The table keeps a NodeId after the actor stops, so one mailbox grows without a bound of live actors, and a finished admin run leaves its row.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. It printed function sizes only. Each measured binding is within 40 lines. `CoreEventDispatch.notePlacedStopName` is 15 lines. `CoreEventDispatch.placedActorName` is 5 lines. `ActorLive.chipWhenUnlabeled` is 9 lines. `Api.postAdminTool` is 37 lines. Added F# lines in the touched functions are 100 characters or less.
- **Mutable.** The scan's `MUTABLE` check is the `mutable` keyword. That keyword is absent from the added lines. The stop-name table is a `ref` cell inside `ConditionalWeakTable`, keyed by the event-log ref.
- **Hard.** [F# source](.agents/rules/fsharp-source.md) says group related parameters into a named type that already exists. `AdminTool.apply` takes `tools`, `dataDir`, `graph`, `nodeId`, and `toolName`. `AdminToolContext` already holds `dataDir`, `graph`, and `nodeId`. The ticket decision leaves those five arguments for the refactor round. This review leaves that list as it is.
- **Names.** `AdminTool`, `AdminRegistry`, `AdminReport`, `AdminToolInfo`, and `AdminToolRequest` keep `[<RequireQualifiedAccess>]`. `placedStopTable`, `notePlacedStopName`, `placedActorName`, and `chipWhenUnlabeled` are private.
- **Rules.** [Core API](.agents/rules/core-api.md) stays as it is. The plan diff matches [Refer by name](.agents/rules/refer-by-name.md). The scan printed no bare id and no consecutive blank line, per [Writing markdown](.agents/rules/writing-markdown.md).

## 2. Spec

The score uses the ticket Decisions and [Map section 2](../../map.md). `plan/admin-tools/spec.md` is absent, so the Spec pointer above has no file.

- **Place.** `Api.postAdminTool` decodes `AdminToolRequest`. A decode error returns `{ ok = false; detail = "Admin tool request failed." }`. `AdminRegistry.actorOrder` returns `Error "Admin tool: none."` for an unknown name. `Ok order` calls `MailboxHost.postActorOrder` with `Some request.toolName`. `Ok` returns `{ ok = true; detail = "" }`.
- **Actor.** `AdminTool.actorOrder` builds the `ActorFunction`. `actorName` is the tool name. `actorNodeId` is the named Node. The function calls `AdminTool.apply` with `run.getGraph ()`. `AdminTool.actorResultOf` maps `ok` true to `ActorReport` and `ok` false to `ActorFailed`.
- **Scope inside the actor.** A missing name in `AdminTool.apply` returns `ActorFailed "Admin tool: none."`. A scope `Error` returns `ActorFailed` of that sentence and leaves `runTool` uncalled. `GitLock.workspaceTreeScope` admits a Workspace Node.
- **Queue.** `CoreMailboxLoop.scheduleActorOrder` calls `CoreActorPool.startFunction`, then `schedule`. A live `actorNodeId` returns `Error "actor node already has a live Actor"`. `CoreActorPool.runFinish` drops the live row for `ActorReport`. `CoreMailboxLoop.replyAffirmedStart` stores the placed name through `CoreEventDispatch.appendLifecycle` before the mailbox dequeues `Notice.ActorStopped`. `CoreActorPool.runSchedule` starts the body with `Async.Start`. `CoreMailboxApi.postNotice` posts that notice onto the mailbox queue.
- **Admin chip.** ``git status names the lock file and no live git process`` stores a StartActor for Workspace `life` with `commandName` `Git status`, then reads the notice `actorStop` stores. `ActorLive.lastCmdResult` returns `CmdLastResult.Detail (Some "Git status", "Git lock: index.lock. Git process: none.")`. The same fact stores a StartActor for File `note.txt` and reads the refusal notice. `ActorLive.lastCmdResult` returns `CmdLastResult.Error (Some "Git status", "This tool runs on a Workspace Node.")`.
- **Non-admin stop.** `CoreMailboxActors.queueAdmittedAi` places `RunAgentActor.aiActorOrder` through `postBuiltOrder`, whose `commandName` is `None`. `queueAdmittedTest` uses `test`. `queueAdmittedQuery` uses `query`. `CoreMailboxApi.recordSearchStart` uses `search` and passes `None` to `postActorOrder`. `GithubTransportActor` uses `github-load` and `github-save` through `coreMailboxStartActorFromFunction`, which passes `None`. `replyAffirmedStart` stores `""`. `notePlacedStopName` removes that NodeId when the stored name is `""`. `actorStop` then copies `""`. Before `e820da89`, `appendLifecycle` stored `commandName` `""` and `actorStop` stored `commandName` `""`. The stored events match that parent.
- **Non-admin chip.** `ActorLive.chipWhenUnlabeled` uses `commandName` when the runnable label is absent and `commandName` is non-empty. With `""`, the chip is the runnable label, or none when that label is absent. `ActorFailed` before `e820da89` used that label only. `ActorSucceeded`, `ActorQuery`, and `ActorCancelled` still use that label only. ``empty AiKeys names Cursor missing key on ActorStop`` and ``setFake unauthorized names Cursor on ActorStop`` expect chip `None`. ``TestActor non-hello preserves Focus Children and posts no Change`` expects stop `commandName` `""`. Those three assertions match the parent of `e820da89`.
- **Live rule.** A live git process is `GitRun.callInFlight` for that repository directory, or `GitLock.osGitProcessLive`. `GitLock.runClearGitLock` returns the live sentence before `GitRun.withCallGate` when the OS scan finds a git process.
- **Clear and status.** An idle lock becomes `ActorReport "Cleared stale git lock: index.lock."` and one `GIT-LOCK` line. `GitLock.runGitStatus` returns the lock list and deletes nothing.
- **List.** `AdminRegistry.tools` lists `GitLock.gitStatusTool`, then `GitLock.clearGitLockTool`. `GET /ambit/admin-tools` returns that list through `Auth.IsAuthenticated`. `POST /ambit/admin-tool` is registered through `withAdmittedChanges`.
- **Browser.** The Browser command path stays on [02 — Run an admin tool on the focused Node](../02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md).

## 3. Arch

`plan/admin-tools/arch.md` is absent. The boundary is [GLOSSARY](../../../../GLOSSARY.md) **Core** and **Actor function**. Core owns the event log and the Actor pool. An Actor function is defined outside Core and works to the Core API.

- **Boundary.** `CoreEventDispatch` records the placed stop name on the event-log table and copies it in `actorStop`. `AdminRegistry` stays with the admin place. The prior blocker, Core reading `AdminRegistry.tools`, is closed.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2713` printed `DONE` and `/tmp/ambit-full-suite-20261214-031016.log`. The suite ran at commit `9f1dfd9c`.
- **Server.** Passed 844, failed 0, skipped 1. Total 845.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared.** Passed 1971, failed 0, skipped 4. Total 1975.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **List and status.** ``git status names the lock file and no live git process`` calls `AdminRegistry.listRegisteredTools` and `AdminRegistry.apply` for `Git status`. The result is `ActorReport "Git lock: index.lock. Git process: none."`. The fact stores each StartActor with `commandName` `Git status`, calls `actorStop`, and reads that name on the report notice and on the File refusal notice.
- **Stale clear.** ``clear stale lock deletes the lock and logs that it was cleared as stale`` calls `AdminRegistry.apply` for `Clear git lock`.
- **In-flight clear.** ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart`, runs Clear git lock, and calls `GitRun.noteCallFinish` in `finally`.
- **Refusal.** ``a refused admin tool run changes nothing`` runs Clear git lock and Git status on the File Node, runs Clear git lock through the outside symlink, and calls `AdminRegistry.actorOrder` for `Missing tool`.
- **Non-admin facts.** ``empty AiKeys names Cursor missing key on ActorStop`` and ``setFake unauthorized names Cursor on ActorStop`` expect chip `None` and passed. ``TestActor non-hello preserves Focus Children and posts no Change`` expects stop `commandName` `""` and passed.
- **Helpers.** `newTempDir`, `testCaller`, and `cannedHandlers` live in `tests/Server.Tests/TestBackend.fs`. `FileNodeOps.planCreateWorkspace` and `FileNodeOps.planCreateOwnedFile` live in `src/Shared/FileNodeOps.fs`. `Op.apply` lives in `src/Shared/History.fs`. `applyOps`, `lifeWorkspace`, `lifeDir`, `writeLock`, and `logText` live in `tests/Server.Tests/GitLockTests.fs`. `withHost`, `withFake`, `seedAskTree`, `startAsk`, and `expectActorFailed` live in `tests/Server.Tests/AskCancelHarness.fs`. `lastActorStopEvent` lives in `tests/Server.Tests/AgentAuthErrorTests.fs`.

## 5. Miss

- **Stop-name table.** `CoreEventDispatch.notePlacedStopName` in `src/Server/Core/CoreEventDispatch.fs` adds a NodeId when the StartActor name is non-empty, and removes that NodeId when the name is `""`. `CoreEventDispatch.actorStop` copies the name and leaves the row. `CoreMailboxActors.runCancel` stores `ActorStop` through `appendLifecycle`, and `notePlacedStopName` ignores that body, so a cancel leaves the row. One mailbox therefore keeps one entry for every node whose newest StartActor name is non-empty. That set has no cap. A finished admin run leaves its name in the table for the life of that event-log ref. A later `actorStop` on that node, with no new StartActor, copies the finished run's tool name. A new mailbox allocates a new event-log ref in `CoreMailboxLoop.makeMailBox`, and `ConditionalWeakTable` drops the old ref when it is collected, so names stay on their own log. The test that locks the removal is ``git status names the lock file and no live git process`` in `tests/Server.Tests/GitLockTests.fs`.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `src/Shared/Gambol.Shared.fsproj` compiles `ServerCapabilities.fs` before `Serialization.fs`, so `AdminToolRequest` has its own guid codec.
- **Fix.** Compile `ServerCapabilities.fs` after `Serialization.fs`, then call `Serialization.encodeNodeId` and `Serialization.decodeNodeId` from `AdminToolRequest`.
- **Decision.** Rejected for this ticket. The private codec matches `Serialization.encodeNodeId` and `Serialization.decodeNodeId`. This ticket closes `src/Shared/Gambol.Shared.fsproj`.

## Fix brief

The ticket Stop when line about a fifth test yields for one more assertion inside ``git status names the lock file and no live git process``. The fact count stays four. `AdminTool.apply` keeps its five arguments. `RunAgentActor` stays unchanged.

Read:

- `src/Server/Core/CoreEventDispatch.fs` — `notePlacedStopName`, `placedActorName`, `actorStop`, `appendLifecycle`
- `src/Server/Core/CoreMailboxActors.fs` — `runCancel`
- `tests/Server.Tests/GitLockTests.fs` — ``git status names the lock file and no live git process``

Change:

- `notePlacedStopName` removes the NodeId when the body is `ActorStop`. `appendLifecycle` already calls `notePlacedStopName`, so `runCancel` clears the row.
- `actorStop` reads the name, copies it onto the stop event, then removes that NodeId. A second `actorStop` on that node, with no new StartActor, stores `commandName` `""`.
- The table then holds a NodeId only while a StartActor with a non-empty name is stored and its stop is not stored yet. That count is at most the live actors on that event-log ref. Keep the `ConditionalWeakTable` keyed by the event-log ref.
- ``git status names the lock file and no live git process`` still reads `Git status` on the report notice and on the File refusal notice. After those two notices, one more `actorStop` for the Workspace, with no new StartActor, stores `commandName` `""`.
- ``empty AiKeys names Cursor missing key on ActorStop``, ``setFake unauthorized names Cursor on ActorStop``, and ``TestActor non-hello preserves Focus Children and posts no Change`` stay as they are. Their stop `commandName` stays `""`.

Test helpers for the chip fact are `newTempDir`, `testCaller`, and `cannedHandlers` in `tests/Server.Tests/TestBackend.fs`, and `applyOps`, `lifeWorkspace`, and `writeLock` in `tests/Server.Tests/GitLockTests.fs`.
