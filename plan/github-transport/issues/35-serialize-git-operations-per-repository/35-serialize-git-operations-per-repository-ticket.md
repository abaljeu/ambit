# 35 — Serialize git operations per repository
**Status**: investigate
One job: Two Ambit git operations targeting the same repository wait in order instead of overlapping and failing with a `.git/index.lock` conflict.

Type: bug-fixing
Blockers: none

This is a bug-fixing ticket. It follows [[plan/context/bug-fix-sequence.md]]: investigate, build, review, refactor, doc.

On 2026-12-25 Alan hit a git lock error on Azure for a repository used exclusively by Ambit, then observed that the lock cleared itself shortly afterward. Alan noted: "But this is git use exclusively by the app. We should not run into self clash."

## Incident

[ ] On 2026-12-25 on Azure, an Ambit git operation hit a git lock conflict on a repository used exclusively by Ambit; the lock subsequently cleared itself, indicating two Ambit-initiated git operations overlapped on the same repository.

## Inputs

### Working

[ ] `GitRun.gitExec` and `GitRun.gitCapture` in `src/Shared/dotnet/GitRun.fs` (lines 24–44) invoke `ProcessExec.runCapture "git"` directly with no per-repository lock or serialization.
[ ] `GitSave.runGit` and `GitSave.commitAll` in `src/Server/GitSave.fs` (lines 13–54) call `GitRun.gitExec` without locking across the `git add -A` and `git commit` sequence.
[ ] `WorkspaceGit` in `src/Server/WorkspaceGit.fs` calls `GitSave.runGit` across multi-step operations (`git mv`, status, fetch/merge/pull, add/commit, push).
[ ] `GithubTransportActor` in `src/Server/GithubTransportActor.fs` invokes `WorkspaceGit` / git operations on Workspace repositories.
[ ] Daily git save and persist/file-move paths in `src/Server/` also invoke `GitSave` / `WorkspaceGit` on the data directory or Workspace repositories.

### Reference

- [[plan/context/bug-fix-sequence.md]]
- [[plan/context/ticket-rules.md]]

## Do not load

- Other Projects under `plan/`.

## Process

1. [ ] Investigate: list every caller in `src/Server/` (and `src/Shared/`) that invokes `GitRun`, `GitSave`, or `WorkspaceGit`, identify which callers can run concurrently on the same repository (including nested Workspace repos vs the outer `DataDir` repo), and trace how multi-step git sequences (such as `add` + `commit`, or `fetch` + `merge` + `commit` + `push`, or `git mv` during persist) can collide on `.git/index.lock`.
2. [ ] Investigate: check existing workspace locking (such as `WorkspaceUploadLock` or actor mailbox serialization) to see what is already serialized and which git callers bypass it.
3. [ ] Investigate: write `35-investigate.md` with the exact concurrent paths, whether locking belongs at the per-repository `GitRun` level, the multi-step sequence level, or both, and the smallest safe fix. Change no source code.

## Outputs

[ ] [35-investigate.md](35-investigate.md).

## Stop when

[ ] Write `35-investigate.md` and set Status to `build` (or stop and ask if scope needs a decision).
