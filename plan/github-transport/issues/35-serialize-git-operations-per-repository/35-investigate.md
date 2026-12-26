# 35 — Serialize git operations per repository

## Verdict

Two Ambit git commands on the same repository can run at the same time. Git then fails with `.git/index.lock`. The lock belongs at both the per-repository `GitRun` level and the multi-step sequence level.

## Cause

`GitRun.gitExec` and `GitRun.gitCapture` start a `git` process with no repository lock. `GitSave.commitAll` runs `git add -A` and then `git commit` as two separate processes. Other callers start further `git` processes on the same work tree from HTTP threads, actor threads, the persist thread, and the daily-save task.

Git writes `.git/index.lock` for commands that update the index, including `add`, `commit`, `mv`, `merge`, `checkout`, `rm`, and `status`. A second command that needs that file exits 128 with `Unable to create '.../.git/index.lock': File exists`. When the first command finishes, Git deletes the lock file. That matches Alan's 2026-12-25 Azure observation: the lock clash cleared itself.

An isolated reproduction on this machine held `.git/index.lock` and ran `git add -A`. Git exited 128 with that message. Two overlapping `add` + `commit` sequences then ran on the same repository. One sequence exited 128. The other committed. After both finished, `.git/index.lock` was gone.

## Nested Workspace repositories and the outer DataDir repository

A named Workspace work tree is `DataDir/{label}` and has its own `.git`. ROOT Save, `POST /ambit/save`, and the DataDir arm of daily git save use `DataDir/.git`.

`GitSave.commitAll` on DataDir runs `git add -A -- .` and excludes each immediate child directory that itself has `.git`. Those two repositories keep separate index files. A DataDir command and a Workspace command do not share one `.git/index.lock`.

Daily git save walks DataDir first, then each immediate child repository, in one task. That walk is sequential inside itself. It still overlaps any other caller that targets the same root.

Git Load uses `DocumentPersistPath.workspaceRootFor`. ROOT has no Workspace directory relative path, so git Load of a ROOT node runs no DataDir git. Git Save of a ROOT node uses `DocumentPersistPath.repositoryRoot`, which returns DataDir.

## Callers in `src/Server/` and `src/Shared/`

Every production `git` process in these folders goes through `GitRun`. No Server or Shared caller starts `git` except `GitRun.gitExec` and `GitRun.gitCapture`.

### GitRun

- `GitRun.gitExec` in `src/Shared/dotnet/GitRun.fs` runs `git` in `workDir`.
- `GitRun.gitCapture` in the same file runs `git` with a caller-owned `ProcessStartInfo`.
- `GitRun.isAvailable` runs `git --version` with working directory `Path.GetTempPath()`.

### GitSave

- `GitSave.runGit` in `src/Server/GitSave.fs` calls `GitRun.gitExec`.
- `GitSave.commitAll` in the same file calls `runGit` for `add -A`, then `runGit` for `commit`.
- `GitSave.isRepo` reads the filesystem and starts no `git` process.

### WorkspaceGit

`src/Server/WorkspaceGit.fs` calls `GitSave.runGit` or `GitSave.commitAll` from `gitMove`, `currentBranch` (when `.git/HEAD` is absent), `runGitCondensed`, `ensureCanonicalBranch`, `ensurePushConfig`, `ensureInit`, `statusPorcelain`, `commitAll`, `tryHead`, and `changedPathsBetween`.

Multi-step sequences in that module:

- `commitAll` / `GitSave.commitAll`: `add` then `commit`.
- `jitCommitBeforeWorkspacePush`: `status --porcelain`, then `commitAll` when dirty.
- `fetchTrackedBranch` then `mergeFetchedBranch`: `fetch`, then `diff --diff-filter=U`, then `merge`, then remote-wins `ls-files`, `checkout --theirs`, `add` or `rm`, and `commit --no-edit`.
- `commitTracked`: `trackedBranch` (`symbolic-ref` or HEAD file, two `config --get` calls), `diff --diff-filter=U`, then `commitAll`.
- `saveTracked`: `commitTracked` then `push`.
- `ensureInit`: `init`, optional `branch -m`, then `config receive.denyNonFastForwards`.
- `remoteTip`: `remote`, optional `config --get`, `remote get-url`, and `status -sb`.
- `gitMove`: one `git mv`.

