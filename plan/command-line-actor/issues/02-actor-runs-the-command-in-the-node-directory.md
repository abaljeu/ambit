# 02 — The actor runs the command in the node directory
**Status**: refactor
One job: `CommandActor` starts the program named by the first word after the `>`, with the rest of the line as arguments and no shell, in the focus node's enclosing directory on the server, returning `Error` (with no exceptions) on missing directories, launch failures, or unparsed documents. The job comes from the Command and Directory criteria in [spec](../spec.md).

Type: coding
Blockers: [01 — Run picks the command-line actor](01-run-picks-the-command-line-actor.md), [08 — Run refuses a Workspace Node or system folder](08-run-refuses-workspace-or-system-folder.md)

## Inputs

### Working

[x] `src/Server/GrokBotSettings.fs`: `BootActors` holds `keys`, `repos`, `grok`, and `search`.
[x] `src/Server/RouteRegistration.fs`: `AmbitApp.CreateBoot` constructs `BootActors` with `dataDir` in scope (`let dataDir = this.DataDir`).
[x] `tests/Server.Tests/AskCancelHarness.fs`: `createHost` constructs `BootActors` for `CoreActorPool.createWithInstall`.
[x] `src/Server/Core/CoreMailboxActors.fs`: `admittedQueue` dispatches `?test`, `?ai`, and `SearchActor.isQueryRequest` via `queueAdmittedFocus`; `MailboxContext` does not hold `dataDir`.
[x] `src/Server/Gambol.Server.fsproj`: lists server files in F# compile order (`SearchActor.fs` sits before `CoreMailboxActors.fs`).
[x] `src/Server/SearchActor.fs`: `queryActorBody` and `functionActorAt` show the `ActorFunction` pattern.
[x] `src/Shared/DocumentPartition.fs`: `isMemberOfInaccessibleDocument` checks `Unparsed` or `PullingFile` membership; `artifactDirectoryRelative` resolves Workspace and Directory disk-relative paths.
[x] `src/Shared/GraphQuery.fs`: `enclosing` walks up `ownerParentByChild` (unlike `enclosingContainer`, which stops at `File`).
[x] `src/Shared/History.fs`: `Op` defines the unparsed-document refusal wording (`"operation cannot modify an unparsed document; parse it first"` and owning directory/workspace wording).
[x] `src/Server/DocumentPersistPath.fs`: `resolveUnderDataDir` resolves a DataDir-relative path safely under `dataDir`, and `dataDirBase` normalizes `dataDir`.
[x] `src/Shared/dotnet/ProcessExec.fs`: `startInfo` constructs no-shell redirected `ProcessStartInfo`.
[x] `src/Shared/CssClass.fs`: `CssClass.toList`, `CssClass.ofList`, and `CssClass.contains` manipulate `CssClasses`.
[x] `src/Server/wwwroot/style.css`: defines `.redletter { color: #f00; }` with no `.error` rule yet.

### Reference

[x] [Actors](../../../doc/current/actors.md)
[x] [Deploying to Azure](../../../doc/reference/deploy-azure.md)
[x] [Persistence model](../../../doc/current/persistence-model.md)
[x] [Workspace local mapping](../../../doc/current/workspace-local-mapping.md)
[x] [GLOSSARY.md](../../../GLOSSARY.md)

## Do not load

[ ] The Amble `=` and `?` paths.
[ ] Child building from stdout. That is [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md).

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] In `src/Server/GrokBotSettings.fs`, extend `BootActors` with `command: NodeId -> NodeId -> Gambol.Shared.ActorFunction`. Wire it in `src/Server/RouteRegistration.fs` (`AmbitApp.CreateBoot`) curried with `dataDir` and the production `CommandRunner`, and update `tests/Server.Tests/AskCancelHarness.fs` (`createHost`).
3. [x] Add `src/Server/CommandActor.fs` (and compile it in `src/Server/Gambol.Server.fsproj` before `Core/CoreMailboxActors.fs`) defining `CommandRunSpec`, `CommandRunOutput`, `CommandRunner`, `resolveWorkingDirectory`, `productionRunner`, and `functionActorAt`.
4. [x] In `CoreMailboxActors.admittedQueue` (`src/Server/Core/CoreMailboxActors.fs`), add a branch beside `SearchActor.isQueryRequest` checking `CommandRequest.isCommandLineText` (when `BootActors.command` is installed) and queuing `queueAdmittedFocus install.command "command"` as `Order.StartActor`, with no new `CoreMsg` or `Order` case. Live-actor refusal uses `CoreActorPool.admitFunctionStart`.
5. [x] In `CommandActor`, reject an `Unparsed` or `PullingFile` start node via `DocumentPartition.isMemberOfInaccessibleDocument`: start no process, post no `Op.SetClasses` (which `History.fs` blocks on inaccessible documents), and finish with `ActorFailed`.
6. [x] Implement `resolveWorkingDirectory`: walk owners via `GraphQuery.enclosing` for `NodeKind.container` (skipping `Normal` and `File` Nodes), map `Graph.rootId` to `DataDir` and `Special (Workspace | Directory)` via `DocumentPartition.artifactDirectoryRelative` + `DocumentPersistPath.resolveUnderDataDir`, and check `Directory.Exists` returning `Result.Error` with no exceptions thrown.
7. [x] Wrap `ProcessExec.startInfo` + `Process.Start` in a `Result` adapter (`productionRunner`) returning `Error` when launch fails. When directory check or launch returns `Error msg`, post `Op.SetClasses` adding `"error"` on the `>` node, add no child, and finish with `ActorFailed msg`.
8. [x] In `src/Server/wwwroot/style.css`, style `.error` alongside `.redletter` (`color: #f00;`).

## Outputs

[x] `src/Server/CommandActor.fs`, `src/Server/Gambol.Server.fsproj`, `src/Server/GrokBotSettings.fs`, `src/Server/RouteRegistration.fs`, `src/Server/Core/CoreMailboxActors.fs`, `src/Server/wwwroot/style.css`, `tests/Server.Tests/AskCancelHarness.fs`.
[x] `tests/Server.Tests/CommandActorTests.fs`: tests using a fake `CommandRunner` covering directory resolution (`ROOT`, `Workspace`, `Directory`, `File` inside `Directory`, `Normal` node), missing directory `Error` -> `.error` class + `ActorFailed`, launch `Error` -> `.error` class + `ActorFailed`, and `Unparsed` target -> `ActorFailed` with no process launch and no `SetClasses`.

## Stop when

[ ] Rewrite `02-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The edit changes a decision in the Spec.
[ ] The edit invents a hosting or path model.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names. The tests are named in Outputs.
[x] All executed tests pass.
[x] Rewrite `02-build.md` with the present line. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
