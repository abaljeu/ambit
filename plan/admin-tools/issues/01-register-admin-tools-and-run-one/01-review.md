# 01 — Register admin tools and run one

Ticket: [[01-register-admin-tools-and-run-one-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Code head `94c91a8b` on `cursor/git-admin-ticket-0043` is pull request [01: Register admin tools and run one](https://github.com/abaljeu/ambit/pull/732). The range is `origin/staging...HEAD`. The merge base is `778f9285`.

The prior fix brief is met. `CoreEventDispatch.notePlacedStopName` removes the NodeId when the body is `ActorStop`. `CoreEventDispatch.actorStop` reads the placed name, stores it on the stop event, then calls `notePlacedStopName`. `CoreEventDispatch.appendLifecycle` calls that same function, so `CoreMailboxActors.runCancel` clears the row. A second `actorStop` on that node, with no new StartActor, stores `commandName` `""`. The table holds a NodeId only while a StartActor with a non-empty name is stored and its stop is not stored yet.

`RunAgentActor`, `TestActor`, `SearchActor`, and `GithubTransportActor` have no diff from the parent of `e820da89` to `94c91a8b`. Non-admin placement passes `None`. The stored stop `commandName` is `""`. The chip matches that parent.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. It printed function sizes only. Each measured binding is within 40 lines. `CoreEventDispatch.notePlacedStopName` is 18 lines. `CoreEventDispatch.placedActorName` is 5 lines. `CoreEventDispatch.actorStop` is 24 lines. `ActorLive.chipWhenUnlabeled` is 9 lines. `Api.postAdminTool` is 37 lines. `AdminTool.apply` is 18 lines. Added F# lines in the touched functions are 100 characters or less. The scan's `MUTABLE` check is the `mutable` keyword. That keyword is absent from the added lines. The stop-name table is a `ref` cell inside `ConditionalWeakTable`, keyed by the event-log ref.
- **Hard.** [F# source](../../../../.agents/rules/fsharp-source.md) says group related parameters into a named type that already exists. [Smell baseline](../../../context/SMELLS.md) Argument Count is the same list: more than four positional arguments. `AdminTool.apply` takes `tools`, `dataDir`, `graph`, `nodeId`, and `toolName`. `AdminToolContext` already holds `dataDir`, `graph`, and `nodeId`. Alan, 2026-12-13 9:36 PM ET, leaves those five arguments for the refactor round. This review does not change that list.
- **Refactor note.** Smell: Overcomplication. `CoreEventDispatch.placedStopTable` keeps a side table. The event log already stores each StartActor name and each ActorStop. A walk of that log, taking the newest StartActor or ActorStop for the node, can replace the table. This review leaves the table. The refactor round can do that walk. It is not a Miss.
- **Names.** `AdminTool`, `AdminRegistry`, `AdminReport`, `AdminToolInfo`, and `AdminToolRequest` keep `[<RequireQualifiedAccess>]`. `placedStopTable`, `notePlacedStopName`, `placedActorName`, and `chipWhenUnlabeled` are private.
- **Rules.** [Core API](../../../../.agents/rules/core-api.md) stays as it is. The plan diff matches [Refer by name](../../../../.agents/rules/refer-by-name.md). The scan printed no bare id and no consecutive blank line, per [Writing markdown](../../../../.agents/rules/writing-markdown.md).

## 2. Spec

The score uses the ticket Decisions and [Map section 2](../../map.md). `plan/admin-tools/spec.md` is absent, so the Spec pointer above has no file. No Missing, Partial, Wrong, Extra, or Unnamed item.

- **Place.** `Api.postAdminTool` decodes `AdminToolRequest`. A decode error returns `{ ok = false; detail = "Admin tool request failed." }`. `AdminRegistry.actorOrder` returns `Error "Admin tool: none."` for an unknown name. `Ok order` calls `MailboxHost.postActorOrder` with `Some request.toolName`. `Ok` returns `{ ok = true; detail = "" }`.
- **Actor.** `AdminTool.actorOrder` builds the `ActorFunction`. `actorName` is the tool name. `actorNodeId` is the named Node. The function calls `AdminTool.apply` with `run.getGraph ()`. `AdminTool.actorResultOf` maps `ok` true to `ActorReport` and `ok` false to `ActorFailed`.
- **Scope inside the actor.** A missing name in `AdminTool.apply` returns `ActorFailed "Admin tool: none."`. A scope `Error` returns `ActorFailed` of that sentence and leaves `runTool` uncalled. `GitLock.workspaceTreeScope` admits a Workspace Node. `GitLock.runClearGitLock` returns before `GitRun.withCallGate` when `GitLock.osGitProcessLive` is true. The in-flight read and the delete stay inside `GitRun.withCallGate`. A lock whose path resolves outside the git directory is not deleted.
- **Queue.** `CoreMailboxLoop.scheduleActorOrder` calls `CoreActorPool.startFunction`, then `schedule`. A live `actorNodeId` returns `Error "actor node already has a live Actor"`. `CoreActorPool.runFinish` drops the live row for `ActorReport`. `CoreMailboxLoop.replyAffirmedStart` stores the placed name through `CoreEventDispatch.appendLifecycle` before the mailbox dequeues `Notice.ActorStopped`.
- **Admin chip.** ``git status names the lock file and no live git process`` stores a StartActor for Workspace `life` with `commandName` `Git status`, then reads the notice `actorStop` stores. `ActorLive.lastCmdResult` returns `CmdLastResult.Detail (Some "Git status", "Git lock: index.lock. Git process: none.")`. The same fact stores a StartActor for File `note.txt` and reads the refusal notice. `ActorLive.lastCmdResult` returns `CmdLastResult.Error (Some "Git status", "This tool runs on a Workspace Node.")`. Event log prepends, so the later Workspace stop is `workspaceStops.[0]`. That stop's `commandName` is `""`. The earlier stop stays `Git status`.
- **Non-admin stop.** `CoreMailboxActors.postBuiltOrder` sets `PlacedOrder.commandName` to `None`. `queueAdmittedAi`, `queueAdmittedTest`, and `queueAdmittedQuery` use that path. `CoreMailboxApi.recordSearchStart` and `GithubTransportActor` use `coreMailboxStartActorFromFunction`, which passes `None`. `replyAffirmedStart` stores `""`. `notePlacedStopName` removes that NodeId when the stored name is `""`. `actorStop` then copies `""`. Before `e820da89`, `appendLifecycle` stored `commandName` `""` and `actorStop` stored `commandName` `""`. The stored events match that parent.
- **Non-admin chip.** `ActorLive.chipWhenUnlabeled` uses `commandName` when the runnable label is absent and `commandName` is non-empty. With `""`, the chip is the runnable label, or none when that label is absent. `ActorSucceeded`, `ActorQuery`, and `ActorCancelled` still use that label only. ``empty AiKeys names Cursor missing key on ActorStop`` and ``setFake unauthorized names Cursor on ActorStop`` expect chip `None`. ``TestActor non-hello preserves Focus Children and posts no Change`` expects stop `commandName` `""`. Those three files have no diff from `origin/staging`. They passed in this suite.
- **Live rule.** A live git process is `GitRun.callInFlight` for that repository directory, or `GitLock.osGitProcessLive`.
- **Clear and status.** An idle lock becomes `ActorReport "Cleared stale git lock: index.lock."` and one `GIT-LOCK` line. `GitLock.runGitStatus` returns the lock list and deletes nothing.
- **List.** `AdminRegistry.tools` lists `GitLock.gitStatusTool`, then `GitLock.clearGitLockTool`. `GET /ambit/admin-tools` returns that list through `Auth.IsAuthenticated`. `POST /ambit/admin-tool` is registered through `withAdmittedChanges`.
- **Browser.** The Browser command path stays on [02 — Run an admin tool on the focused Node](../02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md).

## 3. Arch

- No findings. `plan/admin-tools/arch.md` is absent. The boundary is [GLOSSARY](../../../../GLOSSARY.md) **Core** and **Actor function**. Core owns the event log and the Actor pool. An Actor function is defined outside Core. `CoreEventDispatch` records the placed stop name on the event-log table and copies it in `actorStop`. `AdminRegistry` stays with the admin place. Core does not read `AdminRegistry.tools`.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2715` printed `DONE` and `/tmp/ambit-full-suite-20261214-032512.log`. The suite ran at commit `94c91a8b`.
- **Server.** Passed 844, failed 0, skipped 1. Total 845.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared.** Passed 1971, failed 0, skipped 4. Total 1975.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **List and status.** ``git status names the lock file and no live git process`` calls `AdminRegistry.listRegisteredTools` and `AdminRegistry.apply` for `Git status`. The result is `ActorReport "Git lock: index.lock. Git process: none."`. The fact stores each StartActor with `commandName` `Git status`, calls `actorStop`, and reads that name on the report notice and on the File refusal notice. A later `actorStop` for the Workspace, with no new StartActor, stores `commandName` `""`.
- **Stale clear.** ``clear stale lock deletes the lock and logs that it was cleared as stale`` calls `AdminRegistry.apply` for `Clear git lock`.
- **In-flight clear.** ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart`, runs Clear git lock, and calls `GitRun.noteCallFinish` in `finally`.
- **Refusal.** ``a refused admin tool run changes nothing`` runs Clear git lock and Git status on the File Node, runs Clear git lock through the outside symlink, and calls `AdminRegistry.actorOrder` for `Missing tool`.
- **Fact count.** `tests/Server.Tests/GitLockTests.fs` still has those four facts.
- **Non-admin facts.** ``empty AiKeys names Cursor missing key on ActorStop`` and ``setFake unauthorized names Cursor on ActorStop`` expect chip `None` and passed. ``TestActor non-hello preserves Focus Children and posts no Change`` expects stop `commandName` `""` and passed.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `src/Shared/Gambol.Shared.fsproj` compiles `ServerCapabilities.fs` before `Serialization.fs`, so `AdminToolRequest` has its own guid codec.
- **Fix.** Compile `ServerCapabilities.fs` after `Serialization.fs`, then call `Serialization.encodeNodeId` and `Serialization.decodeNodeId` from `AdminToolRequest`.
- **Decision.** Rejected for this ticket. The private codec matches `Serialization.encodeNodeId` and `Serialization.decodeNodeId`. This ticket closes `src/Shared/Gambol.Shared.fsproj`.
