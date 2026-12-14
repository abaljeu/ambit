# 01 — Register admin tools and run one

Ticket: [[01-register-admin-tools-and-run-one-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `2c41c0f7` on `cursor/git-admin-ticket-0043` is pull request [01: Register admin tools and run one](https://github.com/abaljeu/ambit/pull/732). The range is `origin/staging...HEAD`. The merge base is `778f9285`, the tip of `origin/staging`. The branch already contains that tip, so this review has no merge commit.

The Server registers Git status and Clear git lock. `GET /ambit/admin-tools` returns that list. `POST /ambit/admin-tool` runs the named tool when the tool's scope admits the Node, and returns the tool's report.

Section 2. Spec uses the ticket and Map section 2. Section 3. Arch uses the map. `plan/admin-tools/spec.md` and `plan/admin-tools/arch.md` are absent.

Miss is empty, so the next step is refactor.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The scan printed function sizes only. `GitLock.repoDirOf` is the longest new binding at 26 lines. `GitLock.finalDirectory` is 11 lines, `GitLock.finalFile` is 7 lines, and `GitLock.resolve` is 19 lines. The size scan skips a `let` whose result type contains a comma, so those three were measured by line span. Each binding is within 40 lines. `GitLock.fs` is 318 lines. `Api.fs` is 587 lines. `ServerCapabilities.fs` is 191 lines. `GitRun.fs` is 104 lines.
- **Line length.** [F# source](.agents/rules/fsharp-source.md) says 100 characters or less per line on source code. The scan printed no `LONG` line.
- **Mutable.** The scan's `MUTABLE` check is the `mutable` keyword. That keyword is absent. Process step 2 requires the in-flight count. `GitRun.inFlight` is the dictionary for that count, and `GitRun.withCallGate` is the gate around it. `GitRun.gitCapture` keeps the start flag in an array cell so `GitRun.noteCallFinish` runs from `finally`.
- **Names.** The new public function names are more than one word. `GitLock`, `AdminTool`, `AdminRegistry`, `AdminReport`, `AdminToolInfo`, and `AdminToolRequest` keep `[<RequireQualifiedAccess>]`. `AdminRegistry.tools` is the single-word list, and the module qualifier distinguishes it.
- **Rules.** [Core API](.agents/rules/core-api.md) stays as it is. `Api.postAdminTool` loads the graph with the existing `CoreDoor.graphAtEvent`. The plan diff matches [Refer by name](.agents/rules/refer-by-name.md). The scan printed no bare id and no consecutive blank line, per [Writing markdown](.agents/rules/writing-markdown.md).
- **Judgement.** Duplicated Code, from [Smell baseline](plan/context/SMELLS.md). `AdminToolRequest.encodeNodeId` is `Encode.guid nodeId.Value`. `AdminToolRequest.decodeNodeId` is `Decode.guid |> Decode.map NodeId`. `Serialization.encodeNodeId` and `Serialization.decodeNodeId` are that same pair. Section 6 records the decision.

## 2. Spec

- **Registry.** `AdminRegistry.tools` lists `GitLock.gitStatusTool`, then `GitLock.clearGitLockTool`. The names are `Git status` and `Clear git lock`. The descriptions are `Names each git lock file and whether a git process is live.` and `Removes git lock files when no git process is live.`
- **Dispatch.** `AdminTool.runRegisteredTool` keeps the first ordinal name match. An unknown name returns `{ ok = false; detail = "Admin tool: none." }`. A scope `Error` returns `{ ok = false; detail = detail }`. `runTool` runs from the `Ok` branch.
- **Workspace kind.** `GitLock.resolve` admits a Node whose kind is Workspace. Any other kind returns `This tool runs on a Workspace Node.` ``a refused admin tool run changes nothing`` runs Clear git lock and Git status on the File Node `note.txt` and keeps `life/.git/index.lock`.
- **Workspace tree.** `GitLock.admitPath` returns `Path is outside the Workspace tree.` when `Directory.ResolveLinkTarget` (`returnFinalTarget = true`) lands outside the data directory. The same fact points the Workspace directory at a directory outside the data directory and keeps that outside `index.lock`.
- **Lock path.** `GitLock.toLockFile` returns `Path is outside the Workspace tree.` when `File.ResolveLinkTarget` lands outside the final `.git` directory. `GitLock.deleteLocks` leaves every lock in place when `GitLock.stays` is false for any lock.
- **ROOT scan.** For `Graph.rootId`, `GitLock.repoDirOf` uses `DocumentPersistPath.repositoryRoot`. `GitLock.enumerateLocks` walks that directory's `.git` only.
- **Live rule.** Process step 5 and Map section 2 name both sources. A live git process is `GitRun.callInFlight` for that repository directory, or `GitLock.osGitProcessLive`. `GitLock.isLive` is that disjunction, and `GitLock.runGitStatus` uses it.
- **OS process.** `GitLock.osGitProcessLive` reads `/proc` when that directory exists. It keeps a process whose `comm` is `git` and whose cwd is the repository directory or is under that directory's `.git`. A host without `/proc` contributes no OS process. A cwd in another Workspace directory, outside `.git`, stays outside `GitLock.cwdMatches`.
- **OS probe.** On this host, `/usr/bin/git hash-object --stdin` stayed open in a temp repository. `File.ReadAllText` of `/proc/<pid>/comm` was `git`. `Directory.ResolveLinkTarget` of `/proc/<pid>/cwd` was that repository. A `/proc` scan with those two calls printed `FOUND=True`.
- **Clear when live.** `GitLock.runClearGitLock` returns `Git process is live. Lock left in place.` when `osGitProcessLive` is true. Otherwise `GitRun.withCallGate` reads `GitRun.callInFlight` and runs `GitLock.clearIdle` inside that same call. ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart` on the `life` directory, keeps `index.lock`, and sees that sentence.
- **Clear when idle.** ``clear stale lock deletes the lock and logs that it was cleared as stale`` sees the file gone, `ok` true, detail `Cleared stale git lock: index.lock.`, and one `GIT-LOCK` line `cleared stale lock index.lock`.
- **Git status.** `GitLock.runGitStatus` returns `Git lock: index.lock. Git process: none.` when the count is 0 and the OS scan finds no git process. The lock file stays in place. The detail uses `Git process: live.` when `GitLock.isLive` is true, and `none` when the lock list is empty.
- **No repository.** When the admitted directory has no `.git` directory, both handlers return `{ ok = true; detail = "Git repository: none." }`.
- **HTTP.** `Api.getAdminTools` returns the JSON list and leaves the graph unloaded. `Api.postAdminTool` decodes `AdminToolRequest`, loads the graph, and returns the JSON report. `Api.adminRequestFailed` returns `{ ok = false; detail = "Admin tool request failed." }` through `Api.jsonResult`, which is `Results.Content` and HTTP 200. `RouteRegistration.registerSaveRoutes` maps `GET /ambit/admin-tools` through `Auth.IsAuthenticated` and `POST /ambit/admin-tool` through `withAdmittedChanges`.
- **Later tool.** A new admin tool adds one module under `src/Server/`, one entry in `AdminRegistry.tools`, and one Compile line in `src/Server/Gambol.Server.fsproj` before `AdminRegistry.fs`. `Api.postAdminTool`, the two routes, `AdminToolRequest`, and `AdminReport` stay. This ticket's two handlers share `GitLock.fs` because process steps 4 and 5 place both handlers in that module.

## 3. Arch

- No findings. The arch check uses [Admin tools](plan/admin-tools/map.md). Git status and Clear git lock share `GitLock.workspaceTreeScope`. `AdminRegistry.tools` is the registration list. The Browser command path stays on [02 — Run an admin tool on the focused Node](plan/admin-tools/issues/02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md). The source range is the Outputs list.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2712` printed `DONE` and `/tmp/ambit-full-suite-20261214-002120.log`. The suite ran at commit `2c41c0f7`.
- **Server.** Passed 844, failed 0, skipped 1. Total 845.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared.** Passed 1971, failed 0, skipped 4. Total 1975.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **List and status.** ``git status names the lock file and no live git process`` calls `AdminRegistry.listRegisteredTools` and `AdminRegistry.runRegisteredTool` for `Git status`. `ok` is true. The detail is `Git lock: index.lock. Git process: none.` The lock file stays on disk.
- **Stale clear.** ``clear stale lock deletes the lock and logs that it was cleared as stale`` calls `AdminRegistry.runRegisteredTool` for `Clear git lock` and reads the lock path and `<dataDir>/SYSTEM/errors.log`.
- **In-flight clear.** ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart`, runs Clear git lock, and calls `GitRun.noteCallFinish` in `finally`.
- **Refusal.** ``a refused admin tool run changes nothing`` runs Clear git lock and Git status on the File Node, runs Clear git lock through the outside symlink, and runs `Missing tool`.
- **Helpers.** `newTempDir` lives in `tests/Server.Tests/TestBackend.fs`. `FileNodeOps.planCreateWorkspace` and `FileNodeOps.planCreateOwnedFile` live in `src/Shared/FileNodeOps.fs`. `Op.apply` lives in `src/Shared/History.fs`. `applyOps`, `lifeWorkspace`, `writeLock`, `context`, and `logText` live in `tests/Server.Tests/GitLockTests.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `src/Shared/Gambol.Shared.fsproj` compiles `ServerCapabilities.fs` before `Serialization.fs`, so `AdminToolRequest` has its own guid codec.
- **Fix.** Compile `ServerCapabilities.fs` after `Serialization.fs`, then call `Serialization.encodeNodeId` and `Serialization.decodeNodeId` from `AdminToolRequest`.
- **Decision.** Rejected for this ticket. The private codec matches `Serialization.encodeNodeId` and `Serialization.decodeNodeId`. This ticket closes `src/Shared/Gambol.Shared.fsproj`.
