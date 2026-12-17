# Command-line actor architecture

Spec: [spec.md](spec.md)

Marks: [x] exists today. [ ] required. [o] obsolescent.

The product owner answered every open question on 2026-11-21, and the 2026-12-17 review settled the seams and error model in the Spec. This file places them in owners and seams.

## 1. Bounds

In scope: the owners that choose and guard the target node, wire `CommandActor` through `BootActors`, resolve the working directory, run the process, replace children on exit, and style `.error`.

Out of scope: the AMBLE exec language, live streaming mid-run, and the Amble `=` and `?` paths.

## 2. Types

[x] Command line (`src/Shared/CommandRequest.fs`). Empty when bare `>` or whitespace-only after `>`.

```fsharp
type CommandLine =
    { program: string
      arguments: string }
```

[x] Command order. Reuses `ActorStart` (`src/Shared/History.fs`), becoming `Order.StartActor` of `ActorOrder` on the server. No new `CoreMsg`, `Order` case, wire type, or HTTP endpoint.

[ ] Boot command actor (`src/Server/GrokBotSettings.fs`). Extends `BootActors` with `command`, curried at composition time with `dataDir` and the process runner so Core never touches `dataDir` or `System.Diagnostics.Process`.

```fsharp
type BootActors =
    { keys: AiKeySet
      repos: AiRepo list
      grok: GrokBotBinding
      search: Gambol.Shared.ActorFunction
      command: NodeId -> NodeId -> Gambol.Shared.ActorFunction }
```

[ ] Process runner (`src/Server/CommandActor.fs`). `Result`-based seam; no exceptions escape `Directory.Exists` or `Process.Start`.

```fsharp
type CommandRunSpec =
    { program: string
      arguments: string
      workingDirectory: string
      maxOutputLines: int
      cancelToken: System.Threading.CancellationToken }

type CommandRunOutput =
    { lines: string list
      truncated: bool
      exitCode: int }

type CommandRunner = CommandRunSpec -> Async<Result<CommandRunOutput, string>>
```

## 3. Interfaces

### Run target guard

[ ] `CommandRequest.isAllowedRunTarget : Graph -> NodeId -> bool`
[ ] `CommandRequest.runTargetError : Graph -> NodeId -> Result<unit, string>`
[ ] True only when the target node is allowed under the same protected set as `NodeRenameOps.isRenameAllowed` (`src/Shared/DocumentPathMove.fs`): refuses a Workspace Node (`Special Workspace`, including `ROOT`), the Workspaces Node (`Graph.workspacesId`), `SYSTEM` (`Graph.systemId`), `TRASH` (`Graph.trashId`), and Special children of `SYSTEM` (`Graph.isSpecialSystemDirectoryMember`).
[ ] Applied a priori on both Browser (`execRunOp` / `execCommandLine` in `src/Client/Commands.fs`) and Server (`CoreMailboxActors.admittedQueue`). Refusal produces `Error` and posts no `ActorStart`.

### Run text test and parse

[x] `CommandRequest.isCommandLineText : string -> bool` — true when `text.[0] = '>'` (no leading-whitespace trim).
[x] `CommandRequest.tryCommandLine : string -> CommandLine option` — skips optional whitespace after `>`, takes first word as `program` and trimmed remainder as `arguments`, returns `None` for bare `>` or whitespace-only after `>`.
[x] `CommandRequest.isQueryText : string -> bool` — excludes `isCommandText` and `isCommandLineText`, so `>` wins over `=`.
[x] `CommandRequest.tryCommandLineStart : Graph -> SiteMap -> NodeId -> NodeId -> EventId -> ActorStart option` — builds `ActorStart` when `tryCommandLine` succeeds; updated to return `None` if `isAllowedRunTarget` is false.

### `CommandActor`

[ ] `CommandActor.functionActorAt : string -> CommandRunner -> NodeId -> NodeId -> ActorFunction`
[ ] `CommandActor.resolveWorkingDirectory : string -> Graph -> NodeId -> Result<string, string>`
[ ] Checks `DocumentPartition.isMemberOfInaccessibleDocument` first. When true, skips process launch and skips `Op.SetClasses` (which `History.fs` blocks on inaccessible documents), finishing with `ActorFailed` carrying the unparsed message.
[ ] Resolves working directory: walks owners via `GraphQuery.enclosing` to `NodeKind.container` (skipping `Normal` and `File` Nodes), maps `ROOT` to `dataDir` or uses `DocumentPartition.artifactDirectoryRelative` + `DocumentPersistPath.resolveUnderDataDir`, and verifies `Directory.Exists`. Missing directory returns `Error`.
[ ] When directory resolution or `CommandRunner` returns `Error msg`, sets cssclass `error` on the `>` node, leaves existing children untouched, and finishes with `ActorFailed msg`.
[ ] On process exit (`Ok output`), posts one atomic `EventBody.Change` combining child replacement (via public `ExprRun.materialise`, plus final `"output truncated"` line when `output.truncated` is true) and `Op.SetClasses` adding `"error"` on non-zero exit or removing `"error"` on zero exit.
[ ] Finishes with `ActorSucceeded` on exit code `0`, or `ActorFailed $"exit code {output.exitCode}"` on non-zero exit.
[ ] On `Async.CancellationToken` firing, kills the entire process tree (`Process.Kill(entireProcessTree = true)`), posts no child/class Change, and returns `ActorCancelled`.

