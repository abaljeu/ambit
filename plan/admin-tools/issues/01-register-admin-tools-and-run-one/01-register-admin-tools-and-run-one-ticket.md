# 01 — Register admin tools and run one

**Status**: refactor

One job: The Server registers admin tools, runs the named tool on a Node when that tool's scope admits the Node, and returns the tool's report. The job is the model in [Map section 2](plan/admin-tools/map.md).

Type: coding

Blockers: none

## Inputs

### Working

#### Git runner

[x] `GitRun` in `src/Shared/dotnet/GitRun.fs` starts a `git` process. `gitExec` takes `workDir` and `arguments` and calls `ProcessExec.runCapture`. `gitCapture` takes a `ProcessStartInfo` configure callback and an optional stdin writer.
[x] `GitSave.runGit` in `src/Server/GitSave.fs` calls `GitRun.gitExec`. `GitCheckIgnore` in `src/Shared/dotnet/GitCheckIgnore.fs` calls `GitRun.gitExec` and `GitRun.gitCapture`. `WorkspaceGit.gitMove` calls `GitSave.runGit`.
[x] `GitRun` keeps no in-flight count. A call is in flight only while `runCapture` has not returned.
[x] `ProcessExec.runCapture` in `src/Shared/dotnet/ProcessExec.fs` waits for the process. `ProcessExec.withWorkingDirectory` sets `WorkingDirectory`.
[x] `DesktopGit.isAvailable` calls `GitRun.isAvailable`, which calls `gitExec` on the temp directory. The in-flight count is per directory, so that call leaves a Workspace directory's count unchanged.

#### Workspace directory

[x] `WorkspaceGit.isRepo` in `src/Server/WorkspaceGit.fs` is `Directory.Exists` of `Path.Combine(workspaceRoot, ".git")`. A `.git` file is not a repository for this ticket.
[x] `DocumentPersistPath.resolveUnderDataDir` in `src/Server/DocumentPersistPath.fs` returns `Error` when a segment is `..` or `Path.GetFullPath` escapes the data directory.
[x] `DocumentPersistPath.workspaceRootFor` uses `GraphQuery.enclosingWorkspace`, then `DocumentPartition.artifactDirectoryRelative`, then `resolveUnderDataDir`.
[x] `DocumentPartition.artifactDirectoryRelative` in `src/Shared/DocumentPartition.fs` returns `None` for `Graph.rootId`, and `Some (name + "/")` for a named Workspace Node.
[x] `DocumentPersistPath.repositoryRoot` returns the data directory when the enclosing Workspace is `Graph.rootId`. For any other Node it returns `workspaceRootFor`.
[x] `GraphBuild` creates ROOT with `kind = Special Workspace`.
[x] `GraphQuery.enclosingWorkspace` in `src/Shared/GraphQuery.fs` returns the Workspace Node on the owner chain, including ROOT. The Workspaces Node has kind `Special Workspaces`.
[x] The code has no `Directory.ResolveLinkTarget` call and no `File.ResolveLinkTarget` call.

#### Lock files and the log

[x] `ErrorLog.append` in `src/Server/ErrorLog.fs` has signature `(dataDir: string) -> (kind: string) -> (detail: string) -> unit`.
[x] `ErrorLog.logPath` is `<system dir>/errors.log`. The line shape is timestamp, kind, detail.
[x] A git lock file for this ticket is a file under that repository's `.git` directory whose name ends with `.lock`. The code has no such scan today.

#### Route and wire

