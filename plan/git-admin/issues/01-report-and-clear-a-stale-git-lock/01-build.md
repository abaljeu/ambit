# 01 — Report and clear a stale git lock build

Ticket: [01 — Report and clear a stale git lock](01-report-and-clear-a-stale-git-lock-ticket.md)

STOP: The build would change 10 source files. [Size limit](plan/context/size-limit.md) allows 8 source files. The build stops before those edits.

## Source files

Each file is a numbered Process step in the ticket.

- `src/Shared/dotnet/GitRun.fs` — `noteCallStart`, `noteCallFinish`, and `callInFlight` wrap every git process.
- `src/Server/GitLock.fs` — `GitLock.answer` lists lock files, checks a live git process, and clears a stale lock.
- `src/Server/Gambol.Server.fsproj` — compiles `GitLock.fs` immediately after `ErrorLog.fs`.
- `src/Shared/ServerCapabilities.fs` — `GitLockRequest` and `GitLockResponse`, plus encode and decode.
- `src/Shared/CommandEntry.fs` — `GitStatus` and `ClearGitLock` after `About`.
- `src/Shared/ViewModelSync.fs` — `RequestGitLock` effect.
- `src/Client/Commands.fs` — palette ops for Git status and Clear git lock.
- `src/Client/App.fs` — `runEffect` posts `RequestGitLock` to `/git-lock`.
- `src/Server/Api.fs` — `postGitLock` calls `GitLock.answer`.
- `src/Server/RouteRegistration.fs` — `POST /ambit/git-lock` through `withAdmittedChanges`.

## Docs

- `doc/user/reference/commands/git.md` — Git status and Clear git lock, in the shape of the About page.
- `doc/user/reference/commands.md` — the Commands index link to that page.

## Tests

The ticket adds 4 facts in `tests/Server.Tests/GitLockTests.fs`. That count is the size limit. `tests/Server.Tests/Gambol.Server.Tests.fsproj` compiles that file. ``allCommands has unique ids for every CommandId case`` stays as it is.

- ``git status names the lock file and no live git process``
- ``clear stale lock deletes the lock and logs that it was cleared as stale``
- ``clear lock leaves the file when a git call is in flight``
- ``clear lock on a non-workspace node or an outside path changes nothing``

## Open Inputs

The scope pass left four Inputs lines open. Each line still has the fact Process uses. These lines are not a second stop.

- `GitCheckIgnore` calls `GitRun.gitExec` and `GitRun.gitCapture`. `WorkspaceGit` calls `GitSave.runGit`, and that function calls `GitRun.gitExec`. Process step 2 wraps `gitExec` and `gitCapture`, so both callers are inside the in-flight count.
- Process step 4 adds the first `Directory.ResolveLinkTarget` call. `Path.GetFullPath` leaves a directory symlink in place.
- Process step 5 adds the first `*.lock` scan under `.git`.
- `GET /ambit/workspace-remotes` uses `withAdmittedChanges`. `POST /ambit/file-status` uses `Auth.IsAuthenticated`. Process step 14 registers `POST /ambit/git-lock` with `withAdmittedChanges`. That helper requires a browser cookie and passes a `CoreChangesDoor`.

## Continue

[Git admin](plan/git-admin/map.md) section 3 records that this ticket names about ten source files. The build continues after a sentence that approves that size.

Status stays `build`.
