# 35 — Serialize git operations per repository
**Status**: try
One job: Two Ambit git operations targeting the same repository wait in order instead of overlapping and failing with a `.git/index.lock` conflict.

Type: bug-fixing
Blockers: none

This is a bug-fixing ticket. It follows [[plan/context/bug-fix-sequence.md]]: investigate, build, review, refactor, doc.

On 2026-12-25 Alan hit a git lock error on Azure for a repository used exclusively by Ambit, then observed that the lock cleared itself shortly afterward. Alan noted: "But this is git use exclusively by the app. We should not run into self clash."

## Decisions

- Alan, 2026-12-31: `NodeLockPool` stays the graph lock of a Node and its Children (`fetch` holds no `NodeLockPool`), and this ticket solves concurrent Ambit git operations on one repository failing with a git lock error. Each `git` process and each multi-step repository git sequence holds `GitRun.withRepository`; `GithubTransportActor` keeps its per-cluster repository locks under `NodeLockPool` rather than holding one repository lock across `fetch`, `markChanged`, and `startParse`. This settles the Partial finding in [35-review.md](35-review.md).

## Incident

[x] On 2026-12-25 on Azure, an Ambit git operation hit a git lock conflict on a repository used exclusively by Ambit; the lock subsequently cleared itself, indicating two Ambit-initiated git operations overlapped on the same repository.

## Inputs

### Working

[x] `GitRun.gitExec` and `GitRun.gitCapture` in `src/Shared/dotnet/GitRun.fs` (lines 24–44) invoke `ProcessExec.runCapture "git"` directly with no per-repository lock or serialization.
[x] `GitSave.runGit` and `GitSave.commitAll` in `src/Server/GitSave.fs` (lines 13–54) call `GitRun.gitExec` without locking across the `git add -A` and `git commit` sequence.
[x] `WorkspaceGit` in `src/Server/WorkspaceGit.fs` calls `GitSave.runGit` across multi-step operations (`git mv`, status, fetch/merge/pull, add/commit, push).
[x] `GithubTransportActor` in `src/Server/GithubTransportActor.fs` invokes `WorkspaceGit` / git operations on Workspace repositories.
[x] Daily git save in `src/Server/DailyGitSave.fs` calls `GitSave.commitAll` on DataDir and `WorkspaceGit.commitAll` on each child Workspace repository. Persist writes a Workspace folder through `DocumentPersistWrite.ensureWorkspaceRepo`, which calls `WorkspaceGit.ensureInit` when that folder has no `.git`. Persist file-move uses `File.Move` and `Directory.Move`. `WorkspaceGit.gitMove` has no production caller.

### Reference

- [[plan/context/bug-fix-sequence.md]]
- [[plan/context/ticket-rules.md]]

## Do not load

- Other Projects under `plan/`.

## Process

1. [x] Investigate: list every caller in `src/Server/` (and `src/Shared/`) that invokes `GitRun`, `GitSave`, or `WorkspaceGit`, identify which callers can run concurrently on the same repository (including nested Workspace repos vs the outer `DataDir` repo), and trace how multi-step git sequences (such as `add` + `commit`, or `fetch` + `merge` + `commit` + `push`) can collide on `.git/index.lock`. Persist file-move uses `File.Move` and `Directory.Move`. `WorkspaceGit.gitMove` has no production caller.
2. [x] Investigate: check existing workspace locking (such as `WorkspaceUploadLock` or actor mailbox serialization) to see what is already serialized and which git callers bypass it.
3. [x] Investigate: write `35-investigate.md` with the exact concurrent paths, whether locking belongs at the per-repository `GitRun` level, the multi-step sequence level, or both, and the smallest safe fix. Change no source code.
4. [x] Build: add a reentrant per-repository lock in `GitRun`, hold that lock across the multi-step git sequences named in `35-investigate.md`, and add targeted tests that concurrent git operations on one repository return without `.git/index.lock`.

## Outputs

[x] [35-investigate.md](35-investigate.md).
[x] [35-build.md](35-build.md).
[x] `GitRun.withRepository` and the per-repository lock in `src/Shared/dotnet/GitRun.fs`.
[x] Sequence holds in `src/Server/GitSave.fs`, `src/Server/WorkspaceGit.fs`, and `src/Server/GithubTransportActor.fs`.
[x] ``withRepository holds one repository until the holder returns``
[x] ``withRepository lets the holder run gitExec on that repository``
[x] ``two commitAll calls on one repository both return Ok``
[x] ``commitAll and ensureInit on one repository both return Ok``

## Implement

### Inputs rechecked

