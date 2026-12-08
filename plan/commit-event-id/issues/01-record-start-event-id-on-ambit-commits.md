# 01 — Record the start event id on every Ambit-made commit
**Status**: defined
One job: every git commit Ambit makes records, as `rev N`, the id of the event that started that Save, Load, daily autosave, or other Ambit-made commit, including an empty commit when the tree is clean. Why: project Decisions 1–7, so later checkout work can correlate a commit with event history.

Type: coding
Blockers: none

## Inputs

### Working

- `src/Server/GitSave.fs` `commitAll` — today builds a single `git commit -m "…"` and, on a clean tree, returns `Ok` with `nothingToCommitMessage` and writes no commit. This ticket makes an empty commit (`--allow-empty`) that carries the new id.
- `src/Shared/ClientIdentity.fs` `formatCommitMessage` — already formats Desk Save as `rev N` with an optional `| client:` hint. Keep that helper.
- `src/Server/Api.fs` `gitSave` and `src/Server/SavePrep.fs` `syncDataDir` — Desk Save (`POST /ambit/save` in `src/Server/RouteRegistration.fs`) already writes `rev N`, but `N` is the graph tip from `CoreDoor.graphAtEvent` (or the file-agent tip). Desk Save must log a start event and record that event's id instead. Today `LoadSaveStart.startDesk` places nothing for Desk Save.
- `src/Server/GithubTransportActor.fs` `saveCommitMessage` (`gambol: git Save`), the Load message `gambol: git Load`, `commitSaveRepository`, `commitFetchAndMark`, and `start`. `start` calls `CoreMailboxApi.coreMailboxStartActorFromFunction`, which already returns the start `EventId`, then ignores it (`Result.map ignore`). Pass that id into the Load just-in-time commit, the Save commit, and the merge. Do not use `ActorStart.eventId` on the request; that field is the client's cursor at request time, not the start event.
- `src/Server/WorkspaceGit.fs` `commitTracked`, `commitAll`, `mergeFetchedBranch`, and `jitCommitBeforeWorkspacePush` (`gambol: autosave before workspace-push`).
- `src/Server/WorkspaceWebDav.fs` — the finish commit `gambol: webdav push`, and the `_prepare-push` call to `jitCommitBeforeWorkspacePush`. These are Ambit-made commits under Decision 2. They have no start event today.
- `src/Server/DailyGitSave.fs` — `commitMessage` is `gambol: daily autosave`; `commitRoot` calls `GitSave.commitAll` or `WorkspaceGit.commitAll`; `start` is documented as never talking to `DbAgent` or `FileAgent`; `register` receives only `AmbitApp`. Log one start event for the daily run and record that id on every repo the walk commits. `src/Server/RouteRegistration.fs` is the `register` call site and has a `PersistenceContext` in scope.
- A new EventBody case (or cases) for starts that have none today: Desk Save, the daily autosave, and the WebDAV prepare and finish commits. Include `src/Shared/History.fs` and `src/Shared/EventJson.fs`, and every match on `EventBody` / `Order` / `Notice` that the new case requires.
- Tests that assert exact messages or a clean-tree skip:
  - `tests/Server.Tests/GithubTransportActorTests.fs` — `git Load gates pull from Workspace focus`, `git Save gates commit then releases before push`
  - `tests/Server.Tests/GithubTransportLoadPullTests.fs` — `git Load commits before pull`, `git Load pulls a clean work tree and writes no commit`
  - `tests/Server.Tests/GitSaveTests.fs` — `commitAll succeeds when nothing to commit`
  - `tests/Server.Tests/DailyGitSaveTests.fs` — `walk commitAll DataDir then immediate child`
  - `tests/Server.Tests/WorkspaceGitTests.fs` — `commitAll message includes client hint`, `jitCommitBeforeWorkspacePush commits dirty tree`
  - `tests/Shared.Tests/ClientIdentityTests.fs` — `formatCommitMessage` cases, already using `rev N`

### Reference

