# 35 — Serialize git operations per repository

Ticket: [[35-serialize-git-operations-per-repository-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request 752 against `origin/staging`, through `ebf1aa26`. `GitRun.gitExec` and `GitRun.gitCapture` in [Git run](src/Shared/dotnet/GitRun.fs) take a reentrant lock keyed by the canonical repository root. `GitRun.withRepository` holds that lock across `GitSave.commitAll`, `WorkspaceGit.ensureInit`, `WorkspaceGit.mergeFetchedBranch`, `WorkspaceGit.commitTracked`, `WorkspaceGit.saveTracked`, `WorkspaceGit.remoteTip`, `WorkspaceGit.pullTracked`, `WorkspaceGit.jitCommitBeforeWorkspacePush`, and the git Load/Save clusters in `GithubTransportActor`.

## 1. Standards

- **Hard** — `locks`, `queued`, and `queueWaits` in `GitRun.withRepository` (`src/Shared/dotnet/GitRun.fs`) mutate a `Dictionary` and a `ref`. [.agents/rules/fsharp-source.md](.agents/rules/fsharp-source.md) says don't use mutable.
- **Judgement** — Middle Man. `WorkspaceGit.withRepo` (`src/Server/WorkspaceGit.fs`) forwards to `GitRun.withRepository`. Source: [SMELLS.md](plan/context/SMELLS.md). Quote: `let private withRepo workspaceRoot action = GitRun.withRepository workspaceRoot action`.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan printed function sizes and no F# size or glossary line.
- `canonicalRoot` is lines 42–57 (16 lines). `withRepository` is lines 98–112 (15 lines). `gitExec` is lines 120–132 (13 lines). `gitCapture` is lines 134–145 (12 lines).
- `GitSave.commitAll` is lines 38–57 (20 lines). `WorkspaceGit.ensureInit` is lines 379–410 (32 lines). `GithubTransportActor.lockMergeAndMark` is lines 183–209 (27 lines).
- `GitRun.fs` is 149 lines. `GitSave.fs` is 57 lines. `WorkspaceGit.fs` is 538 lines. `GithubTransportActor.fs` is 564 lines.

## 2. Spec

- **Partial** — Process 4 of [35 — Serialize git operations per repository](35-serialize-git-operations-per-repository-ticket.md) holds the repository lock across the multi-step git sequences named in [35-investigate.md](35-investigate.md). Smallest safe fix item 3 of that investigate file names the `GithubTransportActor` Load/Save git sequence from the first git call through push or merge. `commitFetched` in `src/Server/GithubTransportActor.fs` releases the repository lock after `commitInLock`, then takes it again for fetch. `lockMergeAndMark` takes the lock for merge, `tryHead`, and `changedPathsBetween`. `pushAfterMark` takes the lock for push. Another caller can run `git` on that repository between those clusters.
- One job of 35 — Serialize git operations per repository holds for overlapping `git` processes. `gitExec` and `gitCapture` take the same per-repository lock for one `git` process, so two Ambit `git` processes on one repository wait in order.
- `GitSave.commitAll` holds `withRepository` across `add -A` and `commit`. `WorkspaceGit.ensureInit` holds it across `init`, `ensureCanonicalBranch`, `ensureManagedExcludes`, and `ensurePushConfig`. `mergeFetchedBranch` holds it across the unmerged check, merge, and remote-wins resolve. `commitTracked`, `saveTracked`, `remoteTip`, `pullTracked`, and `jitCommitBeforeWorkspacePush` hold it across their git calls.
- `gitCapture` keys on `GIT_DIR` when the caller sets it. `GitCheckIgnore.baseConfigure` in [Git check-ignore](src/Shared/dotnet/GitCheckIgnore.fs) sets `GIT_DIR` to the shared temp `.git`. `canonicalRoot` maps a `.git` path to its parent, so that shared repository uses one lock.
- `NodeLockPool` stays the Workspace graph lock. `lockMergeAndMark` takes `NodeLockPool` first, then the repository lock.
- Spec stories 1–27 stay the Load/Save transport stories. This ticket adds serialization under those stories. Spec Solution 11 still says fetch holds no `NodeLockPool`. The new repository lock on fetch is the ticket lock, and `NodeLockPool` still stays off fetch.

## 3. Arch

- No findings.
- Module map 3 **WorkspaceGit** still runs git through `GitSave` and `GitRun`. Module map 6 **Host git credentials** still starts the host `git` process in `GitRun`.
- Shared test seam 5, the revoked work-tree gate, stays revoked. Persist file writes still take `NodeLockPool`. The new lock serializes `git` processes on one repository root.

## 4. Tests

- ``withRepository holds one repository until the holder returns`` in [Git run tests](tests/Shared.Tests/GitRunTests.fs) holds `GitRun.withRepository` on one temp root, starts a second `withRepository` on that root, waits with `GitRun.waitUntilQueued`, asserts the waiter stays outside until the holder returns, then asserts the waiter enters.
- ``withRepository lets the holder run gitExec on that repository`` in Git run tests calls `GitRun.gitExec` with `--version` inside `GitRun.withRepository` on the same thread and asserts Ok text that contains `git`.
- ``two commitAll calls on one repository both return Ok`` in [Git save tests](tests/Server.Tests/GitSaveTests.fs) starts two `GitSave.commitAll` calls on one temp repository from two threads, asserts both results are Ok, and asserts `.git/index.lock` is absent.
- ``commitAll and ensureInit on one repository both return Ok`` in [Workspace git tests](tests/Server.Tests/WorkspaceGitTests.fs) starts `WorkspaceGit.commitAll` and `WorkspaceGit.ensureInit` on one Workspace root from two threads, asserts both results are Ok, and asserts `.git/index.lock` is absent.
- ``two commitAll calls on one repository both return Ok`` and ``commitAll and ensureInit on one repository both return Ok`` start two threads and wait for both results.
- `newTempDir` lives in Git run tests, Git save tests, and Workspace git tests. `gitOnPath` and `initRepo` live in Git save tests. `gitOnPath`, `requireOk`, and `configureIdentity` live in Workspace git tests. `DesktopGit.isAvailable` lives in [Desktop git](src/Shared/dotnet/DesktopGit.fs).
- `scripts/agent-test.sh --filter` of the four named tests passed Shared 2 and Server 2.
- First `scripts/check-test.sh 2784` printed `DONE` and `/tmp/ambit-full-suite-20261226-050000.log`. Server passed 855, skipped 1, failed 0. Shared failed 1: ``delivered inverse of large paste measures phases without per-created-Node rebuild`` reported `projected inverse apply took 401.485 ms`. That test is outside this range. A retry of that one test passed.
- Second `scripts/check-test.sh 12840` printed `DONE` and `/tmp/ambit-full-suite-20261226-050646.log`. The log ends `full suite finished`. Server passed 855, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. Shared passed 1998, skipped 4, failed 0. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``recover silently drops a stale Replace and freezes the parent's children empty``, and ``listForPush without git still returns walk``.

## 5. Miss

- **Partial** — `GithubTransportActor.commitFetched`, `GithubTransportActor.lockMergeAndMark`, and `GithubTransportActor.pushAfterMark` in `src/Server/GithubTransportActor.fs` hold the repository lock in separate clusters. [35-investigate.md](35-investigate.md) names one Load/Save git sequence from the first git call through push or merge. The test for that hold belongs in [Github transport Load pull tests](tests/Server.Tests/GithubTransportLoadPullTests.fs).

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** The first full suite failed ``delivered inverse of large paste measures phases without per-created-Node rebuild`` in [Large change apply tests](tests/Shared.Tests/LargeChangeApplyTests.fs) with `projected inverse apply took 401.485 ms`. The retry of that test passed. The second full suite passed Shared 1998.
- **Fix.** Keep that timing fact under its 300 ms bound on a quiet machine, or record the bound as a load-sensitive fact.
- **Problem.** `GitRun.lockFor` in `src/Shared/dotnet/GitRun.fs` adds a lock object for each canonical root and keeps that entry after the last holder returns.
- **Fix.** Drop a root from `locks` and `queued` when its queued count returns to 0 and no waiter remains.
- **Problem.** `commitFetched` in `src/Server/GithubTransportActor.fs` still says fetch runs with no lock. Fetch now takes `GitRun.withRepository`.
- **Fix.** Change that comment to say fetch holds the repository lock and holds no `NodeLockPool`.
- **Problem.** [github-transport spec](plan/github-transport/spec.md) and [github-transport architecture](plan/github-transport/arch.md) name Load/Save transport. The doc step can name `GitRun.withRepository` as the per-repository git lock.
- **Fix.** Name the per-repository git lock in the spec and the architecture on the doc step.

## Fix brief

- Read `GithubTransportActor.commitInLock`, `GithubTransportActor.commitFetched`, `GithubTransportActor.mergeLocked`, `GithubTransportActor.lockMergeAndMark`, `GithubTransportActor.pushAfterMark`, and `GithubTransportActor.saveFetched` in `src/Server/GithubTransportActor.fs`.
- Read `WorkspaceGit.fetchTrackedBranch`, `WorkspaceGit.mergeFetchedBranch`, `WorkspaceGit.commitTracked`, and `WorkspaceGit.pushTrackedBranch` in `src/Server/WorkspaceGit.fs`.
- Read `GitRun.withRepository` in `src/Shared/dotnet/GitRun.fs`.
- Read `NodeLockPool.withLock` and `NodeLockPool.withLockAsync` in `src/Server/NodeLockPool.fs`.
- Change `GithubTransportActor.commitFetched`, `GithubTransportActor.lockMergeAndMark`, `GithubTransportActor.pushAfterMark`, and `GithubTransportActor.saveFetched` so git Load and git Save hold one repository lock from the first git call through merge or push. Keep `NodeLockPool` before the repository lock. Keep a thread from holding the repository lock while it waits for `NodeLockPool`.
- Add the sequence-hold test in `tests/Server.Tests/GithubTransportLoadPullTests.fs`.
- Test helpers: `newTempDir` in `tests/Shared.Tests/GitRunTests.fs`, `tests/Server.Tests/GitSaveTests.fs`, and `tests/Server.Tests/WorkspaceGitTests.fs`; `gitOnPath` and `initRepo` in `tests/Server.Tests/GitSaveTests.fs`; `requireOk` and `configureIdentity` in `tests/Server.Tests/WorkspaceGitTests.fs`; `DesktopGit.isAvailable` in `src/Shared/dotnet/DesktopGit.fs`.
