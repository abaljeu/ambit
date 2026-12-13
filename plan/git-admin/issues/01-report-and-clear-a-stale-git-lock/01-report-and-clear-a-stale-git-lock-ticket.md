# 01 — Report and clear a stale git lock
**Status**: build
One job: A person focused on a git-backed Workspace runs Git status and sees each git lock file and whether a git process is live. That person runs Clear git lock and Ambit removes the lock only when no git process is live, and writes a log line that the lock was cleared as stale. The job is Alan's ask on 2026-12-13 in [Map section 2](plan/git-admin/map.md).

Type: normal
Blockers: none

## Decisions

1. Alan, 2026-12-13: the palette names are `Git status` and `Clear git lock`. The `CommandId` cases are `GitStatus` and `ClearGitLock`. The names follow `Check graph`: the first word has a capital letter, the rest are lower case, and Git stays the tool name. Keys are none. `keyScope` is `SelectionOrEditing`. `iconId` is `None`.
2. Alan, 2026-12-13: a live git process is a `GitRun` call in flight for that Workspace directory, or, on Linux, an OS process whose name is `git` and whose current directory is that Workspace directory or is under that directory's `.git`. Either fact means live. Clear git lock leaves every lock file when a process is live.
3. Alan, 2026-12-13: Clear git lock runs only on a Workspace Node. The repository is that node's own directory. A named Workspace uses `DocumentPersistPath.workspaceRootFor`. ROOT uses the data directory from `DocumentPersistPath.repositoryRoot`, and the scan stays in that directory's `.git` and does not enter a named Workspace directory under it. The client sends the node id. The server resolves the directory. A Node whose kind is not Workspace, and a path that resolves outside that directory, are refused. The command deletes nothing and writes no stale-lock log line in those cases. Git status uses the same node and the same directory, and reads no other repository.
4. Alan, 2026-12-13: each deleted lock appends one line through `ErrorLog.append` with kind `GIT-LOCK` and detail `cleared stale lock <name>`. `<name>` is the lock path relative to `.git`, such as `index.lock`.
5. Alan, 2026-12-13: code names the state. `GitLock` is the lock state of one Workspace repository. `GitRun.callInFlight` is a git call in flight for that directory. The palette names stay in `CommandEntry`.

## Done

[ ] Git status on a git-backed Workspace shows each `*.lock` file under that Workspace's `.git`, and whether a git process is live.
[ ] Clear git lock deletes those lock files only when no git process is live.
[ ] Each deleted lock writes a log line that says the lock was cleared as stale.
[ ] Clear git lock leaves the lock files when a git process is live, and the result says the process is live.
[ ] A run of Clear git lock on a Node that is not a Workspace, or on a path that resolves outside the Workspace tree, refuses and changes nothing.

## Inputs

### Working

#### Git runner

[x] `GitRun` in `src/Shared/dotnet/GitRun.fs` is the sole entry that starts a `git` process. `gitExec` takes `workDir` and `arguments` and calls `ProcessExec.runCapture`. `gitCapture` takes a `ProcessStartInfo` configure callback and an optional stdin writer.
[ ] `GitSave.runGit` in `src/Server/GitSave.fs` calls `GitRun.gitExec`. `WorkspaceGit` and `GitCheckIgnore` reach git through that same module. `GitCheckIgnore` in `src/Shared/dotnet/GitCheckIgnore.fs` calls `GitRun.gitExec` and `GitRun.gitCapture` and does not call `GitSave.runGit`.
[x] `GitRun` keeps no in-flight count. A call is in flight only while `runCapture` has not returned.
[x] `ProcessExec.runCapture` in `src/Shared/dotnet/ProcessExec.fs` sets `WorkingDirectory` from the configure callback. Ambit's git calls set that directory to the repository root.

#### Workspace directory

[x] `WorkspaceGit.isRepo` in `src/Server/WorkspaceGit.fs` is `Directory.Exists` of `Path.Combine(workspaceRoot, ".git")`. A `.git` file is not a repository for this ticket.
[x] `DocumentPersistPath.workspaceRootFor` in `src/Server/DocumentPersistPath.fs` resolves `DocumentPartition.artifactDirectoryRelative` under the data directory. `resolveUnderDataDir` returns `Error` when a segment is `..` or `Path.GetFullPath` escapes the data directory.
[ ] `Path.GetFullPath` leaves a directory symlink under the data directory. `Directory.ResolveLinkTarget(path, returnFinalTarget = true)` returns the final target. A symlink `life` whose target is outside the data directory stays inside the prefix from `GetFullPath` and is outside from `ResolveLinkTarget`. The code has no `Directory.ResolveLinkTarget` call.
[x] `DocumentPartition.artifactDirectoryRelative` returns `None` for `Graph.rootId`, and `Some (name + "/")` for a named Workspace. `workspaceRootFor` therefore returns `None` for ROOT.
[x] `DocumentPersistPath.repositoryRoot` returns `dataDirBase dataDir` when the enclosing Workspace is `Graph.rootId`. For any other node it returns `workspaceRootFor`.
[x] `GraphBuild` creates ROOT with `kind = Special Workspace`. A named Workspace Node also has kind `Special Workspace`. The Workspaces Node has kind `Special Workspaces`.
[x] `GraphQuery.enclosingWorkspace` walks the owner chain to a node of kind `Special Workspace`, including ROOT.

