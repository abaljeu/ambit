# 03 — The actor builds children from stdout
**Status**: refactor
One job: `CommandActor` captures stdout lines and, on process exit, replaces the focus node's children with one plain child node per line via public `ExprRun.materialise`, up to 1000 lines plus one final child reading `output truncated`. The job comes from the Output criteria in [spec](../spec.md).

Type: coding
Blockers: [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md)

## Inputs

### Working

[x] `src/Shared/ExprRun.fs`: `materialise` and `addAnswer` are `private`; `materialise` builds `Op.NewNode` and `ChildNode.owner` edges for `ExprAnswer.Text` and emits `Op.Replace` replacing the target node's existing children (`replaceChildren`).
[x] `src/Server/CommandActor.fs`: `CommandActor` and `productionRunner` from 02 — The actor runs the command in the node directory.
[x] `tests/Server.Tests/CommandActorTests.fs`: `CommandActor` test harness with fake `CommandRunner`.

### Reference

[x] [Query Actor](../../../doc/current/query-actor.md)
[x] [25 — The server evaluates Run](../../online-search/issues/25-server-evaluates-run.md)

## Do not load

[ ] Workspace/system target refusal (08 — Run refuses a Workspace Node or system folder) and directory/launch failure handling (02 — The actor runs the command in the node directory).
[ ] `execAmbleRunOp` in `src/Client/Commands.fs` (Amble `=` runs already replace children and stay untouched).

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] In `src/Shared/ExprRun.fs`, change `materialise` from `private` to public so `CommandActor` uses the AMBLE processor code to convert captured lines (`ExprAnswer.Text`) into owned child nodes and replace existing children on the focus node.
3. [x] In `src/Server/CommandActor.fs`, read lines from the process, collect up to 1000 lines per run, record truncation when more lines arrive while continuing to drain output until the process exits, and on exit post one atomic `EventBody.Change` replacing the focus node's children (appending one final `output truncated` line when truncated; 0 output lines replaces existing children with `[]`). Re-running on a node with existing children replaces them cleanly with no extra ticket needed.

## Outputs

[x] `src/Shared/ExprRun.fs` (public `materialise`) and `src/Server/CommandActor.fs` (post-on-exit child replacement and 1000-line cap).
[x] Tests in `tests/Server.Tests/CommandActorTests.fs` for stdout lines becoming plain owned children, 0 lines clearing prior children, re-run replacing prior children, and >1000 lines capping at 1000 plus `output truncated` while draining the process to exit. The test names are chosen at build.

## Stop when

[ ] Rewrite `03-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The edit changes a decision in the Spec.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names. The tests are named in Outputs.
[x] All executed tests pass.
[x] Rewrite `03-build.md` with the present line. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