### GithubTransportActor

`src/Server/GithubTransportActor.fs` production git table:

- `remoteExists` → `WorkspaceGit.remoteExists` (`git remote`) with no Workspace lock.
- `commitAll` → `WorkspaceGit.commitTracked` under `NodeLockPool` on the Workspace node.
- `fetchTracked` → `WorkspaceGit.fetchTrackedBranch` with no Workspace lock.
- `pullTracked` → `WorkspaceGit.mergeFetchedBranch` under the Workspace lock during Load and Save.
- `pushTracked` → `WorkspaceGit.pushTrackedBranch` with no Workspace lock.

Load sequence: locked commit, unlocked fetch, locked merge and Unparsed mark, then parse.

Save sequence with a remote: persist the focus, locked commit, unlocked fetch, locked merge and Unparsed mark, parse, unlocked push.

Save sequence with no remote: persist the focus, then `commitSaveRepository`, which takes the Workspace lock and calls `GitSave.commitAll`.

`tryHead` and `changedPathsBetween` run after merge, still inside the merge lock on the Load path.

### Daily git save

`DailyGitSave.register` in `src/Server/DailyGitSave.fs` starts `Task.Run` at `ApplicationStarted`. `DailyGitSave.walk` calls `GitSave.commitAll` on DataDir and `WorkspaceGit.commitAll` on each child repository. The comment on `start` says the walk does not wait on `DbAgent` or `FileAgent`.

### HTTP git save of DataDir

`POST /ambit/save` in `src/Server/RouteRegistration.fs` calls `Api.gitSave`. `Api.gitSave` in `src/Server/Api.fs` calls `GitSave.commitAll` on DataDir. `SavePrep.syncDataDir` reads the event id and starts no `git` process.

### HTTP Workspace remotes

`GET /ambit/workspace-remotes` calls `Api.getWorkspaceRemotes`. That function calls `WorkspaceGit.remoteTip` for each owned Workspace. `remoteTip` runs `git status -sb`.

### WebDAV prepare and finish

`POST /ambit/dav/{label}/_prepare-push` calls `WorkspaceDavMethods.handlePrepare`: `WorkspaceGit.ensureInit`, then `WorkspaceGit.jitCommitBeforeWorkspacePush`.

`POST /ambit/dav/{label}/_finish-commit` calls `WorkspaceDavMethods.handleFinish`: `WorkspaceGit.ensureInit`, then `WorkspaceGit.commitAll`, then `WorkspaceGit.tryHead`.

### Persist

`PersistThread` writes one node at a time on the persist thread. `DocumentPersistWrite.writeDocument` can call `ensureWorkspaceRepo` when the document root is a Workspace. `ensureWorkspaceRepo` calls `WorkspaceGit.ensureInit` when that folder has no `.git`.

`DocumentPersistChange.executePathMove` moves a file with `File.Move` and a directory with `Directory.Move`. `WorkspaceGit.gitMove` has no production caller in `src/Server/` or `src/Shared/`. Persist file-move starts no `git` process today.

### GitCheckIgnore and DesktopGit

`GitCheckIgnore` in `src/Shared/dotnet/GitCheckIgnore.fs` calls `GitRun.gitExec` for `init` of a shared temp repository, and `GitRun.gitCapture` for `check-ignore` and `ls-files`. Those captures set `GIT_DIR` to the shared temp `.git` and `GIT_WORK_TREE` to the Workspace or mapped folder. `sharedGitDirLock` already serializes that shared temp repository.

Server callers of `GitCheckIgnore`: `WorkspaceDavMethods`, `WorkspaceDavPath`, `IgnoredDestination`. Shared caller: `WorkspaceLocalInventory`.

`DesktopGit.isAvailable` in `src/Shared/dotnet/DesktopGit.fs` calls `GitRun.isAvailable`.

## Existing serialization

### Core mailbox

`CoreMailboxLoop` is one `MailboxProcessor`. It starts a git Load or git Save actor and returns. `CoreActorPool.schedule` then runs that actor with `Async.Start`. Two live actors run on two thread-pool threads.

`CoreActorPool.admitFunctionStart` refuses a second live actor on the same `actorNodeId`. `GithubTransportActor.start` sets `actorNodeId` to the command focus id. Two git Loads, or a git Load and a git Save, on two different focus nodes in the same Workspace both start.

