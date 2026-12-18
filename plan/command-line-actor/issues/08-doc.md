# 08 — Run refuses a Workspace Node or system folder

Status is `try`.

## 1. Current

[[../../../doc/current/graph.md]]

[x] Workspace lifecycle: `GraphQuery.isWorkspaceOrSystemNode` shared by `NodeRenameOps.isRenameAllowed` and `CommandRequest.isAllowedRunTarget`.

[[../../../doc/current/browser.md]]

[x] Run: `CommandRequest.runTargetError` and `commandLineNodeOnOwnerPath`, plus `execRunOp`, `execCommandLine`, and `execRunAfterCommand` refusing rejected Focus and scan-stop targets before posting.

[[../../../doc/current/mailbox.md]]

[x] Messages: `CoreMailboxActors.replyClientRequest` refusing rejected `focusId` and `runDefinitionId` targets after caller admission with no stored row.

## 2. User

[[../../../doc/user/reference/commands/run.md]]

[x] Run: single-sentence `What it does` plus one checkbox per rule (`>`, `?`, `=`, Amble, Workspace/system refusal, and live-Actor refusal).

## 3. Found elsewhere

No findings.