### AMBLE child materialisation

[ ] `ExprRun.materialise : Graph -> NodeId -> ExprAnswer list -> Plan` (`src/Shared/ExprRun.fs`) — promoted from `private` to public so `CommandActor` converts `ExprAnswer.Text` lines to owned child nodes and replaces the target node's children using the AMBLE processor code.

### Error styling

[ ] `src/Server/wwwroot/style.css` styles `.error` identically to `.redletter` (`color: #f00;`).

## 4. Flow paths

1. Run on a focus node → Run text test and parse → Run target guard → Command order → Admitted actor queue → `CommandActor` → Unparsed check → Directory lookup and `Directory.Exists` → Process run → AMBLE child materialisation and exit `error` class Change on exit → `ActorSucceeded` / `ActorFailed`.
2. Cancel → Actor cancel in `CoreActorPool` → `Process.Kill(entireProcessTree = true)` → existing children untouched.
3. Owner scan reaches a `>` line → same flow from Run target guard and Command order with the owner node as focus and command node.

## 5. Module map

[x] Run text test and parse. File: `src/Shared/CommandRequest.fs` (`isCommandLineText`, `isScanStopText`, `isQueryText`, `tryCommandLine`, `tryCommandLineStart`). [ ] Add `isAllowedRunTarget` / `runTargetError`. Uses: `NodeRenameOps.isRenameAllowed` (`src/Shared/DocumentPathMove.fs`), `AmbleRun` (`src/Shared/AmbleRun.fs`).
[x] Run choice. File: `src/Client/Commands.fs` (`execRunOp`, `execCommandLine`, `commandLineNode`, `queueCommandLine`, `queueRunOption`). [ ] Refuse Workspace and system targets with `CmdLastResult.Error (Some "Run", ...)`. Uses: `CommandRequest`, `AmbleRun`.
[x] Actor start and pool. Files: `src/Server/Core/CoreActorPool.fs` (`startFunction`, `BootActors`), `src/Server/GrokBotSettings.fs` (`BootActors`), `src/Server/RouteRegistration.fs` (`AmbitApp.CreateBoot`). [ ] Add `BootActors.command` curried with `dataDir` and the production `CommandRunner`. Actor pattern reference: [Actors](../../doc/current/actors.md).
[x] Admitted actor queue. File: `src/Server/Core/CoreMailboxActors.fs` (`admittedQueue`, `queueAdmittedFocus`). [ ] Add a `>` branch beside `SearchActor.isQueryRequest` checking `CommandRequest.isCommandLineText` and `CommandRequest.isAllowedRunTarget`, calling `queueAdmittedFocus install.command "command"`. Pattern: [Query Actor](../../doc/current/query-actor.md).
[ ] `CommandActor`, Directory lookup, Process run, Exit mark. File: `src/Server/CommandActor.fs`. Uses: `CommandRequest`, `DocumentPartition.isMemberOfInaccessibleDocument`, `DocumentPartition.artifactDirectoryRelative`, `GraphQuery.enclosing`, `DocumentPersistPath.resolveUnderDataDir`, `ProcessExec.startInfo`, `ExprRun.materialise`, `CssClass`.
[x] AMBLE child materialisation. File: `src/Shared/ExprRun.fs`. [ ] Make `materialise` public.
[ ] Error styling. File: `src/Server/wwwroot/style.css` (`.redletter, .error { color: #f00; }`).

## 6. Seams

[x] Run choice and `CommandRequest`. `tests/Shared.Tests/CommandRequestTests.fs` and `tests/Shared.Tests/AmbleRunTests.fs` cross target guard, `>`, `=`, and owner scan.
[ ] `CommandActor` and `CommandRunner`. `tests/Server.Tests/CommandActorTests.fs` tests directory lookup, missing directory, unparsed target, launch failure, output cap, interleaved stdout/stderr, non-zero exit + `.error` class, re-run replacement, and process-tree cancel via fake `CommandRunner`, plus live-actor refusal through `CoreMailboxActors`.

## 7. Slicing strategy

`tracer-cut`. The tickets in `issues/` order the slices as listed in [slices.md](slices.md).

## 8. Open questions

None. See the Spec.
