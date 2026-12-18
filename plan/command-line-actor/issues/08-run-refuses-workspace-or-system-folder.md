# 08 — Run refuses a Workspace Node or system folder
**Status**: document
One job: Run on the Browser and the Server a priori refuses a Workspace Node (including `ROOT`), the Workspaces Node, `SYSTEM`, `TRASH`, or a Special child of `SYSTEM`, while keeping Normal Nodes (including Normal children under `ROOT` or a Workspace Node), File Nodes, and Directory Nodes (outside `SYSTEM` and `TRASH`) runnable. The job comes from the Pick criteria in [spec](../spec.md).

Type: coding
Blockers: [01 — Run picks the command-line actor](01-run-picks-the-command-line-actor.md)

## Inputs

### Working

[x] `src/Shared/DocumentPathMove.fs`: `NodeRenameOps.isRenameAllowed` returns false for `Graph.rootId`, `Graph.isSystemFolderNode`, `Graph.isSpecialSystemDirectoryMember`, and `Special Workspace`. `DocumentPathMove.fs` compiles after `CommandRequest.fs` in `src/Shared/Gambol.Shared.fsproj`, while `src/Shared/GraphQuery.fs` and `src/Shared/GraphBuild.fs` compile before both.
[x] `src/Shared/CommandRequest.fs`: `tryCommandLineStart`, `tryQueryStart`, and `tryStart` build `ActorStart` without checking `isAllowedRunTarget`.
[x] `src/Client/Commands.fs`: `execRunOp`, `execCommandLine`, `commandLineNode`, `execRunAfterCommand`, and `execAmbleRunOp` run without checking whether the target Node is a Workspace Node, the Workspaces Node, `SYSTEM`, `TRASH`, or a Special child of `SYSTEM`. `execCommandLine` currently treats `tryCommandLineStart` returning `None` as a bare-`>` silent no-op.
[x] `src/Server/Core/CoreMailboxActors.fs`: `admittedQueue` and `replyClientRequest` match `?test`, `?ai`, and `SearchActor.isQueryRequest`, replying `"unknown actor"` otherwise without refusing Workspace or system targets a priori.
[x] `tests/Shared.Tests/CommandRequestTests.fs`: test ``owner scan stops at a > line and that line starts the command`` currently expects `tryCommandLineStart` to succeed on `Special Workspace` alongside `File` and `Directory`.

### Reference

[x] `src/Client/UpdateRename.fs`: `NodeRenameOps.isRenameAllowed` refusal pattern returning `CmdLastResult.Error`.
[x] [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md): depends on this refusal guard before `CommandActor` dispatch.

## Do not load

[ ] `src/Server/CommandActor.fs` and process execution (that belongs to 02 — The actor runs the command in the node directory).
[ ] `src/Shared/ExprRun.fs` (child materialisation belongs to [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md)).

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] In `src/Shared/GraphQuery.fs` (or shared beside `GraphBuild`), expose the protected Workspace/system predicate (`ROOT`, `Special Workspace`, `Graph.isSystemFolderNode`, and `Graph.isSpecialSystemDirectoryMember`) and call it from `NodeRenameOps.isRenameAllowed` in `src/Shared/DocumentPathMove.fs` so both share one definition.
3. [x] In `src/Shared/CommandRequest.fs`, add `isAllowedRunTarget : Graph -> NodeId -> bool` and `runTargetError : Graph -> NodeId -> Result<unit, string>`. Update `tryCommandLineStart` (and `tryQueryStart` / `tryStart`) so a refused target returns `None` / `Error`, distinguishing a refused target from a bare `>` no-op.
4. [x] In `src/Client/Commands.fs`, check `runTargetError` for the resolved Run target in `execCommandLine` and `execRunOp` / `execRunAfterCommand`. When refused, post nothing and store `CmdLastResult.Error (Some "Run", msg)`.
5. [x] In `src/Server/Core/CoreMailboxActors.fs`, check `CommandRequest.runTargetError` in `admittedQueue` / `replyClientRequest` (before queuing `?test`, `?ai`, `query`, or later `command`) so the Server refuses a Workspace Node, the Workspaces Node, `SYSTEM`, `TRASH`, or a Special child of `SYSTEM` with `Error msg` and stores no lifecycle row.
6. [x] Update `tests/Shared.Tests/CommandRequestTests.fs` so `Special Workspace`, `ROOT`, `Workspaces`, `SYSTEM`, `TRASH`, and a Special child of `SYSTEM` are refused, while Normal Nodes (including Normal children of `ROOT` and a Workspace Node), `File` Nodes, and `Directory` Nodes outside `SYSTEM` and `TRASH` are allowed.

## Outputs

[x] `src/Shared/GraphQuery.fs`, `src/Shared/DocumentPathMove.fs`, `src/Shared/CommandRequest.fs`, `src/Client/Commands.fs`, `src/Server/Core/CoreMailboxActors.fs`.
[x] `tests/Shared.Tests/CommandRequestTests.fs`: ``runTargetError refuses Workspace and system folders and allows Normal, File, and Directory`` observes `isAllowedRunTarget`, `runTargetError`, and `tryCommandLineStart`.
[x] `tests/Shared.Tests/CommandRequestTests.fs`: ``owner scan stops at a > line and that line starts the command`` checks `File` and `Directory` Nodes start and `Workspace` is refused.
[x] `tests/Server.Tests/QueryActorTests.fs`: ``posted ActorStart on Workspace or SYSTEM is refused with no lifecycle row`` observes `CoreMailboxApi.postEvents` refusing `ActorStart` on `ROOT`, a `Workspace` Node, and `SYSTEM`.

## Stop when

[ ] Rewrite `08-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The edit changes a decision in the Spec.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``runTargetError refuses Workspace and system folders and allows Normal, File, and Directory``
  - `tests/Shared.Tests`: ``owner scan stops at a > line and that line starts the command``
  - `tests/Server.Tests`: ``posted ActorStart on Workspace or SYSTEM is refused with no lifecycle row``
[x] All executed tests pass.
[x] Rewrite `08-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
