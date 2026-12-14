# 01 — Register admin tools and run one

Ticket: [[01-register-admin-tools-and-run-one-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `c081d3fa` on `cursor/git-admin-ticket-0043` is pull request [01: Register admin tools and run one](https://github.com/abaljeu/ambit/pull/732). The range is `origin/staging...HEAD`. The merge base is `778f9285`.

`CoreEventDispatch.placedActorName` reads the newest stored `Order.StartActor` for the focus Node. `CoreEventDispatch.isRegisteredAdminTool` keeps that `actorName` when the name is in `AdminRegistry.tools`. `CoreEventDispatch.actorStop` stores that string on `commandName`. `ActorLive.chipWhenUnlabeled` shows it for `ActorReport` and for `ActorFailed` when the Node has no runnable label.

The stored stop for `ai`, `test`, `query`, `search`, `github-load`, and `github-save` is `commandName` `""`. That matches `actorStop` before commit `e820da89`. The full suite passes. The miss is the dependency: Core dispatch reads the admin registry. The admin place carries the name.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. It printed function sizes only. Each measured binding is within 40 lines. `CoreEventDispatch.isRegisteredAdminTool` is 5 lines. `CoreEventDispatch.placedActorName` is 11 lines. `ActorLive.chipWhenUnlabeled` is 9 lines. Added F# lines in the range are 100 characters or less.
- **Mutable.** The scan's `MUTABLE` check is the `mutable` keyword. That keyword is absent from the added lines. `GitRun.inFlight` is the dictionary for the in-flight count. `GitRun.withCallGate` is the gate.
- **Hard.** [F# source](.agents/rules/fsharp-source.md) says group related parameters into a named type that already exists. `AdminTool.apply` takes `tools`, `dataDir`, `graph`, `nodeId`, and `toolName`. `AdminToolContext` already holds `dataDir`, `graph`, and `nodeId`. The ticket decision leaves those five arguments for the refactor round. This review leaves that list as it is.
- **Names.** `AdminTool`, `AdminRegistry`, `AdminReport`, `AdminToolInfo`, and `AdminToolRequest` keep `[<RequireQualifiedAccess>]`. `placedActorName`, `isRegisteredAdminTool`, and `chipWhenUnlabeled` are private.
- **Rules.** [Core API](.agents/rules/core-api.md) stays as it is. The plan diff matches [Refer by name](.agents/rules/refer-by-name.md). The scan printed no bare id and no consecutive blank line, per [Writing markdown](.agents/rules/writing-markdown.md).

## 2. Spec

The score uses the ticket Decisions and [Map section 2](../../map.md). `plan/admin-tools/spec.md` is absent, so the Spec pointer above has no file.

- **Place.** `Api.postAdminTool` decodes `AdminToolRequest`. A decode error returns `{ ok = false; detail = "Admin tool request failed." }`. `AdminRegistry.actorOrder` returns `Error "Admin tool: none."` for an unknown name. `Ok order` calls `MailboxHost.postActorOrder`. `Ok` returns `{ ok = true; detail = "" }`.
- **Actor.** `AdminTool.actorOrder` builds the `ActorFunction`. `actorName` is the tool name. `actorNodeId` is the named Node. The function calls `AdminTool.apply` with `run.getGraph ()`. `AdminTool.actorResultOf` maps `ok` true to `ActorReport` and `ok` false to `ActorFailed`.
- **Scope inside the actor.** A missing name in `AdminTool.apply` returns `ActorFailed "Admin tool: none."`. A scope `Error` returns `ActorFailed` of that sentence and leaves `runTool` uncalled. `GitLock.workspaceTreeScope` admits a Workspace Node.
- **Queue.** `CoreMailboxLoop.scheduleActorOrder` calls `CoreActorPool.startFunction`, then `schedule`. A live `actorNodeId` returns `Error "actor node already has a live Actor"`. `CoreActorPool.runFinish` drops the live row for `ActorReport`. `CoreMailboxLoop.replyAffirmedStart` stores `Order.StartActor` through `CoreEventDispatch.appendLifecycle` before a later turn reads the stop notice. That append stores `commandName` `""`.
- **Admin chip.** ``git status names the lock file and no live git process`` stores a StartActor for Workspace `life`, then reads the notice `actorStop` stores. `commandName` is `Git status`. `ActorLive.lastCmdResult` returns `CmdLastResult.Detail (Some "Git status", "Git lock: index.lock. Git process: none.")`. The same fact stores a StartActor for File `note.txt` and reads the refusal notice. `ActorLive.lastCmdResult` returns `CmdLastResult.Error (Some "Git status", "This tool runs on a Workspace Node.")`.
- **Non-admin stop.** `RunAgentActor.aiActorOrder` sets `actorName` `ai`. `CoreMailboxActors.queueAdmittedTest` uses `test`. `queueAdmittedQuery` uses `query`. `CoreMailboxApi.recordSearchStart` uses `search`. `GithubTransportActor.transportActorName` uses `github-load` and `github-save`. None of those names is in `AdminRegistry.tools`, so `actorStop` stores `commandName` `""`. `ActorLive.chipWhenUnlabeled` with `""` returns the runnable label, or `None` when that label is absent. `ActorFailed` before `e820da89` used that label only. `ActorSucceeded`, `ActorQuery`, and `ActorCancelled` still use that label only. `CoreMailboxActors.runCancel` stores the cancel through `appendLifecycle`, whose `commandName` is `""`.
- **Live rule.** A live git process is `GitRun.callInFlight` for that repository directory, or `GitLock.osGitProcessLive`. `GitLock.runClearGitLock` returns the live sentence before `GitRun.withCallGate` when the OS scan finds a git process.
- **Clear and status.** An idle lock becomes `ActorReport "Cleared stale git lock: index.lock."` and one `GIT-LOCK` line. `GitLock.runGitStatus` returns the lock list and deletes nothing.
- **List.** `AdminRegistry.tools` lists `GitLock.gitStatusTool`, then `GitLock.clearGitLockTool`. `GET /ambit/admin-tools` returns that list through `Auth.IsAuthenticated`. `POST /ambit/admin-tool` is registered through `withAdmittedChanges`.
- **Browser.** The Browser command path stays on [02 — Run an admin tool on the focused Node](../02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md).

## 3. Arch

`plan/admin-tools/arch.md` is absent. The boundary is [GLOSSARY](../../../../GLOSSARY.md) **Core** and **Actor function**. Core owns the event log and the Actor pool. An Actor function is defined outside Core and works to the Core API. Core does not own that actor definition.

- **Blocker.** `CoreEventDispatch.isRegisteredAdminTool` in `src/Server/Core/CoreEventDispatch.fs` reads `AdminRegistry.tools`. `CoreEventDispatch.placedActorName` copies `Order.StartActor.actorName` onto the stop only when that read matches. Every stop, including an AI stop, walks the event log and consults the admin registry. Before `e820da89`, `actorStop` stored `commandName` `""` and did not do that walk. The admin place already has the tool name: `AdminTool.actorOrder` sets `actorName`, and `MailboxHost.postActorOrder` copies it onto `PlacedOrder.commandName`. `CoreMailboxLoop.replyAffirmedStart` then drops that string, because `appendLifecycle` stores `""`. The place carries the name. Core stores that string. Core does not ask the registry which names are tools.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2713` printed `DONE` and `/tmp/ambit-full-suite-20261214-024733.log`. The suite ran at commit `c081d3fa`.
- **Server.** Passed 844, failed 0, skipped 1. Total 845.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared.** Passed 1971, failed 0, skipped 4. Total 1975.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **List and status.** ``git status names the lock file and no live git process`` calls `AdminRegistry.listRegisteredTools` and `AdminRegistry.apply` for `Git status`. The result is `ActorReport "Git lock: index.lock. Git process: none."`. The fact stores `Order.StartActor` through `appendLifecycle`, calls `actorStop`, and reads `commandName` `Git status`. `ActorLive.lastCmdResult` returns that chip. The File refusal in the same fact reads chip `Git status`.
- **Stale clear.** ``clear stale lock deletes the lock and logs that it was cleared as stale`` calls `AdminRegistry.apply` for `Clear git lock`.
- **In-flight clear.** ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart`, runs Clear git lock, and calls `GitRun.noteCallFinish` in `finally`.
- **Refusal.** ``a refused admin tool run changes nothing`` runs Clear git lock and Git status on the File Node, runs Clear git lock through the outside symlink, and calls `AdminRegistry.actorOrder` for `Missing tool`.
- **Non-admin facts.** ``empty AiKeys names Cursor missing key on ActorStop`` and ``setFake unauthorized names Cursor on ActorStop`` expect chip `None` and passed. ``TestActor non-hello preserves Focus Children and posts no Change`` expects stop `commandName` `""` and passed.
- **Helpers.** `newTempDir`, `testCaller`, and `cannedHandlers` live in `tests/Server.Tests/TestBackend.fs`. `FileNodeOps.planCreateWorkspace` and `FileNodeOps.planCreateOwnedFile` live in `src/Shared/FileNodeOps.fs`. `Op.apply` lives in `src/Shared/History.fs`. `applyOps`, `lifeWorkspace`, `lifeDir`, `writeLock`, and `logText` live in `tests/Server.Tests/GitLockTests.fs`. `withHost`, `withFake`, `seedAskTree`, `startAsk`, and `expectActorFailed` live in `tests/Server.Tests/AskCancelHarness.fs`. `lastActorStopEvent` lives in `tests/Server.Tests/AgentAuthErrorTests.fs`.

## 5. Miss

- **Blocker.** `CoreEventDispatch.isRegisteredAdminTool` and `CoreEventDispatch.placedActorName` consult `AdminRegistry.tools`. The admin place carries the stop name on `PlacedOrder.commandName`. Core stores that string on the StartActor event and copies it onto the stop. A non-admin place leaves that string empty, so the stop `commandName` stays `""`, as before `e820da89`.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `src/Shared/Gambol.Shared.fsproj` compiles `ServerCapabilities.fs` before `Serialization.fs`, so `AdminToolRequest` has its own guid codec.
- **Fix.** Compile `ServerCapabilities.fs` after `Serialization.fs`, then call `Serialization.encodeNodeId` and `Serialization.decodeNodeId` from `AdminToolRequest`.
- **Decision.** Rejected for this ticket. The private codec matches `Serialization.encodeNodeId` and `Serialization.decodeNodeId`. This ticket closes `src/Shared/Gambol.Shared.fsproj`.

## Fix brief

The ticket Stop when line about a source file beyond the Outputs list yields for the files this brief names. `AdminTool.apply` keeps its five arguments.

Read:

- `src/Server/Core/CoreEventDispatch.fs` — `appendLifecycle`, `isRegisteredAdminTool`, `placedActorName`, `actorStop`
- `src/Server/Core/CoreMailboxLoop.fs` — `replyAffirmedStart`
- `src/Server/Core/MailboxHost.fs` — `postActorOrder`
- `src/Server/Core/CoreMailboxActors.fs` — `postBuiltOrder`
- `src/Server/Core/CoreMailboxApi.fs` — `coreMailboxStartActorFromFunction`
- `src/Server/Api.fs` — `postAdminTool`
- `src/Server/AdminTool.fs` — `actorOrder`
- `src/Shared/ActorLive.fs` — `chipWhenUnlabeled`, `resultOf`
- `tests/Server.Tests/GitLockTests.fs` — ``git status names the lock file and no live git process``

Change:

- `MailboxHost.postActorOrder` takes the stop command name from the admin caller. Callers other than `Api.postAdminTool` pass none. `Api.postAdminTool` passes `request.toolName`.
- `CoreMailboxActors.postBuiltOrder` sets `PlacedOrder.commandName` to none. That place is `ai`, `test`, and `query`.
- `CoreMailboxLoop.replyAffirmedStart` stores the placed command name on the StartActor event. None stores `""`. `appendLifecycle` accepts that command name. Callers that omit it keep `""`.
- `CoreEventDispatch.placedActorName` returns the newest StartActor event's `commandName` for that Node, or `""`. Delete `isRegisteredAdminTool`. `CoreEventDispatch` does not read `AdminRegistry`.
- ``git status names the lock file and no live git process`` stores each StartActor with `commandName` `Git status`, then reads that name on the report notice and on the File refusal notice. The fact count stays four.
- ``empty AiKeys names Cursor missing key on ActorStop``, ``setFake unauthorized names Cursor on ActorStop``, and ``TestActor non-hello preserves Focus Children and posts no Change`` stay as they are. Their stop `commandName` stays `""`.

Test helpers for the chip fact are `newTempDir`, `testCaller`, and `cannedHandlers` in `tests/Server.Tests/TestBackend.fs`, and `applyOps`, `lifeWorkspace`, and `writeLock` in `tests/Server.Tests/GitLockTests.fs`.
