# 02 — Add Git status and Clear git lock
**Status**: build
One job: A person focused on a git-backed Workspace runs Git status and sees the Server git-lock answer. That person runs Clear git lock and sees the Server git-lock answer. The job is Alan's ask on 2026-12-13 in [Map section 2](plan/git-admin/map.md).

Type: normal
Blockers: [01 — Answer git lock status and clear a stale lock](plan/git-admin/issues/01-answer-git-lock-status-and-clear-a-stale-lock/01-answer-git-lock-status-and-clear-a-stale-lock-ticket.md)

## Decisions

1. Alan, 2026-12-13: the palette names are `Git status` and `Clear git lock`. The `CommandId` cases are `GitStatus` and `ClearGitLock`. The names follow `Check graph`: the first word has a capital letter, the rest are lower case, and Git stays the tool name. Keys are none. `keyScope` is `SelectionOrEditing`. `iconId` is `None`. The palette names stay in `CommandEntry`.

## Done

[ ] Git status on a git-backed Workspace shows the Server git-lock answer.
[ ] Clear git lock shows the Server git-lock answer.

## Inputs

### Working

#### Commands

[x] `CommandId` and `allCommands` live in `src/Shared/CommandEntry.fs`. The last row is `About`, with `name = "About"`, `keys = []`, `keyScope = SelectionOrEditing`, and `iconId = None`.
[x] ``allCommands has unique ids for every CommandId case`` in `tests/Shared.Tests/CommandEntryTests.fs` requires one `allCommands` row per union case.
[x] `commandRegistry` in `src/Client/Commands.fs` ends with `cmd About (keyAlways aboutOp)`. `cmd` copies `displayName` from `allCommands`.
[x] `ViewModel.tryFocusedNodeId` in `src/Shared/ViewModelSelection.fs` returns the focused `NodeId` when the selection still points at a child. `ViewModel` re-exports it.
[x] `Controller.withDiagnostic` in `src/Client/Controller.fs` keeps a `lastCmdResult` the op already set, and sets `CmdLastResult.Ok` when the op leaves `lastCmdResult` unchanged. `CmdLastResult.Detail` and `CmdLastResult.Error` are the result cases the palette shows.
[x] `Effect` in `src/Shared/ViewModelSync.fs` is the client effect list. `runEffect` inside `createRuntime` in `src/Client/App.fs` is the match on that list. It posts with `postJson` and `jsonMutatingPostHeaders`, and applies a model change with `dispatch (ApplyOp ...)`.

#### Git lock request

[ ] `GitLockRequest` and `GitLockResponse` are in `src/Shared/ServerCapabilities.fs`. The blocker adds both records. This ticket encodes the request and decodes the response.

### Reference

[x] [Ticket rules](plan/context/ticket-rules.md) are the rules for this file.
[x] [About](doc/user/reference/commands/about.md) is the palette-only command page this ticket's page follows.
[x] [Commands](doc/user/reference/commands.md) is the command index.

## Do not load

[ ] Closed: `src/Server/GitLock.fs`, `src/Shared/dotnet/GitRun.fs`, `src/Server/Api.fs`, and `src/Server/RouteRegistration.fs`. The blocker owns those files.
[ ] Closed: the command dock. Both commands have `iconId = None`.
[ ] Closed: a client filesystem path. The body is `GitLockRequest`.
[ ] Closed: `GLOSSARY.md`, and a separate spec file. The job is Alan's ask.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Expand `CommandId` and `allCommands` in `src/Shared/CommandEntry.fs`. Append `GitStatus` and `ClearGitLock` after `About`. Names are `Git status` and `Clear git lock`. `keys = []`. `keyScope = SelectionOrEditing`. `iconId = None`.
3. [ ] Expand `Effect` in `src/Shared/ViewModelSync.fs` with `RequestGitLock of nodeId: NodeId * clear: bool`.
4. [ ] Expand `commandRegistry` in `src/Client/Commands.fs` with `cmd GitStatus` and `cmd ClearGitLock`. Each op reads `tryFocusedNodeId`. No selection sets `CmdLastResult.Error` to `Git status runs on a Workspace Node.` or `Clear git lock runs on a Workspace Node.` and returns no effect. A selection returns `RequestGitLock` with that node id and `clear` false for Git status, true for Clear git lock.
5. [ ] Expand `runEffect` inside `createRuntime` in `src/Client/App.fs`. `RequestGitLock` posts JSON to `"/" + currentFile + "/git-lock"` with `postJson` and `jsonMutatingPostHeaders`. The body is the encoded `GitLockRequest`. A decoded response with `ok = true` sets `CmdLastResult.Detail` to `detail`. `ok = false`, an HTTP error, or a failed post sets `CmdLastResult.Error` to `detail` or `Git lock request failed.`
6. [ ] Add `doc/user/reference/commands/git.md` in the shape of the About page, with sections Git status and Clear git lock, and link it from the Commands index.

## Outputs

### Source

[ ] `src/Shared/CommandEntry.fs`
[ ] `src/Shared/ViewModelSync.fs`
[ ] `src/Client/Commands.fs`
[ ] `src/Client/App.fs`

### Docs

[ ] `doc/user/reference/commands/git.md`
[ ] `doc/user/reference/commands.md`

### Tests

[ ] `tests/Shared.Tests/CommandEntryTests.fs` — ``allCommands has unique ids for every CommandId case``
[ ] ``allCommands has unique ids for every CommandId case`` reflects `CommandId` union cases and asserts `allCommands` has the same count, distinct `id` values, and the same case set as the union. This ticket leaves that fact as it is.

## Stop when

[ ] Rewrite `02-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``allCommands has unique ids for every CommandId case``
[ ] All executed tests pass.
[ ] Rewrite `02-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