#### Lock files and the log

[ ] A git lock file is a file under that repository's `.git` directory whose name ends with `.lock`. `index.lock` is the file that blocked Save. The same set includes `HEAD.lock`, `config.lock`, `packed-refs.lock`, and `refs/**/*.lock`. The code has no `*.lock` scan under `.git` before `GitLock.fs`.
[x] `ErrorLog.append` in `src/Server/ErrorLog.fs` has signature `(dataDir: string) -> (kind: string) -> (detail: string) -> unit`. `logPath` is `<dataDir>/SYSTEM/errors.log`. The line shape is `timestamp kind detail`.

#### Commands

[x] `CommandId` and `allCommands` live in `src/Shared/CommandEntry.fs`. The last row is `About`, with `name = "About"`, `keys = []`, `keyScope = SelectionOrEditing`, and `iconId = None`.
[x] ``allCommands has unique ids for every CommandId case`` in `tests/Shared.Tests/CommandEntryTests.fs` requires one `allCommands` row per union case.
[x] `commandRegistry` in `src/Client/Commands.fs` ends with `cmd About (keyAlways aboutOp)`. `cmd` copies `displayName` from `allCommands`.
[x] `ViewModel.tryFocusedNodeId` in `src/Shared/ViewModelSelection.fs` returns the focused `NodeId` when the selection still points at a child. `ViewModel` re-exports it.
[x] `Controller.withDiagnostic` in `src/Client/Controller.fs` keeps a `lastCmdResult` the op already set, and sets `CmdLastResult.Ok` when the op leaves `lastCmdResult` unchanged. `CmdLastResult.Detail` and `CmdLastResult.Error` are the result cases the palette shows.
[x] `Effect` in `src/Shared/ViewModelSync.fs` is the client effect list. `runEffect` inside `createRuntime` in `src/Client/App.fs` is the match on that list. It posts with `postJson` and `jsonMutatingPostHeaders`, and applies a model change with `dispatch (ApplyOp ...)`.

#### Route

[ ] `POST /ambit/file-status` and `GET /ambit/workspace-remotes` are registered in `src/Server/RouteRegistration.fs`. `withAdmittedChanges` requires a browser cookie and passes a `CoreChangesDoor`. `registerSaveRoutes` in `RouteRegistration.fs` registers `POST /ambit/file-status` with `Auth.IsAuthenticated` only and does not use `withAdmittedChanges`.
[x] `Api.getWorkspaceRemotes` in `src/Server/Api.fs` loads the graph with `CoreDoor.graphAtEvent`.
[x] `Serialization.encodeNodeId` and `Serialization.decodeNodeId` in `src/Shared/Serialization.fs` encode a `NodeId` as a guid.
[x] `ServerCapabilities` in `src/Shared/ServerCapabilities.fs` stays `{ canGitSave: bool; canFileStatus: bool }`. `GitSaveResponse` in that file is the existing command response record the client decodes.

### Reference

[x] [Ticket rules](plan/context/ticket-rules.md) are the rules for this file.
[x] [About](doc/user/reference/commands/about.md) is the palette-only command page this ticket's page follows.
[x] [Commands](doc/user/reference/commands.md) is the command index.

## Do not load

