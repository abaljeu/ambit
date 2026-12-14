# 01 — Register admin tools and run one

Ticket: [[01-register-admin-tools-and-run-one-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `335e822a` on `cursor/git-admin-ticket-0043` is pull request [01: Register admin tools and run one](https://github.com/abaljeu/ambit/pull/732). The range is `origin/staging...HEAD`. The merge base is `778f9285`.

`POST /ambit/admin-tool` places a known tool as `Order.StartActor` through `MailboxHost.postActorOrder`. The actor calls `AdminTool.apply` with `getGraph` and returns `ActorReport` or `ActorFailed` on `Notice.ActorStopped`. The Spec and Arch pointer files are absent. Section 2 and Section 3 use the ticket and [Map section 2](../../map.md).

Miss names the chip. The next step is build.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. It printed function sizes only. `GitLock.repoDirOf` is 26 lines. `GitLock.finalDirectory` is 11 lines, `GitLock.finalFile` is 7 lines, and `GitLock.resolve` is 19 lines. The size scan skips a `let` whose result type contains a comma, so those three were measured by line span. Each binding is within 40 lines. `GitLock.fs` is 318 lines. `Api.fs` is 600 lines. `History.fs` is 718 lines. `AdminTool.fs` is 78 lines.
- **Line length.** Added F# lines in the range are 100 characters or less. The scan checks that limit on an untracked F# file. This count is from the added lines of the tracked F# files.
- **Mutable.** The scan's `MUTABLE` check is the `mutable` keyword. That keyword is absent. `GitRun.inFlight` is the dictionary for the in-flight count. `GitRun.withCallGate` is the gate. `GitRun.gitCapture` keeps the start flag in an array cell so `GitRun.noteCallFinish` runs from `finally`.
- **Hard.** [F# source](.agents/rules/fsharp-source.md) says group related parameters into a named type that already exists. `AdminTool.apply` takes `tools`, `dataDir`, `graph`, `nodeId`, and `toolName`. `AdminToolContext` already holds `dataDir`, `graph`, and `nodeId`. The ticket process names those five arguments.
- **Names.** `AdminTool`, `AdminRegistry`, `AdminReport`, `AdminToolInfo`, and `AdminToolRequest` keep `[<RequireQualifiedAccess>]`. `AdminTool.apply` is one word. The qualifier distinguishes it.
- **Rules.** [Core API](.agents/rules/core-api.md) stays as it is. The plan diff matches [Refer by name](.agents/rules/refer-by-name.md). The scan printed no bare id and no consecutive blank line, per [Writing markdown](.agents/rules/writing-markdown.md).

## 2. Spec

- **Place.** `Api.postAdminTool` decodes `AdminToolRequest`. A decode error returns `{ ok = false; detail = "Admin tool request failed." }`. `AdminRegistry.actorOrder` returns `Error "Admin tool: none."` for an unknown name, and that sentence is the HTTP `detail`. `Ok order` calls `MailboxHost.postActorOrder`. `Ok` returns `{ ok = true; detail = "" }`. `Error detail` returns `{ ok = false; detail = detail }`.
- **Actor.** `AdminTool.actorOrder` builds the `ActorFunction`. `actorName` is the tool name. `actorNodeId` is the named Node. The function calls `AdminTool.apply` with `run.getGraph ()`. `GitLock.gitStatusTool` and `GitLock.clearGitLockTool` declare `runTool : AdminToolContext -> AdminReport`. `AdminTool.actorResultOf` maps `ok` true to `ActorReport` and `ok` false to `ActorFailed`. The ticket process names that split.
- **Scope inside the actor.** A missing name in `AdminTool.apply` returns `ActorFailed "Admin tool: none."`. A scope `Error` returns `ActorFailed` of that sentence and leaves `runTool` uncalled. `GitLock.workspaceTreeScope` admits a Workspace Node. Any other kind returns `This tool runs on a Workspace Node.`
- **Queue.** `CoreMailboxLoop.scheduleActorOrder` calls `CoreActorPool.startFunction`, then `schedule`. A live `actorNodeId` returns `Error "actor node already has a live Actor"`. `CoreActorPool.runFinish` drops the live row for `ActorReport`. `CoreActorPool.postStopUnlessCancelled` posts `Notice.ActorStopped` unless the row token is cancelled. `CoreEventDispatch.actorStop` stores `ActorReport detail`.
- **Wire.** `EventJson.encodeActorResult` tags `ActorReport` as `report`. `encodeActorStopped` adds `message` when that string is non-empty. `actorResultFrom` maps `report` to `ActorReport`. An empty message decodes as `""`.
- **Partial.** Map section 2 Report says the chip is the event `commandName` when the focused Node has no runnable label, and the place sets `commandName` to the tool name. `MailboxHost.postActorOrder` sets `PlacedOrder.commandName` from `actorName`. `CoreEventDispatch.lifecycleEvent` stores `commandName` as `""`. `CoreEventDispatch.actorStop` uses that envelope for `Notice.ActorStopped`. `CoreEventDispatch.appendLifecycle` uses it for the `Order.StartActor` row. `ActorLive.resultOf` reads `commandName` on the stop event for `ActorReport`. A Workspace name such as `life` has no runnable label, so the chip is `None`. `CmdLastResult.formatNamed` then shows the sentence alone.
- **Partial.** `ActorLive.resultOf` shows `ActorFailed` as `CmdLastResult.Error` and takes the chip from `displayLabel`. That arm leaves `event.commandName` unread. A scope refusal on a Workspace Node keeps chip `None` when the stop event carries the tool name.
- **Live rule.** A live git process is `GitRun.callInFlight` for that repository directory, or `GitLock.osGitProcessLive`. `GitLock.runClearGitLock` returns `Git process is live. Lock left in place.` when the OS scan finds a git process, before `GitRun.withCallGate`. Otherwise that gate holds `GitRun.callInFlight` and `GitLock.clearIdle`.
- **Clear and status.** An idle lock becomes `ActorReport "Cleared stale git lock: index.lock."` and one `GIT-LOCK` line `cleared stale lock index.lock`. `GitLock.runGitStatus` returns `ActorReport` of the lock list and `Git process: none.` or `Git process: live.` and deletes nothing. No `.git` directory returns `ActorReport "Git repository: none."`.
- **Tree.** `GitLock.admitPath` returns `Path is outside the Workspace tree.` when the final directory lands outside the data directory. `GitLock.deleteLocks` leaves every lock when `GitLock.stays` is false for any lock. For `Graph.rootId`, `GitLock.repoDirOf` uses `DocumentPersistPath.repositoryRoot` and `GitLock.enumerateLocks` walks that directory's `.git`.
- **List.** `AdminRegistry.tools` lists `GitLock.gitStatusTool`, then `GitLock.clearGitLockTool`. `GET /ambit/admin-tools` returns that name and description list through `Auth.IsAuthenticated`. `POST /ambit/admin-tool` is registered through `withAdmittedChanges`.
- **Browser.** The Browser command path stays on [02 — Run an admin tool on the focused Node](../02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md).

## 3. Arch

- No findings. The arch check uses Map section 2. `AdminRegistry.tools` is the registration list. Git status and Clear git lock share `GitLock.workspaceTreeScope`. The source range for the actor place is the Outputs list.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2715` printed `DONE` and `/tmp/ambit-full-suite-20261214-014025.log`. The suite ran at commit `335e822a`.
- **Server.** Passed 844, failed 0, skipped 1. Total 845.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared.** Passed 1971, failed 0, skipped 4. Total 1975.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **List and status.** ``git status names the lock file and no live git process`` calls `AdminRegistry.listRegisteredTools` and `AdminRegistry.apply` for `Git status`. The result is `ActorReport "Git lock: index.lock. Git process: none."`. The lock file stays on disk. The fact encodes an `Ev` whose body is `EventBody.ActorStop` of that result, with `commandName` set to `Git status` on that literal, and reads the same sentence after `EventJson.decode`.
- **Stale clear.** ``clear stale lock deletes the lock and logs that it was cleared as stale`` calls `AdminRegistry.apply` for `Clear git lock` and reads the lock path and `<dataDir>/SYSTEM/errors.log`.
- **In-flight clear.** ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart`, runs Clear git lock, and calls `GitRun.noteCallFinish` in `finally`.
- **Refusal.** ``a refused admin tool run changes nothing`` runs Clear git lock and Git status on the File Node, runs Clear git lock through the outside symlink, and calls `AdminRegistry.actorOrder` for `Missing tool`.
- **Seam.** The four facts observe `AdminRegistry.apply` and `AdminRegistry.actorOrder`. The stored notice from `CoreEventDispatch.actorStop` is a separate seam. A hand-built `Ev` whose `commandName` is already `Git status` satisfies `ActorLive.resultOf` for that literal.
- **Helpers.** `newTempDir` lives in `tests/Server.Tests/TestBackend.fs`. `FileNodeOps.planCreateWorkspace` and `FileNodeOps.planCreateOwnedFile` live in `src/Shared/FileNodeOps.fs`. `Op.apply` lives in `src/Shared/History.fs`. `applyOps`, `lifeWorkspace`, `lifeDir`, `writeLock`, and `logText` live in `tests/Server.Tests/GitLockTests.fs`.

## 5. Miss

- **Partial.** `CoreEventDispatch.actorStop` stores `Notice.ActorStopped` with `commandName` `""`, so `ActorLive.resultOf` shows an `ActorReport` on a Workspace Node with chip `None`. The test belongs on the existing fact ``git status names the lock file and no live git process`` in `tests/Server.Tests/GitLockTests.fs`, against the notice `actorStop` stores.
- **Partial.** `ActorLive.resultOf` shows `ActorFailed` from `displayLabel` and leaves `event.commandName` unread. The same fact can assert a refusal chip once the stop event carries the tool name. A fifth fact stays out of this ticket.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `src/Shared/Gambol.Shared.fsproj` compiles `ServerCapabilities.fs` before `Serialization.fs`, so `AdminToolRequest` has its own guid codec.
- **Fix.** Compile `ServerCapabilities.fs` after `Serialization.fs`, then call `Serialization.encodeNodeId` and `Serialization.decodeNodeId` from `AdminToolRequest`.
- **Decision.** Rejected for this ticket. The private codec matches `Serialization.encodeNodeId` and `Serialization.decodeNodeId`. This ticket closes `src/Shared/Gambol.Shared.fsproj`.

## Fix brief

Read:

- `src/Server/Core/CoreEventDispatch.fs` — `lifecycleEvent`, `actorStop`, `appendLifecycle`
- `src/Server/Core/MailboxHost.fs` — `postActorOrder`
- `src/Server/Core/CoreMailboxLoop.fs` — `replyAffirmedStart`, `logActorStopped` (closed past `scheduleActorOrder`; change this file only when the tool name cannot be read from the stored `Order.StartActor`)
- `src/Shared/ActorLive.fs` — `resultOf`

Change:

- `CoreEventDispatch.actorStop` stores `commandName` as the tool name. The stored `Order.StartActor` for that `actorNodeId` carries `actorName`.
- `ActorLive.resultOf` uses that `commandName` for `ActorFailed` when `displayLabel` is absent, the same rule `ActorReport` already uses.

Test helpers stay the list in Section 4. Extend ``git status names the lock file and no live git process``. Assert the notice `CoreEventDispatch.actorStop` stores, including `commandName`. Leave the fact count at four.