### NodeLockPool

`GithubTransportActor.withWorkspaceLock` takes `NodeLockPool` on the Workspace node for commit, for merge, and for the no-remote Save commit. ``git Load and git Save wait while the Workspace lock is held`` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` checks that wait.

`NodeLockPool` keys on a node id. A File or Directory waiter also waits when an ancestor Workspace is held. Daily git save, `POST /ambit/save`, WebDAV prepare and finish, `GET /ambit/workspace-remotes`, persist `ensureInit`, and the unlocked fetch, push, and `remoteExists` calls take no `NodeLockPool` entry.

A thread that already holds a node lock cannot take a second node lock. Persist holds the document-root node lock during `writeDocument`. That lock is the Workspace node only when the write is the Workspace Directory File.

### WorkspaceUploadLock

`WorkspaceUploadLock.landMarkRelease` takes `NodeLockPool` on the Workspace for the byte land and the Unparsed mark. Upload starts no `git` process. WebDAV `_prepare-push` and `_finish-commit` run after upload and take no Workspace lock.

### PersistThread

One persist thread runs persist requests in order. Persist `ensureInit` is serialized against other persist writes. It still overlaps daily git save, git Load, git Save, WebDAV git, and HTTP git save.

### GitCheckIgnore lock

`GitCheckIgnore.sharedGitDirLock` serializes the shared temp check-ignore repository. That lock does not cover DataDir `.git` or Workspace `.git`.

## Concurrent paths that share one index.lock

Each line is two callers that can run at the same time on the same `.git`.

- Daily git save `commitAll` on DataDir, and `POST /ambit/save` `GitSave.commitAll` on DataDir.
- Daily git save `commitAll` on DataDir, and git Save of a ROOT node (`commitSaveRepository` or the remote Save sequence).
- Two `POST /ambit/save` requests on DataDir.
- Daily git save `WorkspaceGit.commitAll` on `DataDir/{label}`, and git Load or git Save of that Workspace.
- Daily git save on that Workspace, and WebDAV `_prepare-push` or `_finish-commit` on that label.
- Daily git save on that Workspace, and `GET /ambit/workspace-remotes` `status -sb` on that Workspace.
- Daily git save on that Workspace, and persist `WorkspaceGit.ensureInit` on that Workspace folder.
- Git Load or git Save commit or merge on a Workspace, and WebDAV prepare or finish on the same label.
- Git Load or git Save on a Workspace, and `remoteTip` `status -sb` on the same Workspace.
- Git Load or git Save on a Workspace, and persist `ensureInit` on the same Workspace.
- Two WebDAV prepare or finish requests on the same label.
- WebDAV prepare or finish, and `remoteTip` on the same Workspace.
- Two git actors on two focus nodes in the same Workspace: `NodeLockPool` orders the locked commit and merge, and leaves `remoteExists`, `fetch`, `push`, `tryHead` after the lock, and `changedPathsBetween` after the lock free to overlap another caller.
- Inside one `GitSave.commitAll`, `git add -A` ends and `git commit` has not started. Another caller on that repository can run in that gap even after a future per-command wait, unless the sequence holds the same lock.

`fetch` and `push` write refs more often than the index. They still start a `git` process on that repository and can overlap a command that holds `index.lock`. Serializing every `git` process on that repository covers those commands too.

## Where serialization belongs

Per-repository `GitRun` serialization is required. Every production `git` process already enters `GitRun.gitExec` or `GitRun.gitCapture`. A lock keyed by the repository git directory makes two commands on one repository wait, including callers that never take `NodeLockPool`.

`gitExec` can key on the full path of `workDir`. `gitCapture` must key on `GIT_DIR` after `configure`, because `GitCheckIgnore` sets a shared temp `GIT_DIR` and a Workspace `GIT_WORK_TREE`.

Multi-step sequence serialization is also required. A per-command wait lets `commitAll` release after `add` and before `commit`. Another caller can then `add` or `commit` on that repository. The same gap exists in `ensureInit`, `jitCommitBeforeWorkspacePush`, `mergeFetchedBranch` with remote-wins, `commitTracked`, `saveTracked`, and the Load/Save sequence of commit, fetch, merge, and push.

`NodeLockPool` already holds a Workspace lock across some of those actor steps. That lock misses every git caller listed above that never takes it, and it keys on a node rather than on the repository path. ROOT Save and DataDir HTTP save share DataDir `.git` with daily git save. A repository-path lock covers that pair.

The `GitRun` lock must be reentrant on one thread. `commitAll` would hold the sequence lock and then call `gitExec` twice.

## Smallest safe fix

1. Add a reentrant lock table in `GitRun`, keyed by the full git directory path. `gitExec` and `gitCapture` take that lock for the life of one `git` process.
2. Add `GitRun.withRepository` that holds the same lock across a caller sequence.
3. Wrap these sequences with `withRepository`: `GitSave.commitAll`; `WorkspaceGit.ensureInit`; `WorkspaceGit.jitCommitBeforeWorkspacePush`; `WorkspaceGit.mergeFetchedBranch`; `WorkspaceGit.commitTracked`; `WorkspaceGit.saveTracked`; `WorkspaceGit.remoteTip`; `WorkspaceGit.pullTracked`; and the GithubTransportActor Load/Save git sequence from the first git call through push or merge.
4. Leave `NodeLockPool` and `WorkspaceUploadLock` as they are. They order graph and disk work. They are not the git repository lock.
5. Add a Server test that starts two `GitSave.commitAll` calls on one temp repository from two threads and asserts that both return `Ok`.

This change stays inside `GitRun`, `GitSave`, `WorkspaceGit`, `GithubTransportActor`, and one test. Daily git save, HTTP save, WebDAV, remotes, and persist then wait because they already call those modules.

## Files and functions

- `GitRun.gitExec`, `GitRun.gitCapture`, and `GitRun.isAvailable` in `src/Shared/dotnet/GitRun.fs`
- `GitSave.runGit` and `GitSave.commitAll` in `src/Server/GitSave.fs`
- `WorkspaceGit.gitMove`, `WorkspaceGit.fetchTrackedBranch`, `WorkspaceGit.mergeFetchedBranch`, `WorkspaceGit.commitTracked`, `WorkspaceGit.saveTracked`, `WorkspaceGit.ensureInit`, `WorkspaceGit.jitCommitBeforeWorkspacePush`, `WorkspaceGit.remoteTip`, and `WorkspaceGit.commitAll` in `src/Server/WorkspaceGit.fs`
- `GithubTransportActor.commitInLock`, `GithubTransportActor.commitFetched`, `GithubTransportActor.mergeLocked`, `GithubTransportActor.commitSaveRepository`, `GithubTransportActor.saveFetched`, and `GithubTransportActor.workspaceGit` in `src/Server/GithubTransportActor.fs`
- `DailyGitSave.walk` and `DailyGitSave.start` in `src/Server/DailyGitSave.fs`
- `Api.gitSave` and `Api.getWorkspaceRemotes` in `src/Server/Api.fs`
- `WorkspaceDavMethods.handlePrepare` and `WorkspaceDavMethods.handleFinish` in `src/Server/WorkspaceDavMethods.fs`
- `DocumentPersistWrite.ensureWorkspaceRepo` in `src/Server/DocumentPersistWrite.fs`
- `DocumentPersistChange.executePathMove` in `src/Server/DocumentPersistChange.fs`
- `NodeLockPool.withLock` in `src/Server/NodeLockPool.fs`
- `WorkspaceUploadLock.landMarkRelease` in `src/Server/WorkspaceUploadLock.fs`
- `CoreActorPool.admitFunctionStart` and `CoreActorPool.schedule` in `src/Server/Core/CoreActorPool.fs`
- `GitCheckIgnore.withSharedGitDir` in `src/Shared/dotnet/GitCheckIgnore.fs`
- `DocumentPersistPath.workspaceRootFor` and `DocumentPersistPath.repositoryRoot` in `src/Server/DocumentPersistPath.fs`

## Ticket corrections

Process step 1 named `git mv` during persist. Persist moves paths with `File.Move` and `Directory.Move`. `WorkspaceGit.gitMove` is present and has no production caller.

Working input 5 named persist/file-move paths as `GitSave` / `WorkspaceGit` callers. Persist calls `WorkspaceGit.ensureInit` when it writes a Workspace folder that has no `.git`. Persist file-move starts no `git` process.

## Check

Check: pass
