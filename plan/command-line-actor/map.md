# Command-line actor

## 1. Problem

The owner cannot run a command from an outline node and see the output as nodes.

Run on a `>` line takes the Amble path today. The Amble path parses that line as an Amble statement on the client. See [Amble Run](../../doc/roadmap/amble-run.md) and the Run entry in [Run](../../doc/user/reference/commands/run.md).

## 2. Solution

A command-line actor is part of the Run command. Run picks it when the first character of the focus node's text is `>`. Ambit is a private MVP, and only the owner runs commands.

Run

- refuses a Workspace Node (including `ROOT`), the Workspaces Node, `SYSTEM`, `TRASH`, and Special children of `SYSTEM` a priori on both Browser and Server
- leaves Normal Nodes (including Normal children under `ROOT` or a Workspace Node), File Nodes, and Directory Nodes outside `SYSTEM` and `TRASH` runnable

The actor

- is a server actor named `CommandActor`, installed via `BootActors.command` curried with `dataDir` and a `Result`-returning process runner
- returns `ActorFailed` on an `Unparsed` or `PullingFile` document without starting a process or posting blocked `Op.SetClasses`
- sets the working directory from the focus node's enclosing directory and checks `Directory.Exists`, returning `Error` (setting cssclass `error`, no child, `ActorFailed`) when missing without throwing exceptions
- starts the program named by the first word after the `>`, with the rest of the line as arguments and no shell, via a `Result` adapter
- captures stdout and stderr interleaved in arrival order and, on process exit, replaces the `>` node's children in one atomic Change via public `ExprRun.materialise`, up to 1,000 lines plus `output truncated`
- sets cssclass `error` (styled like `.redletter`) on the `>` node and finishes with `ActorFailed` when the exit code is non-zero (keeping captured output children and adding no extra synthetic exit-code child), or clears `error` and finishes with `ActorSucceeded` on exit code 0
- kills the process tree on Cancel, leaving existing children untouched

The [Spec](spec.md) holds the stories, the decisions, and the acceptance criteria. The [Architecture](arch.md) holds the owners and seams.

## 3. Scope

In scope

- the Run choice and target guard for a `>` line
- the actor that runs the command and replaces children on exit
- the user and current docs for that behavior

Out of scope

- the Amble `=` and `?` paths in [22 — Run sends = lines to Amble](../online-search/issues/22-run-sends-equals-lines-to-amble.md)
- edits to the Roadmap
- the AMBLE language expanding to encompass exec
