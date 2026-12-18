# 08 — Run refuses a Workspace Node or system folder

Ticket: [[08-run-refuses-workspace-or-system-folder.md]]
Spec: [[../spec.md]]
Arch: [[../arch.md]]

The range is the net diff against `staging`, including the build and the refactor. `GraphQuery.isWorkspaceOrSystemNode` defines the protected set once for `NodeRenameOps.isRenameAllowed` and `CommandRequest.isAllowedRunTarget`. Both Browser Run (`src/Client/Commands.fs`) and Server `CoreMailboxActors.replyClientRequest` refuse a Workspace Node (including `ROOT`), the Workspaces Node, `SYSTEM`, `TRASH`, and a Special child of `SYSTEM` before posting an `ActorStart` or queuing an `ActorOrder`, while keeping Normal Nodes (including Normal children under `ROOT` or a Workspace Node), File Nodes, and Directory Nodes outside `SYSTEM` and `TRASH` runnable.

## 1. Standards

1. No findings. `python3 scripts/standards-scan.py --diff origin/staging` exited 0 with no `LONG`, `TAB`, `MUTABLE`, `BARE_ID`, `PHRASE`, or `FILE` hits. Every added or modified function stays at 32 lines or fewer (`GraphQuery.isWorkspaceOrSystemNode` 8 lines, `NodeRenameOps.isRenameAllowed` 4 lines, `CommandRequest.isAllowedRunTarget` 3 lines, `CommandRequest.runTargetError` 6 lines, `CommandRequest.matchesNodeText` 9 lines, `CommandRequest.isAllowedMatchingNode` 8 lines, `CommandRequest.commandLineNodeOnOwnerPath` 12 lines, `CommandRequest.tryStart` 32 lines, `CommandRequest.tryQueryStart` 12 lines, `CommandRequest.tryCommandLineStart` 17 lines, `runError` 9 lines, `scanStopTargetError` 11 lines, `execCommandLine` 18 lines, `execRunAfterCommand` 30 lines, `execRunOp` 20 lines in `src/Client/Commands.fs`, `requestTargetError` 10 lines and `replyClientRequest` 22 lines in `src/Server/Core/CoreMailboxActors.fs`). Duplicated node-text/guard logic is consolidated into `matchesNodeText`, `isAllowedMatchingNode`, `runError`, and `GraphQuery.isWorkspaceOrSystemNode`.

## 2. Spec

1. **Protected targets.** `GraphQuery.isWorkspaceOrSystemNode` returns true for `GraphBuild.rootId` (`ROOT`), `GraphBuild.isSystemFolderNode` (`Workspaces`, `SYSTEM`, `TRASH`), `GraphBuild.isSpecialSystemDirectoryMember` (Special child of `SYSTEM`), and any `Special Workspace` Node, matching `NodeRenameOps.isRenameAllowed`.
2. **Allowed targets.** `CommandRequest.isAllowedRunTarget` and `CommandRequest.runTargetError` allow Normal Nodes (including Normal children directly under `ROOT` or a Workspace Node), File Nodes, and Directory Nodes outside `SYSTEM` and `TRASH`, and return allowed for an absent `NodeId` so Server requests with unknown ids still fall through to `"unknown actor"`.
3. **Browser guards.** `execRunOp`, `execCommandLine`, and `execRunAfterCommand` in `src/Client/Commands.fs` check `CommandRequest.runTargetError` on both Focus and resolved owner-scan stops (`>` and non-`>` stops via `scanStopTargetError`), storing `CmdLastResult.Error (Some "Run", "cannot run on a workspace or system folder")` without calling `queueRun` or `execAmbleRunOp`, while keeping a bare `>` on an allowed Node as a silent no-op.
4. **Server guards.** `CoreMailboxActors.replyClientRequest` in `src/Server/Core/CoreMailboxActors.fs` checks `focusId` and `runDefinitionId` through `CommandRequest.runTargetError` inside `whenAdmitted` before `admittedQueue`, returning `"cannot run on a workspace or system folder"` for admitted callers with zero `ActorStart`, `Order.StartActor`, or `ActorStop` rows while still rejecting blank authorities with `CoreAuth.refuse`.
5. No Missing, Partial, Wrong, Extra, or Unnamed finding.