[x] `GitRun.gitExec` at lines 24–34 and `GitRun.gitCapture` at lines 37–44 in `src/Shared/dotnet/GitRun.fs` call `ProcessExec.runCapture "git"` with no per-repository lock or serialization.
[x] `GitSave.runGit` at lines 13–14 and `GitSave.commitAll` at lines 38–54 in `src/Server/GitSave.fs` call `GitRun.gitExec` through `runGit`; `commitAll` runs `add -A` (or excluded nested repos) then `commit` as two separate `runGit` calls with no sequence lock.
[x] `WorkspaceGit` in `src/Server/WorkspaceGit.fs` routes git through `GitSave.runGit` or `GitSave.commitAll` from `gitMove`, `currentBranch`, `runGitCondensed`, `ensureCanonicalBranch`, `ensurePushConfig`, `ensureInit`, `statusPorcelain`, `commitAll`, `tryHead`, and `changedPathsBetween`, and through multi-step helpers `commitTracked`, `saveTracked`, `jitCommitBeforeWorkspacePush`, `mergeFetchedBranch`, `pullTracked`, and `remoteTip`.
[x] `GithubTransportActor` in `src/Server/GithubTransportActor.fs` runs git through `workspaceGit` (`remoteExists`, `fetchTrackedBranch`, `mergeFetchedBranch` as `pullTracked`, `commitTracked` as `commitAll`, `pushTrackedBranch`), `commitSaveRepository` (`GitSave.commitAll`), `tryHead`, and `changedPathsBetween`; Load uses `commitFetchAndMark` then parse; remote Save uses `saveFetched` (`commitFetchAndMark` then unlocked `pushTracked`); no-remote Save uses locked `GitSave.commitAll`.
[x] `DailyGitSave.walk` in `src/Server/DailyGitSave.fs` calls `GitSave.commitAll` on DataDir and `WorkspaceGit.commitAll` on each immediate child with `.git`. `DocumentPersistWrite.ensureWorkspaceRepo` calls `WorkspaceGit.ensureInit` when a Workspace folder has no `.git`. `DocumentPersistChange.executePathMove` uses `File.Move` and `Directory.Move`. `WorkspaceGit.gitMove` is defined only in `src/Server/WorkspaceGit.fs` and has no caller under `src/`.

### Build code facts

[x] `GitRun.gitExec : string -> string -> Result<string, string>` and `GitRun.gitCapture : (ProcessStartInfo -> unit) -> (StreamWriter -> unit) option -> Result<int * string * string, string>` in `src/Shared/dotnet/GitRun.fs` remain the sole `git` process entry points; `GitRun.isAvailable` is at lines 46–49.
[x] `GitSave.commitAll : string -> string -> Result<string, string>` in `src/Server/GitSave.fs` chains two `runGit` calls; `nothingToCommitMessage` is internal at line 36.
[x] `WorkspaceGit.ensureInit`, `mergeFetchedBranch`, `commitTracked`, `saveTracked`, `jitCommitBeforeWorkspacePush`, `remoteTip`, and `pullTracked` in `src/Server/WorkspaceGit.fs` match the investigate signatures; `fetchTrackedBranch` and `mergeFetchedBranch` are `internal`; `mergeLocked` calls delegate `pullTracked`, which is `mergeFetchedBranch`, not `pullTracked`.
[x] `GithubTransportActor` Load git sequence is `commitInLock` (`commitTracked`) → unlocked `fetchTracked` → `lockMergeAndMark` (`mergeFetchedBranch` via delegate `pullTracked`, then `tryHead` / `changedPathsBetween`) → parse. Remote Save is persist → `saveFetched` (same commit/fetch/merge sequence) → parse → unlocked `pushTracked`. No-remote Save is persist → locked `GitSave.commitAll` in `commitSaveRepository`.
[x] `GitCheckIgnore` in `src/Shared/dotnet/GitCheckIgnore.fs` sets `psi.Environment["GIT_DIR"]` and `GIT_WORK_TREE` in `baseConfigure` (line 109); `isIgnored`, `classify`, and `listIncluded` call `GitRun.gitCapture` inside `withSharedGitDir`, which holds `sharedGitDirLock` on the shared temp `.git`; `initSharedGitDir` uses `GitRun.gitExec` on `sharedRepoRoot`.
[x] `tests/Shared.Tests/GitRunTests.fs` has one fact ``gitExec has no private work tree gate`` (assembly reflection: `gitExec` present, `withWorkTreeGate` absent).
[x] `tests/Server.Tests/GitSaveTests.fs` has ``isRepo is false without git directory``, ``isRepo is true after git init``, ``commitAll creates a commit for tracked changes``, and ``commitAll succeeds when nothing to commit``; no concurrent `commitAll` test exists.

### Outputs — new test seams

[x] ``withRepository holds one repository until the holder returns`` observes `GitRun.withRepository` and `GitRun.waitUntilQueued`: a second caller on the same root stays outside until the holder returns.
[x] ``withRepository lets the holder run gitExec on that repository`` observes `GitRun.gitExec` inside `GitRun.withRepository` on the same thread: the nested `git --version` returns Ok.
[x] ``two commitAll calls on one repository both return Ok`` observes `GitSave.commitAll` from two threads on one temp repository: both results are Ok and `.git/index.lock` is absent.
[x] ``commitAll and ensureInit on one repository both return Ok`` observes `WorkspaceGit.commitAll` and `WorkspaceGit.ensureInit` from two threads on one Workspace root: both results are Ok and `.git/index.lock` is absent.

## Stop when

[x] Write `35-investigate.md` and set Status to `build` (or stop and ask if scope needs a decision).
[x] Write `35-build.md` and set Status to `review`.
