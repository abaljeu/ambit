# 35 — Serialize git operations per repository
**Status**: build
One job: Two Ambit git operations targeting the same repository wait in order instead of overlapping and failing with a `.git/index.lock` conflict.

Type: bug-fixing
Blockers: none

This is a bug-fixing ticket. It follows [[plan/context/bug-fix-sequence.md]]: investigate, build, review, refactor, doc.

On 2026-12-25 Alan hit a git lock error on Azure for a repository used exclusively by Ambit, then observed that the lock cleared itself shortly afterward. Alan noted: "But this is git use exclusively by the app. We should not run into self clash."

## Incident

[ ] On 2026-12-25 on Azure, an Ambit git operation hit a git lock conflict on a repository used exclusively by Ambit; the lock subsequently cleared itself, indicating two Ambit-initiated git operations overlapped on the same repository.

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

## Outputs

[x] [35-investigate.md](35-investigate.md).

## Stop when

[x] Write `35-investigate.md` and set Status to `build` (or stop and ask if scope needs a decision).
