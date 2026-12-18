# Command-line actor

Map: [map.md](map.md)

## 1. User stories

1. Pick the actor — As a person, I want Run on a node whose text starts with `>` to start the command-line actor, so that I do not choose an actor by hand.
2. Run the command — As the owner, I want the text after the `>` to run as a program with arguments, so that a node holds a command I can run again.
3. Run in place — As a person, I want the command to run in the focus node's directory, so that relative paths in the command mean the files beside that node.
4. See the output — As a person, I want the output of the command to become child nodes of the focus node, so that I can read and edit the output as an outline.
5. Run on the server — As the owner, I want the command to run on the server, so that it runs where the server and the data are, on Azure or on a local server.

## 2. Locked decisions

Product owner, 2026-11-21, with 2026-12-17 `/grill-me` and survey updates.

### Context

[ ] Private MVP — Ambit is a private application. The owner runs and owns the server. This is an MVP.
[ ] Owner only — Only the owner runs commands. There is no permission gating.
[ ] Environment — The command sees the server environment, including App Settings environment variables. See [Secrets](../../doc/reference/secrets.md).
[ ] Part of Run — The command-line actor is part of the Run command.
[ ] Same everywhere — The local server runs the command the same way as Azure, because `Process.Start` is cross-platform.

### Trigger

[ ] Pick — When the first character of the focus node's text is `>`, Run executes the command-line actor.
[ ] First character — Leading whitespace does not count. A text with whitespace before the `>` is not a command line.
[ ] Precedence — A `>` first character wins over `=`. `> x =y` runs the command-line actor. `x=y` runs Amble as today.
[ ] Replaces — This replaces the client-side legacy Amble meaning of a `>` line.
[ ] Refused targets — Decision (Alan, 2026-12-17): Run refuses a Workspace Node (including `ROOT`), the Workspaces Node, `SYSTEM`, `TRASH`, and Special children of `SYSTEM` a priori on both Browser and Server (matching `NodeRenameOps.isRenameAllowed` in `src/Shared/DocumentPathMove.fs`). A Normal Node (including one owned by `ROOT` or a Workspace Node), a File Node, and a Directory Node outside `SYSTEM` and `TRASH` run the actor.
[ ] Unparsed target — Decision (Alan, 2026-12-17): Running on a Node inside an `Unparsed` or `PullingFile` document is an error. `CommandActor` starts no process, posts no `Op.SetClasses` (blocked on inaccessible documents by `History.fs`), and finishes with `ActorFailed` carrying the unparsed message.
[ ] Empty — A bare `>`, with no program, does nothing.
[ ] Whitespace after `>` — Decision (Alan, 2026-12-17): Optional whitespace after the `>` is skipped. `>git` and `> git` both run `git`. A `>` followed only by whitespace (`>   `) has no program and does nothing, like a bare `>`.
[ ] Owner scan — The Run code is the same for a `>` line that the owner scan of [22 — Run sends = lines to Amble](../online-search/issues/22-run-sends-equals-lines-to-amble.md) reaches. It runs the command like a focused line and applies the same target guard to the resolved Run target node.
[ ] Start path — Run posts an order to a new server actor named `CommandActor`. This follows the pattern of the search actor, wired through `BootActors.command` in `src/Server/GrokBotSettings.fs` so Core stays blind to `dataDir` and `System.Diagnostics.Process`.
[ ] Live actor — A second Run while the actor is live is refused, as already coded for actors.

### Execution

[ ] Program and arguments — The next word after the `>` is the program. The rest of the line is passed as the arguments. `> x` executes `x`. `> x =y` executes `x` with the argument `=y`.
[ ] No shell — The actor uses .NET `Process.Start` (configured via `ProcessExec.startInfo`, `UseShellExecute = false`) with the first word as the file name and the rest as the arguments. This works the same on Windows and Linux.
[ ] Shell on request — A person who wants a shell writes `> pwsh -c "..."` or `> sh -c "..."`.
[ ] Working directory — Decision (Alan, 2026-12-17): A command runs from a node, and that node has its directory, which is the working directory. `ROOT` is at `DataDir`. A Workspace is `DataDir / Name`. A Directory adds `/Name` to its context (Normal and File Nodes are skipped when walking owners). Before launch, `CommandActor` checks `Directory.Exists` without throwing exceptions. A missing directory is an `Error` result that sets cssclass `error` on the `>` node, adds no child, and finishes with `ActorFailed` carrying the error message.
[ ] Thread — The actor runs on its own thread.
[ ] No timeout — A command has no timeout.
[ ] Cancel — The actor inherits the actor cancel. Cancel kills the entire process tree (`Process.Kill(entireProcessTree = true)`) and leaves the `>` node's existing children untouched.
[ ] Launch failure — Decision (Alan, 2026-12-17): Process launch uses a `Result` adapter with no exceptions thrown. If launch fails (for example, the executable is not found), the actor sets cssclass `error` on the `>` node, adds no child, and finishes with `ActorFailed` carrying the error message.

### Output

