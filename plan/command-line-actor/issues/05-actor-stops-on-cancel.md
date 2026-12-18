# 05 — The actor stops on Cancel
**Status**: defined
One job: Cancel on the focused node kills the entire process tree of a live `CommandActor` and leaves existing children untouched, while a second Run while live is refused and commands run with no timeout. The job comes from the Cancel and Pick criteria in [spec](../spec.md).

Type: coding
Blockers: [04 — The actor handles stderr and the exit code](04-actor-handles-stderr-and-exit-code.md)

## Inputs

### Working

[ ] `src/Client/Commands.fs`: `execCancelOp` and `cancelFocusOp`.
[ ] `src/Server/Core/CoreMailboxActors.fs`: `runCancel`.
[ ] `src/Server/Core/CoreActorPool.fs`: `admitFunctionStart` refuses a second Run on the live `actorNodeId`, and `runSchedule` passes `row.cancel.Token` to `Async.Start`.
[ ] `src/Server/CommandActor.fs`: `CommandRunSpec.cancelToken` and `productionRunner` from [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md) and 04 — The actor handles stderr and the exit code.
[ ] `src/Server/RunAgentActor.fs`: `Async.OnCancel` pattern showing cancellation token wiring for a running actor.

### Reference

[ ] [Actors](../../../doc/current/actors.md)
[ ] [Run](../../../doc/user/reference/commands/run.md)

## Do not load

[ ] Child building rules (03 — The actor builds children from stdout).

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] In `src/Server/CommandActor.fs` (`productionRunner`), register a cancellation callback on `Async.CancellationToken` / `CommandRunSpec.cancelToken` that calls `proc.Kill(entireProcessTree = true)` (ignoring already-exited errors), and enforce no timeout.
3. [ ] Ensure cancelled runs return `ActorCancelled` without posting child-replacement or `error` class ops so the `>` node's existing children stay untouched.
4. [ ] Verify `CoreActorPool.admitFunctionStart` refuses a second Run on a live `CommandActor` node while live.

## Outputs

[ ] Cancel process-tree kill and no-timeout behavior in `src/Server/CommandActor.fs`.
[ ] Tests in `tests/Server.Tests/CommandActorTests.fs` verifying Cancel kills the running process tree and leaves existing children untouched, commands have no artificial timeout, and a second Run while `CommandActor` is live is refused. The test names are chosen at build.

## Stop when

[ ] Rewrite `05-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The edit changes a decision in the Spec.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names. The tests are named in Outputs.
[ ] All executed tests pass.
[ ] Rewrite `05-build.md` with the present line. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
