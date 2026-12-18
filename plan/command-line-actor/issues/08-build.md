Check: pass

# 08 — Run refuses a Workspace Node or system folder

Ticket: [08 — Run refuses a Workspace Node or system folder](08-run-refuses-workspace-or-system-folder.md)

Handoff to [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md):

- `GraphQuery.isWorkspaceOrSystemNode` in `src/Shared/GraphQuery.fs` is the single definition for `ROOT`, `Workspaces`, `SYSTEM`, `TRASH`, a Special child of `SYSTEM`, and any `Special Workspace` Node, shared by `NodeRenameOps.isRenameAllowed` in `src/Shared/DocumentPathMove.fs` and `CommandRequest.isAllowedRunTarget` in `src/Shared/CommandRequest.fs`.
- `CommandRequest.tryCommandLineStart`, `CommandRequest.tryQueryStart`, and `CommandRequest.tryStart` refuse disallowed targets, while `CommandRequest.commandLineNodeOnOwnerPath` locates the active `>` Node and `CommandRequest.runTargetError` provides `"cannot run on a workspace or system folder"` for Browser errors in `src/Client/Commands.fs`.
- `CoreMailboxActors.replyClientRequest` in `src/Server/Core/CoreMailboxActors.fs` checks both `focusId` and `runDefinitionId` through `CommandRequest.runTargetError` inside `whenAdmitted` before `admittedQueue`, so inadmitted authorities still receive `CoreAuth.refuse`, absent targets still receive `"unknown actor"`, and adding the `>` dispatch branch for 02 — The actor runs the command in the node directory stays protected.