[ ] Child per line — Each output line becomes one plain child node when the process exits (post-on-exit, one atomic `EventBody.Change`; no live streaming in MVP). The actor does no outline parsing for now.
[ ] Lines and AMBLE — Decision (Alan, 2026-12-17): Command-line execution captures lines of text and converts them to owned child nodes using public `ExprRun.materialise` in `src/Shared/ExprRun.fs`. Later, AMBLE expressions may transform the lines, or a pipe may pass the lines to a later command.
[ ] stdout and stderr — The actor captures both. It interleaves them in arrival order, as a terminal shows them.
[ ] Refused children — Decision (Alan, 2026-12-17): When the Server refuses the child-replacement Change at exit, the actor finishes with `ActorFailed` carrying the refusal message.
[ ] Cap — The actor adds at most 1000 output lines as children per run. At the cap it stops collecting child lines for that run and appends one final child reading `output truncated`. The process keeps running and its output keeps draining until it exits or is cancelled.
[ ] Exit code — Decision (Alan, 2026-12-17): A non-zero exit keeps the captured stdout and stderr child nodes (adds no extra synthetic exit-code child), sets cssclass `error` on the `>` node, and finishes with `ActorFailed "exit code <code>"`. A zero exit clears cssclass `error` and finishes with `ActorSucceeded`. The `error` class uses the same default style as `.redletter` in `src/Server/wwwroot/style.css`.
[ ] Re-run — Decision (Alan, 2026-12-17, superseding 2026-11-24): Run replaces the start node's existing children with the new output when the process exits (via `ExprRun.materialise`). Zero output lines clears existing children.

### Out of scope

[ ] Future — The AMBLE language will later expand to encompass exec. That is not in scope.
[ ] Placement — This Project sits on Chapter [Act through CLI](../roadmap/epics/chapters/act-through-cli.md), under Epic Agent chat with managed context.

## 3. Acceptance criteria

### Pick

[ ] A Run on a focus node whose first character is `>` starts the command-line actor.
[ ] A Run on a focus node whose first character is not `>` does not start the command-line actor.
[ ] A text with whitespace before the `>` does not start the command-line actor.
[ ] A text that starts with `>` and contains `=` starts the command-line actor and does not run Amble.
[ ] A bare `>` does nothing.
[ ] `>git` and `> git` both start the command-line actor and run `git`.
[ ] A `>` followed only by whitespace does nothing.
[ ] Run refuses a Workspace Node (including `ROOT`), the Workspaces Node, `SYSTEM`, `TRASH`, and Special children of `SYSTEM` a priori on both Browser and Server.
[ ] A `>` text on a Normal Node (including under `ROOT` or a Workspace Node), a File Node, or a Directory Node outside `SYSTEM` and `TRASH` starts the actor.
[ ] A `>` text inside an `Unparsed` or `PullingFile` document starts no process, posts no blocked `Op.SetClasses`, and finishes with `ActorFailed`.
[ ] A `>` line that the owner scan reaches runs the command when that owner node is an allowed target.
[ ] A second Run while the actor is live is refused.

### Command

[ ] The program is the first word after the `>`.
[ ] The arguments are the rest of the line, passed unchanged.
[ ] The actor starts the program with `Process.Start` and no shell.
[ ] The command sees the server environment variables.
[ ] The same text runs the same way on a local server and on Azure.

### Directory

[ ] The working directory of the command is the directory of the node it runs from: `DataDir` at `ROOT`, `DataDir / Name` for a Workspace, and `/Name` added for each Directory (Normal and File Nodes skipped).
[ ] A missing directory returns `Error` without throwing exceptions, sets cssclass `error` on the focus node, leaves existing children untouched, and finishes with `ActorFailed`. The hosting is in [Deploying to Azure](../../doc/reference/deploy-azure.md). The on-disk data root is `DataDir`, in [Persistence model](../../doc/current/persistence-model.md).

### Output

[ ] The actor captures stdout and stderr, interleaved in arrival order.
[ ] On process exit, one atomic `EventBody.Change` replaces the focus node's children with one plain child node per captured output line via public `ExprRun.materialise`.
[ ] Zero output lines on exit replaces the focus node's existing children with an empty child list.
[ ] After 1000 output lines in a run the actor stops collecting child lines for that run and adds one final child reading `output truncated`.
[ ] The process keeps running after the cap until it exits or is cancelled.
[ ] A non-zero exit code keeps the captured stdout and stderr child nodes (adds no extra synthetic exit-code child), sets cssclass `error` on the focus node, and finishes with `ActorFailed "exit code <code>"`.
[ ] A zero exit code clears cssclass `error` on the focus node and finishes with `ActorSucceeded`.
[ ] The `error` class uses the same default style as `.redletter` in `src/Server/wwwroot/style.css`.
[ ] When process launch returns `Error`, no exception escapes, cssclass `error` is set on the focus node, existing children stay untouched, and the actor finishes with `ActorFailed` carrying the message.

### Cancel

[ ] The command has no timeout.
[ ] Cancel kills the entire process tree and leaves existing children untouched.

## 4. Existing behavior this Project meets

[ ] [Run](../../doc/user/reference/commands/run.md) says the Amble evaluator runs on a line that starts with `>`.
[ ] `AmbleRun.shouldExec` in `src/Shared/AmbleRun.fs` is true when the trimmed line starts with `>`. `AmbleRun.runPlan` sends a `>` line that is not a run statement to `legacyRun`, which parses it as Amble on the client.
[ ] `execAmbleRunOp` in `src/Client/Commands.fs` deletes the focus node's children before it runs a `>` line.
[ ] `CommandRequest.isQueryText` in `src/Shared/CommandRequest.fs` is true for text that contains `=` and does not start with `?`. `submitQuery` in `src/Client/Commands.fs` runs before the `>` check.
[ ] The [Amble language roadmap](../../doc/roadmap/language-syntax-and-semantics.md) describes `>` as a shell command with argv tokens, embedded expressions, redirections, and pipes.
[ ] 22 — Run sends = lines to Amble puts `>` lines out of scope.
[ ] The Glossary defines the enclosing artifact and the Directory Node. See [GLOSSARY.md](../../GLOSSARY.md).

## 5. Open questions

None. The product owner answered every question on 2026-11-21, and the 2026-12-17 `/grill-me` and survey settled the rest. Each answer is a decision in section 2 and a criterion in section 3.