- [project.md](../project.md) Decisions 1–7, Future direction, and known limits.
- [github-transport spec](../../github-transport/spec.md), especially Solution 11 (Save) and the Load commit-then-pull wording.
- [29 — git Load commits before pull](../../github-transport/issues/29-git-load-commits-before-pull.md) — today a clean tree writes no commit. This ticket supersedes that clean-tree acceptance.
- [HTTP contract](../../../doc/current/http-contract.md) — `POST /ambit/save` and the commit message, including the optional `X-Gambol-Client` hint.
- [11 — Unlimited history on demand](../../done/fix-children-wipe/issues/11-unlimited-history-on-demand.md) — independent; do not change how older events are read.

## Do not load

- The ticket 11 implementation of unlimited history (`DbAgent.loadReconciled`, `getNewestEvents`, the startup window).
- Client Undo and Redo.
- A checkout or rewind feature. Recording only.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] Expand the event model with a distinctive start event for each Ambit-made commit path that has no start event today (Desk Save, daily autosave, WebDAV prepare-push and finish). Keep git Load and git Save on the start `EventId` already returned by `coreMailboxStartActorFromFunction`.
3. [ ] Change `GitSave.commitAll` so a clean tree makes an empty commit that carries the given message, instead of returning `nothingToCommitMessage` with no commit.
4. [ ] Change `GithubTransportActor` so the start `EventId` is kept and passed into the Load just-in-time commit, the Save commit, and `mergeFetchedBranch`. Include `rev N` in those messages, and keep the existing kind labels.
5. [ ] Change Desk Save so it logs a start event and records that id as `rev N`, instead of the graph tip from `SavePrep.syncDataDir`.
6. [ ] Change `DailyGitSave` so the daily run logs its own start event and every repo it commits records that id, still with the `gambol: daily autosave` kind label. Thread a mailbox or door through `register`.
7. [ ] Change `mergeFetchedBranch` so the merge commit message carries the Load start event id as `rev N`.
8. [ ] Change `jitCommitBeforeWorkspacePush` and the WebDAV finish commit so each logs a start event and records that id, keeping their kind labels.
9. [ ] Change the tests Inputs names so they expect `rev N` and an empty commit on a clean tree. Rename `git Load pulls a clean work tree and writes no commit` to match the new behavior.
10. [ ] Change the github-transport spec, ticket 29, and the HTTP contract so they describe the new messages and the empty-commit rule.

## Outputs

- Every Ambit-made commit message contains `rev N`, where `N` is the start event id, written through `ClientIdentity.formatCommitMessage`. Kind labels already in use stay in the message.
- A clean tree still gets a commit, and that commit carries the new id.
- Merge commits from the remote-wins pull carry the Load start event id.
- Files above change, plus the three docs in Process step 10.
- Tests added or changed, with `--filter` names:
  - `Server.Tests`: `GithubTransportActorTests`, `GithubTransportLoadPullTests`, `GitSaveTests`, `DailyGitSaveTests`, `WorkspaceGitTests`
  - `Shared.Tests`: `ClientIdentityTests`
  - New tests for: a clean-tree empty commit whose subject contains `rev N`; a Desk Save, a daily autosave, and a WebDAV commit that record their start event id rather than the graph tip; a merge commit that contains the Load start `rev N`.

## Stop when

[ ] Stop before teaching Pull, Poll, or replay to act on a received id.
[ ] Stop before building checkout, browse, or graph rewind.
[ ] Stop before changing how older events are read from the database (ticket 11).
[ ] Stop before adding a database identifier to the commit message.
[ ] If the fix needs a file outside Inputs, or contradicts the project decisions, stop and name that conflict.

## Check

[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `Server.Tests`: `GithubTransportActorTests`, `GithubTransportLoadPullTests`, `GitSaveTests`, `DailyGitSaveTests`, `WorkspaceGitTests`
  - `Shared.Tests`: `ClientIdentityTests`
[ ] All executed tests pass.
[ ] A reader who reads only the One job line can say what the ticket builds.