[x] `registerSaveRoutes` in `src/Server/RouteRegistration.fs` registers `GET /ambit/capabilities` and `POST /ambit/file-status`.
[x] `withAdmittedChanges` requires an admitted caller and passes a `CoreChangesDoor`.
[x] `Api.getWorkspaceRemotes` in `src/Server/Api.fs` loads the graph with `CoreDoor.graphAtEvent`. `Api.getCapabilities` returns `ServerCapabilities` and does not load the graph.
[x] `Serialization.encodeNodeId` and `Serialization.decodeNodeId` in `src/Shared/Serialization.fs` encode a `NodeId` as a guid.
[x] `ServerCapabilities` in `src/Shared/ServerCapabilities.fs` is `{ canGitSave: bool; canFileStatus: bool }`.
[x] `src/Server/Gambol.Server.fsproj` lists `ErrorLog.fs` before `Api.fs` and `RouteRegistration.fs`. Compile order is explicit.
[x] `ServerRunRegistry` in `src/Server/ServerRunRegistry.fs` stores process stop handles.

### Reference

[x] [Ticket rules](plan/context/ticket-rules.md) are the rules for this file.
[x] [Size limit](plan/context/size-limit.md) is 8 source files and 4 tests.
[x] Map section 2 is `plan/admin-tools/map.md`.

## Do not load

