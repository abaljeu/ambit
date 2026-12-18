Check: pass

# 08 — Run refuses a Workspace Node or system folder

Ticket: [08 — Run refuses a Workspace Node or system folder](08-run-refuses-workspace-or-system-folder.md)

Spec: [Command-line actor](../spec.md)

Arch: [Command-line actor architecture](../arch.md)

Review: [08 — Review](08-review.md)

## 1. Protected Workspace and system predicate

[x] `GraphQuery.isWorkspaceOrSystemNode` in `src/Shared/GraphQuery.fs` defines the protected set (`ROOT`, `Workspaces`, `SYSTEM`, `TRASH`, a Special child of `SYSTEM`, and any `Special Workspace` Node).
[x] `NodeRenameOps.isRenameAllowed` in `src/Shared/DocumentPathMove.fs` and `CommandRequest.isAllowedRunTarget` in `src/Shared/CommandRequest.fs` share `GraphQuery.isWorkspaceOrSystemNode` instead of duplicating the match.

## 2. Scan-stop and start guards

[x] `CommandRequest.matchesNodeText` and `CommandRequest.isAllowedMatchingNode` in `src/Shared/CommandRequest.fs` remove the duplicated node-text and guard checks across `actorNodeOnOwnerPath`, `commandLineNodeOnOwnerPath`, `isAmbleScanStop`, `tryQueryStart`, and `tryCommandLineStart`.
[x] `runError` and `scanStopTargetError` in `src/Client/Commands.fs` remove the duplicated `CmdLastResult.Error` record literal and keep `execCommandLine`, `execRunAfterCommand`, and `execRunOp` at 30 lines or fewer with at most 3 parameters.
[x] `requestTargetError` in `src/Server/Core/CoreMailboxActors.fs` checks both `focusId` and `runDefinitionId` inside `whenAdmitted` before `admittedQueue`.

## 3. Tests

[x] `scripts/agent-test.sh` passed 7/7 in `QueryActorTests` and 53/53 in `CommandRequestTests|DocumentPathMoveTests|GraphQueryTests`.
[x] `dotnet build src/Client/Gambol.Client.fsproj` succeeded with 0 warnings and 0 errors.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] `matchesNodeText` is 9 lines (lines 118-126) and `isAllowedMatchingNode` is 8 lines (lines 127-134) in `src/Shared/CommandRequest.fs`.

## 5. Next

[x] The ticket Status is `review`.
