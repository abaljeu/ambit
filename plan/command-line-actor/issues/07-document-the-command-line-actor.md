# 07 — Document the command-line actor

**Status**: defined

One job: Document the command-line actor across `doc/current` and `doc/user` once target refusals, command execution, output replacement, error handling, and cancel are implemented. The job comes from [Command-line actor](../spec.md).

Type: docs
Blockers: [05 — The actor stops on Cancel](05-actor-stops-on-cancel.md)

## Notes from earlier tickets

- From [01 — Run picks the command-line actor](01-run-picks-the-command-line-actor.md): [Run](../../../doc/user/reference/commands/run.md) states that Run posts the command-line actor for a first-character `>` line (with optional whitespace after `>`) and that a bare `>`, or a `>` followed only by whitespace, does nothing.
- From [08 — Run refuses a Workspace Node or system folder](08-run-refuses-workspace-or-system-folder.md): document that Run refuses a Workspace Node (including `ROOT`), the Workspaces Node, `SYSTEM`, `TRASH`, and Special children of `SYSTEM` a priori on both Browser and Server.
- From [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md): document `BootActors.command`, `CommandActor`, working-directory resolution under `DataDir`, `Unparsed` / `PullingFile` error handling, and no-exception `Result` errors for missing directories and launch failures.
- From [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md) and [04 — The actor handles stderr and the exit code](04-actor-handles-stderr-and-exit-code.md): document post-on-exit child replacement via `ExprRun.materialise`, the 1000-line cap + `output truncated`, interleaved stdout/stderr capture, `.error` class styling (matching `.redletter`), non-zero exit keeping output children + `ActorFailed "exit code <code>"`, and zero exit clearing `.error`.
- From 05 — The actor stops on Cancel: document process-tree kill on Cancel (leaving existing children untouched), no timeout, and live-actor refusal.
