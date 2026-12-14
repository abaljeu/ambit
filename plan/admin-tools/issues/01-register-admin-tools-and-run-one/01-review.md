# 01 — Register admin tools and run one

Ticket: [[01-register-admin-tools-and-run-one-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `e820da89` on `cursor/git-admin-ticket-0043` is pull request [01: Register admin tools and run one](https://github.com/abaljeu/ambit/pull/732). The range is `origin/staging...HEAD`. The merge base is `778f9285`.

`CoreEventDispatch.placedActorName` reads the newest stored `Order.StartActor` for the focus Node. `EventLog.append` keeps that Event at the head, and `List.tryPick` returns it. `CoreEventDispatch.actorStop` copies `actorName` onto the stop notice `commandName`. `ActorLive.chipWhenUnlabeled` uses that name for `ActorReport` and for `ActorFailed` when the Node has no runnable label. ``git status names the lock file and no live git process`` reads the notice `actorStop` stores. The fact count stays four.

`POST /ambit/admin-tool` places a known tool as `Order.StartActor` through `MailboxHost.postActorOrder`. The actor calls `AdminTool.apply` with `getGraph` and returns `ActorReport` or `ActorFailed` on `Notice.ActorStopped`. Section 2 and Section 3 use the ticket and [Map section 2](../../map.md).

The prior fix brief is met on the admin-tool path. Two AI Actor facts still expect chip `None` on an empty Graph. Those facts fail. The next step is build. `AdminTool.apply` keeps its five arguments for the refactor round.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. It printed function sizes only. `GitLock.repoDirOf` is 26 lines. `GitLock.finalDirectory` is 11 lines, `GitLock.finalFile` is 7 lines, and `GitLock.resolve` is 19 lines. The size scan skips a `let` whose result type contains a comma, so those three were measured by line span. Each binding is within 40 lines. `CoreEventDispatch.placedActorName` is 10 lines. `ActorLive.chipWhenUnlabeled` is 9 lines. `GitLock.fs` is 318 lines. `Api.fs` is 600 lines. `History.fs` is 718 lines. `AdminTool.fs` is 78 lines. `CoreEventDispatch.fs` is 413 lines. `ActorLive.fs` is 188 lines.
- **Line length.** Added F# lines in the range are 100 characters or less. The scan checks that limit on an untracked F# file. This count is from the added lines of the tracked F# files, including the chip hunks in `CoreEventDispatch.fs`, `ActorLive.fs`, and `GitLockTests.fs`.
- **Mutable.** The scan's `MUTABLE` check is the `mutable` keyword. That keyword is absent. `GitRun.inFlight` is the dictionary for the in-flight count. `GitRun.withCallGate` is the gate. `GitRun.gitCapture` keeps the start flag in an array cell so `GitRun.noteCallFinish` runs from `finally`.
- **Hard.** [F# source](.agents/rules/fsharp-source.md) says group related parameters into a named type that already exists. `AdminTool.apply` takes `tools`, `dataDir`, `graph`, `nodeId`, and `toolName`. `AdminToolContext` already holds `dataDir`, `graph`, and `nodeId`. The ticket process names those five arguments. The refactor round fixes this. This review leaves the argument list as it is.
- **Names.** `AdminTool`, `AdminRegistry`, `AdminReport`, `AdminToolInfo`, and `AdminToolRequest` keep `[<RequireQualifiedAccess>]`. `AdminTool.apply` is one word. The qualifier distinguishes it. `placedActorName` and `chipWhenUnlabeled` are private.
- **Rules.** [Core API](.agents/rules/core-api.md) stays as it is. The plan diff matches [Refer by name](.agents/rules/refer-by-name.md). The scan printed no bare id and no consecutive blank line, per [Writing markdown](.agents/rules/writing-markdown.md).

## 2. Spec

- **Place.** `Api.postAdminTool` decodes `AdminToolRequest`. A decode error returns `{ ok = false; detail = "Admin tool request failed." }`. `AdminRegistry.actorOrder` returns `Error "Admin tool: none."` for an unknown name, and that sentence is the HTTP `detail`. `Ok order` calls `MailboxHost.postActorOrder`. `Ok` returns `{ ok = true; detail = "" }`. `Error detail` returns `{ ok = false; detail = detail }`.
- **Actor.** `AdminTool.actorOrder` builds the `ActorFunction`. `actorName` is the tool name. `actorNodeId` is the named Node. The function calls `AdminTool.apply` with `run.getGraph ()`. `GitLock.gitStatusTool` and `GitLock.clearGitLockTool` declare `runTool : AdminToolContext -> AdminReport`. `AdminTool.actorResultOf` maps `ok` true to `ActorReport` and `ok` false to `ActorFailed`. The ticket process names that split.
- **Scope inside the actor.** A missing name in `AdminTool.apply` returns `ActorFailed "Admin tool: none."`. A scope `Error` returns `ActorFailed` of that sentence and leaves `runTool` uncalled. `GitLock.workspaceTreeScope` admits a Workspace Node. Any other kind returns `This tool runs on a Workspace Node.`
- **Queue.** `CoreMailboxLoop.scheduleActorOrder` calls `CoreActorPool.startFunction`, then `schedule`. A live `actorNodeId` returns `Error "actor node already has a live Actor"`. `CoreActorPool.runFinish` drops the live row for `ActorReport`. `CoreActorPool.postStopUnlessCancelled` posts `Notice.ActorStopped` unless the row token is cancelled. `CoreActorPool.runSchedule` starts the work with `Async.Start`. `CoreMailboxLoop.replyAffirmedStart` stores `Order.StartActor` on the mailbox thread before that queue reads the stop notice.
- **Chip.** `MailboxHost.postActorOrder` sets `PlacedOrder.commandName` from `actorName`. `CoreEventDispatch.actorStop` stores `commandName` from `placedActorName`. `ActorLive.resultOf` shows `ActorReport` as `CmdLastResult.Detail` and `ActorFailed` as `CmdLastResult.Error`. `ActorLive.chipWhenUnlabeled` keeps a runnable label. When that label is absent and `commandName` is non-empty, the chip is `commandName`. ``git status names the lock file and no live git process`` stores a StartActor for Workspace `life`, then reads the notice `actorStop` stores. `commandName` is `Git status`. `ActorLive.lastCmdResult` returns `CmdLastResult.Detail (Some "Git status", "Git lock: index.lock. Git process: none.")`. The same fact stores a StartActor for File `note.txt` and reads the refusal notice. `ActorLive.lastCmdResult` returns `CmdLastResult.Error (Some "Git status", "This tool runs on a Workspace Node.")`.
- **Live rule.** A live git process is `GitRun.callInFlight` for that repository directory, or `GitLock.osGitProcessLive`. `GitLock.runClearGitLock` returns `Git process is live. Lock left in place.` when the OS scan finds a git process, before `GitRun.withCallGate`. Otherwise that gate holds `GitRun.callInFlight` and `GitLock.clearIdle`.
- **Clear and status.** An idle lock becomes `ActorReport "Cleared stale git lock: index.lock."` and one `GIT-LOCK` line `cleared stale lock index.lock`. `GitLock.runGitStatus` returns `ActorReport` of the lock list and `Git process: none.` or `Git process: live.` and deletes nothing. No `.git` directory returns `ActorReport "Git repository: none."`.
- **Tree.** `GitLock.admitPath` returns `Path is outside the Workspace tree.` when the final directory lands outside the data directory. `GitLock.deleteLocks` leaves every lock when `GitLock.stays` is false for any lock. For `Graph.rootId`, `GitLock.repoDirOf` uses `DocumentPersistPath.repositoryRoot` and `GitLock.enumerateLocks` walks that directory's `.git`.
- **List.** `AdminRegistry.tools` lists `GitLock.gitStatusTool`, then `GitLock.clearGitLockTool`. `GET /ambit/admin-tools` returns that name and description list through `Auth.IsAuthenticated`. `POST /ambit/admin-tool` is registered through `withAdmittedChanges`.
- **Browser.** The Browser command path stays on [02 — Run an admin tool on the focused Node](../02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md).

## 3. Arch

- No findings. The arch check uses Map section 2. `AdminRegistry.tools` is the registration list. Git status and Clear git lock share `GitLock.workspaceTreeScope`. The source range for the actor place is the Outputs list.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2701` printed `DONE` and `/tmp/ambit-full-suite-20261214-020005.log`. The suite ran at commit `e820da89`. `scripts/agent-test.sh --full` stops when `dotnet test` returns non-zero, so Shared ran as the script's second command: `dotnet test tests/Shared.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1`. That log is `/tmp/ambit-shared-suite-20261214-020653.log`.
- **Server.** Passed 842, failed 2, skipped 1. Total 845.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Server fail.** ``empty AiKeys names Cursor missing key on ActorStop`` in `tests/Server.Tests/AgentAuthErrorTests.fs`. Expected `CmdLastResult.Error (None, "Could not send message to Cursor: missing key")`. Actual chip `Some "ai"`.
- **Server fail.** ``setFake unauthorized names Cursor on ActorStop`` in `tests/Server.Tests/AgentAuthErrorTests.fs`. Expected `CmdLastResult.Error (None, "Could not send message to Cursor: unauthorized")`. Actual chip `Some "ai"`.
- **Shared.** Passed 1971, failed 0, skipped 4. Total 1975.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **List and status.** ``git status names the lock file and no live git process`` calls `AdminRegistry.listRegisteredTools` and `AdminRegistry.apply` for `Git status`. The result is `ActorReport "Git lock: index.lock. Git process: none."`. The lock file stays on disk. The fact stores `Order.StartActor` through `CoreEventDispatch.appendLifecycle`, calls `CoreEventDispatch.actorStop`, and reads `commandName` `Git status` on that notice. The fact encodes that notice and reads the same sentence after `EventJson.decode`. `ActorLive.lastCmdResult` returns the report chip `Git status`.
- **Refusal chip.** The same fact calls `AdminRegistry.apply` for `Git status` on the File Node, stores that StartActor, calls `actorStop` with `ActorFailed "This tool runs on a Workspace Node."`, and reads chip `Git status` from `ActorLive.lastCmdResult`.
- **Stale clear.** ``clear stale lock deletes the lock and logs that it was cleared as stale`` calls `AdminRegistry.apply` for `Clear git lock` and reads the lock path and `<dataDir>/SYSTEM/errors.log`.
- **In-flight clear.** ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart`, runs Clear git lock, and calls `GitRun.noteCallFinish` in `finally`.
- **Refusal.** ``a refused admin tool run changes nothing`` runs Clear git lock and Git status on the File Node, runs Clear git lock through the outside symlink, and calls `AdminRegistry.actorOrder` for `Missing tool`.
- **Seam.** The four facts observe `AdminRegistry.apply` and `AdminRegistry.actorOrder`. The git status fact also observes the notice `CoreEventDispatch.actorStop` stores.
- **Helpers.** `newTempDir` and `testCaller` live in `tests/Server.Tests/TestBackend.fs`. `FileNodeOps.planCreateWorkspace` and `FileNodeOps.planCreateOwnedFile` live in `src/Shared/FileNodeOps.fs`. `Op.apply` lives in `src/Shared/History.fs`. `applyOps`, `lifeWorkspace`, `lifeDir`, `writeLock`, and `logText` live in `tests/Server.Tests/GitLockTests.fs`. `withHost`, `withFake`, `seedAskTree`, `startAsk`, and `expectActorFailed` live in `tests/Server.Tests/AskCancelHarness.fs`. `lastActorStopEvent` lives in `tests/Server.Tests/AgentAuthErrorTests.fs`.

## 5. Miss

- **Failing test.** ``empty AiKeys names Cursor missing key on ActorStop`` in `tests/Server.Tests/AgentAuthErrorTests.fs` calls `ActorLive.lastCmdResult` with `Graph.create ()`. The stored stop `commandName` is `ai`. The fact expects chip `None`. The result chip is `Some "ai"`.
- **Failing test.** ``setFake unauthorized names Cursor on ActorStop`` in `tests/Server.Tests/AgentAuthErrorTests.fs` calls `ActorLive.lastCmdResult` with `Graph.create ()`. The stored stop `commandName` is `ai`. The fact expects chip `None`. The result chip is `Some "ai"`.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `src/Shared/Gambol.Shared.fsproj` compiles `ServerCapabilities.fs` before `Serialization.fs`, so `AdminToolRequest` has its own guid codec.
- **Fix.** Compile `ServerCapabilities.fs` after `Serialization.fs`, then call `Serialization.encodeNodeId` and `Serialization.decodeNodeId` from `AdminToolRequest`.
- **Decision.** Rejected for this ticket. The private codec matches `Serialization.encodeNodeId` and `Serialization.decodeNodeId`. This ticket closes `src/Shared/Gambol.Shared.fsproj`.

## Fix brief

Read:

- `tests/Server.Tests/AgentAuthErrorTests.fs` — ``empty AiKeys names Cursor missing key on ActorStop``, ``setFake unauthorized names Cursor on ActorStop``
- `src/Shared/ActorLive.fs` — `chipWhenUnlabeled`, `resultOf`
- `src/Server/Core/CoreEventDispatch.fs` — `placedActorName`, `actorStop`

Change:

- In both facts, the expected value is `CmdLastResult.Error (Some "ai", named)`. `named` stays the Cursor sentence each fact already builds. `Graph.create ()` stays the graph. The message assertions stay.
- `CoreEventDispatch.actorStop` and `ActorLive.resultOf` stay as they are. The admin-tool chip on ``git status names the lock file and no live git process`` stays. The fact count stays four.
- `AdminTool.apply` keeps its five arguments. The refactor round groups them.

Test helpers for the two facts are `withHost`, `withFake`, `seedAskTree`, `startAsk`, and `expectActorFailed` in `tests/Server.Tests/AskCancelHarness.fs`, and `lastActorStopEvent` in `tests/Server.Tests/AgentAuthErrorTests.fs`.
