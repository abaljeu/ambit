# 01 — Register admin tools and run one

**Status**: cancelled

Cancelled: [PR 732](https://github.com/abaljeu/ambit/pull/732) was suspended on 2026-12-17 as overcomplicated (35 files). Admin tools will be redesigned from scratch.

One job: The Server registers each admin tool as an Actor, places that Actor on the named Node, and the tool's report returns on the ActorStopped notice. The job is the model in [Map section 2](plan/admin-tools/map.md).

Type: coding

Blockers: none

## Decisions

1. Alan, 2026-12-13 9:36 PM ET: An admin tool stop stores the tool name on `commandName`. `ActorLive.lastCmdResult` shows that name as the chip on `ActorReport` and on `ActorFailed` when the Node has no runnable label. The AI actor, TestActor, and every other actor keep the stop `commandName` and the chip from before commit `e820da89` (Store the placed actor name on the stop notice). `AdminTool.apply` keeps its five arguments for the refactor round. ``git status names the lock file and no live git process`` checks the report chip and the File refusal chip. Both chips are `Git status`. The GitLock fact count stays four.

## Inputs

### Working

#### Actor place

[x] `MailboxHost.postActorOrder` in `src/Server/Core/MailboxHost.fs` takes a `MailboxHost`, a `Caller`, and an `ActorOrder`, and returns `Async<Result<EventId, string>>`. It places `Order.StartActor`. `commandName` is the order's `actorName`.
[x] `ActorOrder` in `src/Shared/History.fs` is `{ actor: ActorFunction; actorNodeId: NodeId; actorName: string }`.
[x] `ActorFunction` in `src/Shared/History.fs` is `FunctionRun -> ActorChanges -> Async<ActorResult>`. `FunctionRun` is `{ getGraph: GraphCarrier; secret: Credential }`.
[x] `CoreMailboxLoop.scheduleActorOrder` calls `CoreActorPool.startFunction`, then `schedule`.
[x] `CoreActorPool.startFunction` admits a `FunctionStart`. A live `actorNodeId` returns `Error "actor node already has a live Actor"`.
[x] `CoreChangesDoor` is `{ host: MailboxHost; caller: Caller; writable: bool }`. `Api.postAdminTool` already receives that door.

#### Actor result

[x] `ActorResult` in `src/Shared/History.fs` is `ActorSucceeded`, `ActorFailed of string`, `ActorCancelled`, and `ActorQuery of NodeId list`.
[x] `EventJson.encodeActorResult` tags those four results `succeeded`, `failed`, `cancelled`, and `query`. `encodeActorStopped` adds `message` for a non-empty `ActorFailed`.
[x] `CoreEventDispatch.actorStop` stores `EventBody.ActorStop`, which is `Notice.ActorStopped`, and maps each `ActorResult` case.
[x] `CoreActorPool.runFinish` drops the live row for every current `ActorResult` case.
[x] `CoreActorPool.postStopUnlessCancelled` posts `Notice.ActorStopped` unless the row token is cancelled.
[x] `ActorLive.resultOf` in `src/Shared/ActorLive.fs` maps `ActorSucceeded`, `ActorQuery`, `ActorFailed`, and `ActorCancelled` to `CmdLastResult`. The chip comes from runnable node text.

#### Admin tool on this branch

[x] `AdminTool.runRegisteredTool` in `src/Server/AdminTool.fs` returns `AdminReport`. A missing name returns `{ ok = false; detail = "Admin tool: none." }`. A scope `Error` returns that sentence and does not call `runTool`.
[x] `AdminRegistry.tools` lists `GitLock.gitStatusTool`, then `GitLock.clearGitLockTool`. `AdminRegistry.runRegisteredTool` forwards to `AdminTool.runRegisteredTool`. `listRegisteredTools` returns the name and description list.
[x] `Api.postAdminTool` decodes `AdminToolRequest`, loads the graph with `CoreDoor.graphAtEvent`, and returns the JSON of `AdminRegistry.runRegisteredTool`.
[x] `Api.getAdminTools` returns the JSON of `AdminRegistry.listRegisteredTools`.
[x] `registerSaveRoutes` maps `GET /ambit/admin-tools` through `Auth.IsAuthenticated` and `POST /ambit/admin-tool` through `withAdmittedChanges`.
[x] `AdminReport`, `AdminToolInfo`, and `AdminToolRequest` live in `src/Shared/ServerCapabilities.fs` with their codecs.

#### Git lock

[x] `GitLock.runClearGitLock` returns the live sentence when `osGitProcessLive` is true. Otherwise `GitRun.withCallGate` reads `GitRun.callInFlight` and calls `clearIdle` in that same call.
[x] `GitLock.gitStatusTool` and `GitLock.clearGitLockTool` share `workspaceTreeScope`. `runTool` returns `AdminReport`.
[x] `GitRun.withCallGate` is the gate around the in-flight count. `gitExec` and `gitCapture` call `noteCallStart` and `noteCallFinish`.

#### Tests

[x] `tests/Server.Tests/GitLockTests.fs` calls `AdminRegistry.runRegisteredTool` and `AdminRegistry.listRegisteredTools`. The four fact names are ``git status names the lock file and no live git process``, ``clear stale lock deletes the lock and logs that it was cleared as stale``, ``clear lock leaves the file when a git call is in flight``, and ``a refused admin tool run changes nothing``.

### Reference

[x] [Ticket rules](plan/context/ticket-rules.md) are the rules for this file.
[x] [Size limit](plan/context/size-limit.md) is 8 source files and 4 tests.
[x] Map section 2 is `plan/admin-tools/map.md`.

## Do not load

[ ] Closed: `src/Server/GitLock.fs` and `src/Shared/dotnet/GitRun.fs`. This build keeps both.
[ ] Closed: `src/Server/RouteRegistration.fs`, `src/Shared/ServerCapabilities.fs`, and `src/Server/Gambol.Server.fsproj`.
[ ] Closed: `src/Server/Core/CoreMailboxActors.fs`. Run for `test`, `ai`, and a query stays there.
[ ] Closed: `src/Server/Core/CoreActorNames.fs`.
[ ] Closed: `src/Server/Core/CoreMailboxLoop.fs` beyond `scheduleActorOrder`.
[ ] Closed: the Browser. [02 — Run an admin tool on the focused Node](plan/admin-tools/issues/02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md) places the actor from the client.
[ ] Closed: `GitSave.commitAll`, Workspace push and pull, and `DailyGitSave`.

## This build

### Kept

[x] `GitRun.noteCallStart`, `GitRun.noteCallFinish`, `GitRun.callInFlight`, and `GitRun.withCallGate`.
[x] `GitLock.workspaceTreeScope`, `GitLock.osGitProcessLive`, `GitLock.runGitStatus`, and `GitLock.runClearGitLock`.
[x] `AdminRegistry.tools` and `AdminRegistry.listRegisteredTools`.
[x] `GET /ambit/admin-tools` and the `POST /ambit/admin-tool` registration.
[x] `AdminToolRequest`, `AdminToolInfo`, and `AdminReport`.
[x] The four fact names in `GitLockTests.fs`.

### Changed

[x] `AdminTool` runs the handler as an `ActorFunction`.
[x] `Api.postAdminTool` places `Order.StartActor`.
[x] `ActorResult` gains `ActorReport of string`.
[x] `ActorLive.resultOf` shows `ActorReport`.

### Removed

[x] `AdminTool.runRegisteredTool` and `AdminRegistry.runRegisteredTool`.
[x] The `CoreDoor.graphAtEvent` load in `Api.postAdminTool`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Expand `ActorResult` in `src/Shared/History.fs`. Add `| ActorReport of string` after `| ActorFailed of string`.
3. [x] Expand `encodeActorResult`, `decodeActorResultTag`, `actorResultFrom`, and `encodeActorStopped` in `src/Shared/EventJson.fs`. The result tag is `report`. `encodeActorStopped` adds `message` for an `ActorReport`, the same field `ActorFailed` uses. `actorResultFrom` maps `report` to `ActorReport`. An empty message decodes as `""`.
4. [x] Expand `CoreEventDispatch.actorStop` in `src/Server/Core/CoreEventDispatch.fs`. `ActorReport detail` stores `ActorReport detail`.
5. [x] Expand the `CoreActorPool.runFinish` match in `src/Server/Core/CoreActorPool.fs`. `ActorReport _` drops the live row with the other results.
6. [x] Change `resultOf` in `src/Shared/ActorLive.fs`. `ActorReport detail` returns `CmdLastResult.Detail (chip, detail)`. `chip` is `displayLabel` when that label exists. Otherwise `chip` is `Some event.commandName` when `commandName` is non-empty. Otherwise `chip` is `None`.
7. [x] Change `src/Server/AdminTool.fs`. Add `apply` and `actorOrder`. `apply` takes the tool list, `dataDir`, the graph, the node id, and the tool name, and returns `ActorResult`. A missing name returns `ActorFailed "Admin tool: none."`. A scope `Error` returns `ActorFailed` of that sentence and does not call `runTool`. `ok` true returns `ActorReport` of `detail`. `ok` false returns `ActorFailed` of `detail`. `actorOrder` takes the tool list, `dataDir`, the tool name, and the node id. A missing name returns `Error "Admin tool: none."`. A known name returns `Ok` of an `ActorOrder`. The function closes over the tool list, `dataDir`, the node id, and the tool name, and calls `apply` with `run.getGraph ()`. `actorName` is the tool name. `actorNodeId` is the node id. Remove `runRegisteredTool`.
8. [x] Change `src/Server/AdminRegistry.fs`. `apply dataDir graph nodeId toolName` and `actorOrder dataDir toolName nodeId` pass `tools` into `AdminTool`. Remove `runRegisteredTool`. Keep `tools` and `listRegisteredTools`.
9. [x] Change `postAdminTool` in `src/Server/Api.fs`. A decode error returns `AdminReport` `{ ok = false; detail = "Admin tool request failed." }`. `AdminRegistry.actorOrder dataDir toolName nodeId` returning `Error detail` returns `{ ok = false; detail = detail }`. `Ok order` posts `MailboxHost.postActorOrder handle.host handle.caller order`. `Ok` returns `{ ok = true; detail = "" }`. `Error detail` returns `{ ok = false; detail = detail }`. `getAdminTools` stays. The actor reads the graph through `getGraph`.
10. [x] Change `tests/Server.Tests/GitLockTests.fs`. The four facts call `AdminRegistry.apply` on a temp data directory. The list fact still calls `AdminRegistry.listRegisteredTools`. The missing-tool fact calls `AdminRegistry.actorOrder` and asserts `Error "Admin tool: none."`.

## Outputs

### Source

[x] `src/Shared/History.fs`
[x] `src/Shared/EventJson.fs`
[x] `src/Server/Core/CoreEventDispatch.fs`
[x] `src/Server/Core/CoreActorPool.fs`
[x] `src/Shared/ActorLive.fs`
[x] `src/Server/AdminTool.fs`
[x] `src/Server/AdminRegistry.fs`
[x] `src/Server/Api.fs`

### Tests

[x] `tests/Server.Tests/GitLockTests.fs` — ``git status names the lock file and no live git process``
[x] ``git status names the lock file and no live git process`` observes `AdminRegistry.listRegisteredTools` and `AdminRegistry.apply` for `Git status`. The result is `ActorReport "Git lock: index.lock. Git process: none."`. The lock file stays on disk.
[x] ``git status names the lock file and no live git process`` encodes an `Ev` whose body is `EventBody.ActorStop` of that `ActorReport` with `EventJson.encode`, decodes it with `Decode.fromString EventJson.decode`, and reads the same sentence.
[x] ``git status names the lock file and no live git process`` builds a named Workspace `life` with `.git/index.lock`. The list names are `Git status`, then `Clear git lock`. The descriptions are `Names each git lock file and whether a git process is live.` and `Removes git lock files when no git process is live.`
[x] `tests/Server.Tests/GitLockTests.fs` — ``clear stale lock deletes the lock and logs that it was cleared as stale``
[x] ``clear stale lock deletes the lock and logs that it was cleared as stale`` observes `AdminRegistry.apply` for `Clear git lock`, the lock file on disk, and `<dataDir>/SYSTEM/errors.log`.
[x] ``clear stale lock deletes the lock and logs that it was cleared as stale`` asserts the file is gone, the result is `ActorReport "Cleared stale git lock: index.lock."`, and the log contains `GIT-LOCK` and `cleared stale lock index.lock`.
[x] `tests/Server.Tests/GitLockTests.fs` — ``clear lock leaves the file when a git call is in flight``
[x] ``clear lock leaves the file when a git call is in flight`` observes `AdminRegistry.apply` for `Clear git lock`, `.git/index.lock` on disk, and `<dataDir>/SYSTEM/errors.log`.
[x] ``clear lock leaves the file when a git call is in flight`` calls `GitRun.noteCallStart` on the `life` directory, runs Clear git lock, asserts the lock file remains, asserts `ActorReport "Git process is live. Lock left in place."`, asserts the log has no `cleared stale lock` line, then calls `GitRun.noteCallFinish`.
[x] `tests/Server.Tests/GitLockTests.fs` — ``a refused admin tool run changes nothing``
[x] ``a refused admin tool run changes nothing`` observes `AdminRegistry.apply`, `AdminRegistry.actorOrder`, and the lock file on disk.
[x] ``a refused admin tool run changes nothing`` runs Clear git lock on a File Node and asserts the Workspace lock remains and the result is `ActorFailed "This tool runs on a Workspace Node."`. It runs Git status on that File Node and asserts the same result. It makes the Workspace directory a symlink to a directory outside the data directory that holds `.git/index.lock`, runs Clear git lock, asserts that outside lock remains, and asserts `ActorFailed "Path is outside the Workspace tree."`. It calls `actorOrder` for `Missing tool` and asserts `Error "Admin tool: none."` and the lock remains.

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when a scope refusal calls `runTool`.
[ ] Stop when the in-flight read and the delete leave `GitRun.withCallGate`.
[ ] Stop when Clear git lock would delete a file for a Node whose kind is not Workspace.
[ ] Stop when Clear git lock would delete a file whose path resolves outside the Workspace directory.
[ ] Stop when a fifth test would be added, or a source file beyond the Outputs list would change.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``git status names the lock file and no live git process``
  - `tests/Server.Tests`: ``clear stale lock deletes the lock and logs that it was cleared as stale``
  - `tests/Server.Tests`: ``clear lock leaves the file when a git call is in flight``
  - `tests/Server.Tests`: ``a refused admin tool run changes nothing``
[x] All executed tests pass.
[x] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
