# 04 — The actor handles stderr and the exit code
**Status**: defined
One job: `CommandActor` captures stderr interleaved with stdout in arrival order and, on process exit, sets cssclass `error` and finishes with `ActorFailed "exit code <code>"` on a non-zero exit while keeping the output child nodes (with no extra synthetic exit-code child), or clears `error` and finishes with `ActorSucceeded` on exit code 0. The job comes from the Output criteria in [spec](../spec.md).

Type: coding
Blockers: [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md)

## Inputs

### Working

[ ] `src/Shared/CssClass.fs`: `CssClass.toList`, `CssClass.ofList`, and `CssClass.contains` manipulate `CssClasses` for `Op.SetClasses`.
[ ] `src/Server/wwwroot/style.css`: `.error` shares `.redletter` styling (`color: #f00;`).
[ ] `src/Server/CommandActor.fs`: `productionRunner` and post-on-exit `EventBody.Change` from 03 — The actor builds children from stdout.
[ ] `tests/Server.Tests/CommandActorTests.fs`: `CommandActor` test suite from 03 — The actor builds children from stdout.

### Reference

[ ] [Run](../../../doc/user/reference/commands/run.md)

## Do not load

[ ] Launch failure and missing directory `error` handling (already in [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md)).

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] In `src/Server/CommandActor.fs` (`productionRunner`), read stdout and stderr concurrently into one bounded/capped stream of output lines in arrival order (so lines from both streams preserve arrival order and count toward the 1000-line cap).
3. [ ] On process exit, include `Op.SetClasses` in the atomic exit Change: add `"error"` when `exitCode <> 0` (if absent) and remove `"error"` when `exitCode = 0` (if present), keeping the replaced stdout/stderr children in both cases with no extra synthetic exit-code child.
4. [ ] Return `ActorSucceeded` when `exitCode = 0`, and `ActorFailed $"exit code {exitCode}"` when `exitCode <> 0`.

## Outputs

[ ] Interleaved stdout/stderr capture, exit `Op.SetClasses` `"error"` mark/clear, and `ActorFailed` on non-zero exit in `src/Server/CommandActor.fs`.
[ ] Tests in `tests/Server.Tests/CommandActorTests.fs` for interleaved stdout/stderr arrival order, non-zero exit keeping output children + setting `error` + returning `ActorFailed "exit code <code>"`, and zero exit clearing prior `error` + returning `ActorSucceeded`. The test names are chosen at build.

## Stop when

[ ] Rewrite `04-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The edit changes a decision in the Spec.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names. The tests are named in Outputs.
[ ] All executed tests pass.
[ ] Rewrite `04-build.md` with the present line. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
