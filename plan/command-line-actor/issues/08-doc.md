# 08 — Run refuses a Workspace Node or system folder

Status is `try`.

## 1. Current

[[../../../doc/current/browser.md]]

[x] Commands: `GraphQuery.isWorkspaceOrSystemNode` in `src/Shared/GraphQuery.fs` (shared with `NodeRenameOps.isRenameAllowed` in `src/Shared/DocumentPathMove.fs`), `CommandRequest.isAllowedRunTarget`, `CommandRequest.runTargetError`, and `CommandRequest.commandLineNodeOnOwnerPath` in `src/Shared/CommandRequest.fs`, Browser refusal in `src/Client/Commands.fs`, and Server refusal in `CoreMailboxActors.replyClientRequest` (`src/Server/Core/CoreMailboxActors.fs`) storing no lifecycle row.

## 2. User

[[../../../doc/user/reference/commands/run.md]]

[x] Run: refuses a Workspace Node (including `ROOT`), the Workspaces Node, `SYSTEM`, `TRASH`, and Special children of `SYSTEM` directly and on owner scans, while keeping Normal Nodes (including under `ROOT` or a Workspace Node), File Nodes, and Directory Nodes outside `SYSTEM` and `TRASH` runnable.

## 3. Found elsewhere

No findings.