[ ] Closed: `GitSave.commitAll`, Workspace push and pull, and `DailyGitSave`. The in-flight count wraps `GitRun` under them.
[ ] Closed: `src/Shared/dotnet/DesktopGit.fs` beyond the temp-directory count note above.
[ ] Closed: `src/Server/ServerRunRegistry.fs`. That registry stores process stop handles.
[ ] Closed: the Browser. [02 — Run an admin tool on the focused Node](plan/admin-tools/issues/02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md) adds the command path.
[ ] Closed: `src/Shared/Gambol.Shared.fsproj` and `src/Shared/dotnet/Gambol.Shared.DotNet.fsproj`. This ticket edits files those projects already compile.
[ ] Closed: `GLOSSARY.md`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Expand `GitRun` in `src/Shared/dotnet/GitRun.fs`. Add `noteCallStart`, `noteCallFinish`, and `callInFlight`. `gitExec` and `gitCapture` call `noteCallStart` with the repository directory's full path before `ProcessExec.runCapture`, and `noteCallFinish` in a `finally`, including on error. `gitCapture` reads `ProcessStartInfo.WorkingDirectory` after the configure callback. `callInFlight` is true when the count for that full path is greater than 0. One gate covers the count. The git process runs outside the gate. The gate matches the lock object in `ErrorLog`.
3. [x] Add `src/Server/AdminTool.fs` as `[<RequireQualifiedAccess>]`. The state names are `AdminReport` `{ ok: bool; detail: string }`, `AdminToolInfo` `{ name: string; description: string }`, `AdminToolContext` `{ dataDir: string; graph: Graph; nodeId: NodeId }`, `AdminToolScope` `{ admitNode: AdminToolContext -> Result<unit, string> }`, and `AdminTool` `{ name: string; description: string; scope: AdminToolScope; runTool: AdminToolContext -> AdminReport }`. `runRegisteredTool` takes the tool list, the context, and the tool name. It keeps the first tool whose name equals the request, ordinal. No match returns `{ ok = false; detail = "Admin tool: none." }`. A scope `Error` returns `{ ok = false; detail = error }` and does not call `runTool`. An admitted tool returns `runTool context`. `listToolInfo` maps the list to `AdminToolInfo` in the same order.
4. [x] Add `src/Server/GitLock.fs` as `[<RequireQualifiedAccess>]`. `workspaceTreeScope` is the scope Map section 2 records for both tools. Kind must be `Special Workspace`. Any other kind returns `Error "This tool runs on a Workspace Node."`. A named Workspace takes `artifactDirectoryRelative`, then `resolveUnderDataDir`. ROOT uses `repositoryRoot`. `resolveUnderDataDir` returning `Error`, or `Directory.ResolveLinkTarget` (`returnFinalTarget = true`) landing outside the data directory, returns `Error "Path is outside the Workspace tree."`. A null link target uses `Path.GetFullPath`. A missing directory, or a directory inside the data directory with no `.git`, is admitted. Lock names are the `*.lock` files under that `.git`, relative to `.git`, ordinal. ROOT's walk stays in that data directory's `.git` and does not open a named Workspace directory. Each lock's final path, through `File.ResolveLinkTarget` when the file is a link and `Path.GetFullPath` otherwise, must stay under the final path of `<repository>/.git`. Any lock outside that directory makes `admitNode` return `Error "Path is outside the Workspace tree."`.
5. [x] Expand `GitLock` with the two handlers. Both use `workspaceTreeScope`. Live means `GitRun.callInFlight` for that repository directory, or `osGitProcessLive`, per the live rule in Map section 2. `osGitProcessLive` reads `/proc` when that directory exists: a process whose `comm` is `git` and whose `cwd` is the repository directory or is under that directory's `.git`. A host without `/proc` contributes no OS process. The count read and the delete share `GitRun`'s gate. When the admitted directory has no `.git`, both handlers return `{ ok = true; detail = "Git repository: none." }` and delete nothing. Git status otherwise deletes nothing and appends no line. Its detail is `Git lock: <names>. Git process: live.` or `Git lock: <names>. Git process: none.` Empty names use `none`. `ok` is true. Clear git lock, when live, deletes nothing and appends no line. Its detail is the sentence in ``clear lock leaves the file when a git call is in flight``. Clear git lock, when not live and locks exist, deletes each lock whose final path stays under `.git`, sets `ok = true`, uses the cleared sentence in ``clear stale lock deletes the lock and logs that it was cleared as stale``, and appends one `ErrorLog` line per file with kind `GIT-LOCK` and detail `cleared stale lock <name>`. `<name>` is the lock path relative to `.git`. Clear git lock with no locks sets detail `Git lock: none.` and appends no line. A handler deletes nothing when a lock's final path is outside `.git`.
6. [x] Add `src/Server/AdminRegistry.fs` as `[<RequireQualifiedAccess>]`. `tools` lists Git status, then Clear git lock. The names are the names in Map section 2. Descriptions are `Names each git lock file and whether a git process is live.` and `Removes git lock files when no git process is live.` `listRegisteredTools` calls `AdminTool.listToolInfo`. `runRegisteredTool` calls `AdminTool.runRegisteredTool` with `tools`.
7. [x] Change `src/Server/Gambol.Server.fsproj`. Compile `AdminTool.fs`, then `GitLock.fs`, then `AdminRegistry.fs`, immediately after `ErrorLog.fs`.
8. [x] Expand `src/Shared/ServerCapabilities.fs` with `AdminToolRequest` `{ toolName: string; nodeId: NodeId }`, plus encode and decode for `AdminToolRequest`, `AdminReport`, and `AdminToolInfo`. The list codec is a JSON array. JSON fields are `toolName`, `nodeId`, `ok`, `detail`, `name`, and `description`. `encodeNodeId` and `decodeNodeId` carry `nodeId`. `ServerCapabilities` stays as it is.
9. [x] Expand `Api.getAdminTools` and `Api.postAdminTool` in `src/Server/Api.fs`. `getAdminTools` returns the JSON of `AdminRegistry.listRegisteredTools` and does not load the graph. `postAdminTool` decodes the body, loads the graph with `CoreDoor.graphAtEvent`, and returns the JSON of `AdminRegistry.runRegisteredTool`. A decode error or a graph error returns HTTP 200 with `{ ok = false; detail = "Admin tool request failed." }` and deletes nothing.
10. [x] Expand `registerSaveRoutes` in `src/Server/RouteRegistration.fs`. `GET /ambit/admin-tools` uses `Auth.IsAuthenticated`, the same check as `GET /ambit/capabilities`, and calls `Api.getAdminTools`. `POST /ambit/admin-tool` uses `withAdmittedChanges` and calls `Api.postAdminTool`.
11. [x] Add `tests/Server.Tests/GitLockTests.fs` and compile it from `tests/Server.Tests/Gambol.Server.Tests.fsproj`. The four facts call `AdminRegistry.runRegisteredTool` on a temp data directory. The list fact calls `AdminRegistry.listRegisteredTools`.

