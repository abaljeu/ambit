Check: pass

# 35 — Serialize git operations per repository

Ticket: [35 — Serialize git operations per repository](35-serialize-git-operations-per-repository-ticket.md)

Spec: [github-transport spec](../../spec.md)

Arch: [github-transport architecture](../../arch.md)

Review: [35 — Review](35-review.md)

## 1. GitRun lock table

[x] `src/Shared/dotnet/GitRun.fs` replaces `Dictionary` (`locks`, `queued`), `ref` (`queueWaits`), and `gate` with an immutable `RepoTable` inside a private `MailboxProcessor<RepoMessage>` (`coordinator`).
[x] This fixes the Hard mutability finding in the review with zero `mutable`, zero `Dictionary`, zero `ref`, and zero `<-`.
[x] `releaseEntry` drops a repository root from `RepoTable.entries` when its active/queued count returns to 0, fixing the Found elsewhere entry on retained idle lock entries.
[x] `GitRun.withRepository` and `GitRun.waitUntilQueued` keep their public signatures and reentrant per-repository `Monitor` behavior.
[x] `GitRun.gitExec` and `GitRun.gitCapture` still wrap every `git` process with `GitRun.withRepository`.

## 2. Wrapper removal and comments

[x] Removed the private Middle Man helper `WorkspaceGit.withRepo` in `src/Server/WorkspaceGit.fs` and replaced all eight call sites (`remoteTip`, `mergeFetchedBranch`, `pullTrackedBranch`, `pullTracked`, `commitTracked`, `saveTracked`, `ensureInit`, `jitCommitBeforeWorkspacePush`) with `GitRun.withRepository`.
[x] Updated the doc comment on `WorkspaceGit.mergeFetchedBranch` to say it merges `FETCH_HEAD` after `fetchTrackedBranch`.
[x] Updated the doc comments on `GithubTransportActor.commitFetched` and `GithubTransportActor.commitFetchAndMark` in `src/Server/GithubTransportActor.fs` to clarify that fetch holds the repository lock and holds no `NodeLockPool` lock, fixing the Found elsewhere comment entry.

## 3. Scope decision

[x] Alan decided on 2026-12-31 to keep `NodeLockPool` as the graph lock of a Node and its Children (`fetch` holds no `NodeLockPool`) and scope this ticket to preventing concurrent Ambit git operations on one repository from failing with a git lock error.
[x] That decision settles the Partial finding in the review; `GithubTransportActor` keeps its per-cluster `GitRun.withRepository` locks under `NodeLockPool`.

## 4. Tests

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~GitRunTests|FullyQualifiedName~GitCheckIgnoreTests" shared` passed 13, failed 0, skipped 0, duration 26 s.
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~GitSaveTests|FullyQualifiedName~WorkspaceGitTests|FullyQualifiedName~GithubTransportLoadPullTests|FullyQualifiedName~GithubTransportActorTests|FullyQualifiedName~DailyGitSaveTests|FullyQualifiedName~GitSaveEndpointTests" server` passed 86, failed 0, skipped 0, duration 13 s.

## 5. Scan

[x] `python3 scripts/standards-scan.py` exited 0 with no findings.
[x] `src/Shared/dotnet/GitRun.fs` is 190 lines (`signalReady` lines 68–79, 12 lines; `acquireEntry` lines 80–88, 9 lines; `releaseEntry` lines 89–97, 9 lines; `registerWait` lines 98–110, 13 lines; `coordinator` lines 111–130, 20 lines; `waitUntilQueued` lines 132–139, 8 lines; `withRepository` lines 142–152, 11 lines).
[x] `src/Server/WorkspaceGit.fs` is 535 lines.
[x] `src/Server/GithubTransportActor.fs` is 566 lines.