[ ] Closed: `GitSave.commitAll`, `WorkspaceGit` push and pull, and `DailyGitSave`. Those calls stay as they are. The in-flight count wraps `GitRun` under them.
[ ] Closed: `src/Shared/dotnet/DesktopGit.fs` and a Desktop process list.
[ ] Closed: the command dock. Both commands have `iconId = None`.
[ ] Closed: a client filesystem path. The request body is the node id and a clear flag.
[ ] Closed: `GLOSSARY.md`, and a separate spec file. The job is Alan's ask.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Expand `GitRun` in `src/Shared/dotnet/GitRun.fs`. Add `noteCallStart`, `noteCallFinish`, and `callInFlight`. `gitExec` and `gitCapture` call `noteCallStart` with the repository directory before `ProcessExec.runCapture`, and `noteCallFinish` when that call returns, including on error. `gitCapture` uses `ProcessStartInfo.WorkingDirectory` after the configure callback. `callInFlight` is true when the count for that full path is greater than 0. One gate covers the count. The git process runs outside the gate.
3. [ ] Expand `src/Server/GitLock.fs` with `GitLock.answer`. Arguments are `dataDir`, `graph`, `nodeId`, and `clear`. The node kind must be `Special Workspace`. Otherwise the result is `ok = false`, `cleared = false`, detail `Clear git lock runs on a Workspace Node.` when `clear` is true, and detail `Git status runs on a Workspace Node.` when `clear` is false. No file is deleted.
4. [ ] Expand `GitLock.answer` with the directory rule. A named Workspace takes `artifactDirectoryRelative`, then `resolveUnderDataDir`. ROOT uses `repositoryRoot`. A relative path that is missing, or a directory that stays inside the data directory and has no `.git`, returns detail `Git repository: none.`, `cleared = false`, and deletes nothing. `resolveUnderDataDir` returning `Error`, or `Directory.ResolveLinkTarget` (`returnFinalTarget = true`) landing outside the data directory, returns `ok = false`, `cleared = false`, detail `Path is outside the Workspace tree.` No file is deleted.
5. [ ] Expand `GitLock.answer` with the lock list. Lock names are the `*.lock` files under that `.git` directory, relative to `.git`, in ordinal order. Each lock's final path, through `File.ResolveLinkTarget` when the file is a link and `Path.GetFullPath` otherwise, must stay under the final path of `<workspace>/.git`. Any lock outside that directory makes `answer` return `Path is outside the Workspace tree.` and delete nothing.
6. [ ] Expand `GitLock.answer` with the live check and the clear. Live means `GitRun.callInFlight` for that workspace directory, or `GitLock.osGitProcessLive`. `osGitProcessLive` reads `/proc` when that directory exists: a process whose `comm` is `git` and whose `cwd` is the workspace directory or is under that directory's `.git`. A host without `/proc` contributes no OS process. The count read and the delete share `GitRun`'s gate. `clear = false` deletes nothing and appends no line. Its detail is `Git lock: <names>. Git process: live.` or `Git lock: <names>. Git process: none.` No locks uses `none` for the names. `clear = true` and live deletes nothing, appends no line, sets `cleared = false`, and sets detail `Git process is live. Lock left in place.` `clear = true`, not live, and locks exist: delete each lock, set `cleared = true`, set detail `Cleared stale git lock: <names>.`, and append one `GIT-LOCK` line per file. `clear = true` and no locks sets detail `Git lock: none.` and appends no line.
7. [ ] Change `src/Server/Gambol.Server.fsproj`. Compile `GitLock.fs` immediately after `ErrorLog.fs`.
8. [ ] Expand `src/Shared/ServerCapabilities.fs` with `GitLockRequest` `{ nodeId: NodeId; clear: bool }` and `GitLockResponse` `{ ok: bool; detail: string; cleared: bool }`, plus encode and decode. `encodeNodeId` and `decodeNodeId` carry `nodeId`. `ServerCapabilities` stays as it is.
9. [ ] Expand `CommandId` and `allCommands` in `src/Shared/CommandEntry.fs`. Append `GitStatus` and `ClearGitLock` after `About`. Names are `Git status` and `Clear git lock`. `keys = []`. `keyScope = SelectionOrEditing`. `iconId = None`.
10. [ ] Expand `Effect` in `src/Shared/ViewModelSync.fs` with `RequestGitLock of nodeId: NodeId * clear: bool`.
11. [ ] Expand `commandRegistry` in `src/Client/Commands.fs` with `cmd GitStatus` and `cmd ClearGitLock`. Each op reads `tryFocusedNodeId`. No selection sets `CmdLastResult.Error` to `Git status runs on a Workspace Node.` or `Clear git lock runs on a Workspace Node.` and returns no effect. A selection returns `RequestGitLock` with that node id and `clear` false for Git status, true for Clear git lock.
12. [ ] Expand `runEffect` inside `createRuntime` in `src/Client/App.fs`. `RequestGitLock` posts JSON to `"/" + currentFile + "/git-lock"` with `postJson` and `jsonMutatingPostHeaders`. The body is the encoded `GitLockRequest`. A decoded response with `ok = true` sets `CmdLastResult.Detail` to `detail`. `ok = false`, an HTTP error, or a failed post sets `CmdLastResult.Error` to `detail` or `Git lock request failed.`
13. [ ] Expand `Api.postGitLock` in `src/Server/Api.fs`. Decode the body, load the graph with `CoreDoor.graphAtEvent`, and return the JSON of `GitLock.answer`. A decode error or a graph error returns a response with `ok = false` and deletes nothing.
14. [ ] Expand `registerSaveRoutes` in `src/Server/RouteRegistration.fs` with `POST /ambit/git-lock`. The route uses `withAdmittedChanges` and calls `Api.postGitLock`.
15. [ ] Add `doc/user/reference/commands/git.md` in the shape of the About page, with sections Git status and Clear git lock, and link it from the Commands index.
16. [ ] Add `tests/Server.Tests/GitLockTests.fs` and compile it from `tests/Server.Tests/Gambol.Server.Tests.fsproj`. The four facts call `GitLock.answer` on a temp data directory.