## 3. Arch

1. No findings. The changes satisfy Run target guard, Run text test and parse, Flow paths, and Module map in Arch: `GraphQuery.isWorkspaceOrSystemNode` (`src/Shared/GraphQuery.fs`) feeds `NodeRenameOps.isRenameAllowed` (`src/Shared/DocumentPathMove.fs`) and `CommandRequest` (`src/Shared/CommandRequest.fs`); `execRunOp`, `execCommandLine`, and `execRunAfterCommand` (`src/Client/Commands.fs`) enforce the guard on Browser; `CoreMailboxActors.replyClientRequest` (`src/Server/Core/CoreMailboxActors.fs`) enforces it on Server before `admittedQueue` without touching `Order.StartActor` (`SearchActor`) or out-of-scope files (`src/Server/CommandActor.fs` and `src/Shared/ExprRun.fs`).

## 4. Tests

1. **Suite.** `scripts/check-test.sh 113671` printed `DONE` and `/tmp/ambit-full-suite-20261218-002700.log`. The log ends `==> full suite finished`. `tests/Server.Tests` passed 843, failed 0, skipped 1. `tests/Shared.Tests` passed 1978, failed 0, skipped 4.
2. **Client build.** `dotnet build src/Client/Gambol.Client.fsproj` succeeded with 0 warnings and 0 errors.
3. **Target guard seam.** ``runTargetError refuses Workspace and system folders and allows Normal, File, and Directory`` in `tests/Shared.Tests/CommandRequestTests.fs` checks `CommandRequest.isAllowedRunTarget`, `CommandRequest.runTargetError`, `CommandRequest.tryCommandLineStart`, `CommandRequest.tryQueryStart`, and `CommandRequest.tryStart` against `Graph.rootId`, `Graph.workspacesId`, `Graph.systemId`, `Graph.trashId`, a Special File under `SYSTEM`, a named `Special Workspace`, Normal children under `ROOT` and a Workspace Node, a Directory Node, a File Node, and an absent `NodeId`.
4. **Owner scan seam.** ``owner scan stops at a > line and that line starts the command`` in `tests/Shared.Tests/CommandRequestTests.fs` checks `CommandRequest.commandLineNodeOnOwnerPath`, `isAllowedRunTarget`, `runTargetError`, `tryCommandLineStart`, and `scanStopOnOwnerPath` for `File` and `Directory` (allowed) and `Special Workspace` (refused while scan-stop still sees it).
5. **Server mailbox seam.** ``posted ActorStart on Workspace or SYSTEM is refused with no lifecycle row`` in `tests/Server.Tests/QueryActorTests.fs` posts `EventBody.ActorStart` targeting `Graph.rootId`, a seeded `Special Workspace` with text `"?test hello"`, `Graph.workspacesId`, `Graph.systemId`, `Graph.trashId`, and a Special File under `SYSTEM`, asserting `Error "cannot run on a workspace or system folder"` and zero `ActorStart`, `ActorStop`, or `Order.StartActor` rows.
6. **Test helpers.** `ownerChain`, `commandStart`, `owned`, and `requireOk` in `tests/Shared.Tests/CommandRequestTests.fs`; `ModelBuilder.createNodes` in `src/Shared/ModelBuilder.fs`; `buildSiteMapFrom` in `src/Shared/ViewModelSiteMap.fs`; `hostNow`, `posted`, `queryStart`, and `requireOk` in `tests/Server.Tests/QueryActorTests.fs`; `newTempDir`, `testCaller`, and `admittedCredentials` in `tests/Server.Tests/TestBackend.fs`.

## 5. Miss

1. No findings.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

1. No findings.
