# 35 — Serialize git operations per repository

Ticket: [35 — Serialize git operations per repository](35-serialize-git-operations-per-repository-ticket.md)

Check: pass

`GitRun` holds a reentrant lock keyed by the canonical repository root. `gitExec` and `gitCapture` take that lock for one `git` process. `gitCapture` keys on `GIT_DIR` when the caller sets it, so `GitCheckIgnore` still serializes on the shared temp repository.

`GitRun.withRepository` holds the same lock across a caller sequence. These sequences take it:

- `GitSave.commitAll`
- `WorkspaceGit.ensureInit`
- `WorkspaceGit.jitCommitBeforeWorkspacePush`
- `WorkspaceGit.mergeFetchedBranch`
- `WorkspaceGit.commitTracked`
- `WorkspaceGit.saveTracked`
- `WorkspaceGit.remoteTip`
- `WorkspaceGit.pullTracked`
- `GithubTransportActor` fetch, merge with `tryHead` and `changedPathsBetween`, `remoteExists`, and push

`NodeLockPool` stays the Workspace graph lock. Actor merge takes `NodeLockPool` first, then the repository lock.

Before the lock, ``two commitAll calls on one repository both return Ok`` failed with `Unable to create '.../.git/index.lock': File exists`.

## Tests

- ``withRepository holds one repository until the holder returns``
- ``withRepository lets the holder run gitExec on that repository``
- ``two commitAll calls on one repository both return Ok``
- ``commitAll and ensureInit on one repository both return Ok``

The focused filter passed Server 86, failed 0, skipped 0. The same filter passed Shared 13, failed 0, skipped 0. The filter named `GitRunTests`, `GitSaveTests`, `WorkspaceGitTests`, `GitCheckIgnoreTests`, `GithubTransportLoadPullTests`, `GithubTransportActorTests`, `DailyGitSaveTests`, and `GitSaveEndpointTests`.
