Check: pass

# 35 — Serialize git operations per repository

Status is `try`.

## 1. Current

[[../../../../doc/current/parse-persist.md]]

[x] `withWorkTreeGate` and the former `GitRun` private work-tree gate are gone from Persist and git paths; `NodeLockPool.withLock` is the graph and file lock protocol on those paths.
[x] `GitRun.withRepository` holds a reentrant per-repository lock keyed by canonical repository root across `GitRun.gitExec`, `GitRun.gitCapture`, and multi-step repository git sequences; callers taking both locks acquire `NodeLockPool.withLock` before `GitRun.withRepository`.
[x] Fetch holds `GitRun.withRepository` and holds no `NodeLockPool.withLock`.

[[../../../../doc/current/gambol-shared-dotnet.md]]

[x] `GitRun.fs` is the sole git process entry point, with reentrant per-repository serialization through `GitRun.withRepository`.

## 2. User

[[../../../../doc/user/reference/commands/files.md]]

[x] Overlapping git operations on one repository wait in order instead of failing on a git lock.

## 3. Found elsewhere

[[../../spec.md]]

[x] Solution — Host git credentials names `GitRun.withRepository` as the per-repository git lock.
[x] Solution — git Save sequence notes that `fetchTrackedBranch` holds `GitRun.withRepository` with no `NodeLockPool` lock.

[[../../arch.md]]

[x] Module map `WorkspaceGit` Uses names `GitRun.withRepository` and records that `NodeLockPool` stays the Workspace graph lock and stays off fetch.