## Outputs

[ ] `src/Shared/dotnet/GitRun.fs`
[ ] `src/Server/GitLock.fs`
[ ] `src/Server/Gambol.Server.fsproj`
[ ] `src/Shared/ServerCapabilities.fs`
[ ] `src/Shared/CommandEntry.fs`
[ ] `src/Shared/ViewModelSync.fs`
[ ] `src/Client/Commands.fs`
[ ] `src/Client/App.fs`
[ ] `src/Server/Api.fs`
[ ] `src/Server/RouteRegistration.fs`
[ ] `doc/user/reference/commands/git.md`
[ ] `doc/user/reference/commands.md`
[ ] `tests/Server.Tests/GitLockTests.fs` — ``git status names the lock file and no live git process``
[ ] ``git status names the lock file and no live git process`` observes `GitLock.answer` with `clear = false` for `detail` and `cleared`, and observes `.git/index.lock` on disk.
[ ] ``git status names the lock file and no live git process`` builds a named Workspace `life` with `.git/index.lock` and asserts the status detail is `Git lock: index.lock. Git process: none.` and `cleared = false`. The lock file remains.
[ ] `tests/Server.Tests/GitLockTests.fs` — ``clear stale lock deletes the lock and logs that it was cleared as stale``
[ ] ``clear stale lock deletes the lock and logs that it was cleared as stale`` observes `GitLock.answer` with `clear = true`, the lock file on disk, and `<dataDir>/SYSTEM/errors.log`.
[ ] ``clear stale lock deletes the lock and logs that it was cleared as stale`` clears that lock, asserts the file is gone, asserts the detail is `Cleared stale git lock: index.lock.`, and asserts `<dataDir>/SYSTEM/errors.log` contains `GIT-LOCK` and `cleared stale lock index.lock`.
[ ] `tests/Server.Tests/GitLockTests.fs` — ``clear lock leaves the file when a git call is in flight``
[ ] ``clear lock leaves the file when a git call is in flight`` observes `GitLock.answer` with `clear = true`, `.git/index.lock` on disk, and `<dataDir>/SYSTEM/errors.log`.
[ ] ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart` on the `life` directory, clears, asserts the lock file remains, asserts the detail is `Git process is live. Lock left in place.`, asserts the log has no `cleared stale lock` line, then calls `GitRun.noteCallFinish`.
[ ] `tests/Server.Tests/GitLockTests.fs` — ``clear lock on a non-workspace node or an outside path changes nothing``
[ ] ``clear lock on a non-workspace node or an outside path changes nothing`` observes `GitLock.answer` with `clear = true` for `detail` and unchanged lock files on disk.
[ ] ``clear lock on a non-workspace node or an outside path changes nothing`` clears a File node and asserts the enclosing Workspace lock remains and the detail is `Clear git lock runs on a Workspace Node.` It also makes the Workspace directory a symlink to a directory outside the data directory that holds `.git/index.lock`, clears, asserts that outside lock remains, and asserts the detail is `Path is outside the Workspace tree.`
[ ] `tests/Server.Tests/Gambol.Server.Tests.fsproj`
[ ] `tests/Shared.Tests/CommandEntryTests.fs` — ``allCommands has unique ids for every CommandId case``
[ ] ``allCommands has unique ids for every CommandId case`` reflects `CommandId` union cases and asserts `allCommands` has the same count, distinct `id` values, and the same case set as the union. This ticket leaves that fact as it is.

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when Clear git lock would delete a file for a Node whose kind is not Workspace.
[ ] Stop when Clear git lock would delete a file whose path resolves outside the Workspace directory.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``git status names the lock file and no live git process``
  - `tests/Server.Tests`: ``clear stale lock deletes the lock and logs that it was cleared as stale``
  - `tests/Server.Tests`: ``clear lock leaves the file when a git call is in flight``
  - `tests/Server.Tests`: ``clear lock on a non-workspace node or an outside path changes nothing``
  - `tests/Shared.Tests`: ``allCommands has unique ids for every CommandId case``
[ ] All executed tests pass.
[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