## Outputs

### Source

[x] `src/Shared/dotnet/GitRun.fs`
[x] `src/Server/AdminTool.fs`
[x] `src/Server/GitLock.fs`
[x] `src/Server/AdminRegistry.fs`
[x] `src/Server/Gambol.Server.fsproj`
[x] `src/Shared/ServerCapabilities.fs`
[x] `src/Server/Api.fs`
[x] `src/Server/RouteRegistration.fs`

### Tests

[x] `tests/Server.Tests/GitLockTests.fs` — ``git status names the lock file and no live git process``
[x] ``git status names the lock file and no live git process`` observes `AdminRegistry.listRegisteredTools` and `AdminRegistry.runRegisteredTool` for tool name `Git status`. `ok` is true. The lock file stays on disk.
[x] ``git status names the lock file and no live git process`` builds a named Workspace `life` with `.git/index.lock`. The list names are `Git status`, then `Clear git lock`. The descriptions are `Names each git lock file and whether a git process is live.` and `Removes git lock files when no git process is live.` The status detail is `Git lock: index.lock. Git process: none.`
[x] `tests/Server.Tests/GitLockTests.fs` — ``clear stale lock deletes the lock and logs that it was cleared as stale``
[x] ``clear stale lock deletes the lock and logs that it was cleared as stale`` observes `AdminRegistry.runRegisteredTool` for `Clear git lock`, the lock file on disk, and `<dataDir>/SYSTEM/errors.log`.
[x] ``clear stale lock deletes the lock and logs that it was cleared as stale`` asserts the file is gone, `ok` is true, the detail is `Cleared stale git lock: index.lock.`, and the log contains `GIT-LOCK` and `cleared stale lock index.lock`.
[x] `tests/Server.Tests/GitLockTests.fs` — ``clear lock leaves the file when a git call is in flight``
[x] ``clear lock leaves the file when a git call is in flight`` observes `AdminRegistry.runRegisteredTool` for `Clear git lock`, `.git/index.lock` on disk, and `<dataDir>/SYSTEM/errors.log`.
[x] ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart` on the `life` directory, runs Clear git lock, asserts the lock file remains, asserts `ok` is true, asserts the detail is `Git process is live. Lock left in place.`, asserts the log has no `cleared stale lock` line, then calls `GitRun.noteCallFinish`.
[x] `tests/Server.Tests/GitLockTests.fs` — ``a refused admin tool run changes nothing``
[x] ``a refused admin tool run changes nothing`` observes `AdminRegistry.runRegisteredTool` and the lock file on disk.
[x] ``a refused admin tool run changes nothing`` runs Clear git lock on a File Node and asserts the Workspace lock remains, `ok` is false, and the detail is `This tool runs on a Workspace Node.` It runs Git status on that File Node and asserts the same detail. It makes the Workspace directory a symlink to a directory outside the data directory that holds `.git/index.lock`, runs Clear git lock, asserts that outside lock remains, and asserts the detail is `Path is outside the Workspace tree.` It runs tool name `Missing tool` and asserts the lock remains, `ok` is false, and the detail is `Admin tool: none.`
[x] `tests/Server.Tests/Gambol.Server.Tests.fsproj`

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when a scope refusal calls the handler.
[ ] Stop when Clear git lock would delete a file for a Node whose kind is not Workspace.
[ ] Stop when Clear git lock would delete a file whose path resolves outside the Workspace directory.
[ ] Stop when a fifth test would be added, or a source file beyond the Outputs list would change.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``git status names the lock file and no live git process``
  - `tests/Server.Tests`: ``clear stale lock deletes the lock and logs that it was cleared as stale``
  - `tests/Server.Tests`: ``clear lock leaves the file when a git call is in flight``
  - `tests/Server.Tests`: ``a refused admin tool run changes nothing``
[x] All executed tests pass.
[x] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
