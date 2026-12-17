# 01 — Run picks the command-line actor
**Status**: build
One job: Run on a node whose first character is `>` posts an order to `CommandActor`, and a bare `>`, or a `>` followed only by whitespace, does nothing. The job comes from the Pick criteria in [spec](../spec.md).

Type: coding
Blockers: none

## Inputs

### Working

[ ] `src/Client/Commands.fs`: `execRunOp`, `submitQuery`, `queueRun`, and `execAmbleRunOp`. `execRunOp` calls `submitQuery` first, so today a `>` text that contains `=` (`> x =y`) starts the query actor.
[ ] `src/Shared/CommandRequest.fs`: `isCommandText`, `isScanStopText`, `isQueryText`, `tryQueryStart`, and `tryStart`. `isScanStopText` stops the owner scan at a `?` or an `=` line.
[ ] `src/Shared/AmbleRun.fs`: `shouldExec` and `runPlan`. Each holds the trimmed legacy test `line.TrimStart().StartsWith(">")`, and `runPlan` sends that line to `legacyRun`. `legacyRun` evaluates the parsed Amble `Cmd`, which `AmbleEval` answers with `Expression type not implemented`.

### Reference

[ ] [22 — Run sends = lines to Amble](../../online-search/issues/22-run-sends-equals-lines-to-amble.md)
[ ] [Run](../../../doc/user/reference/commands/run.md)

## Do not load

[ ] The Amble `=` and `?` paths that ticket 22 owns.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] In `src/Shared/CommandRequest.fs`, add the first-character `>` test with no trimming, so whitespace before the `>` is not a command line. Add the command-line parse: skip optional whitespace after the `>`, take the first word as the program and the rest as the arguments, so `>git` and `> git` both give `git`. A bare `>`, or a `>` followed only by whitespace, has no program. Add `tryCommandLineStart`, with the same shape as `tryQueryStart`, which returns the `ActorStart` of the start node, or `None` when there is no program.
3. [ ] Include `>` in `isScanStopText`, so the owner scan stops at a `>` line.
4. [ ] In `src/Client/Commands.fs`, make `execRunOp` test `>` before `submitQuery`, so `>` wins over `=`. When `tryCommandLineStart` returns a request, send it through the existing `queueRun`, which posts the `ActorStart` as today. Do nothing when it returns `None`. No new wire type, `CoreMsg`, or `Order` case.
5. [ ] In `src/Shared/AmbleRun.fs`, remove only the `line.TrimStart().StartsWith(">")` branch from `shouldExec` and from `runPlan`. Delete `legacyRun` if it then has no caller. Leave `AmbleParse`, `AmbleEval`, and `execAmbleRunOp` untouched; `execAmbleRunOp` still serves Amble run statements through `shouldExec`.
6. [ ] Apply the same test to a `>` line that the owner scan reaches, with no special case for File, Directory, or Workspace nodes.

Server dispatch of the posted `ActorStart` to `CommandActor` is [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md). Scope of this ticket: 3 source files plus Shared tests.

## Outputs

[ ] The Run choice and the posted `ActorStart`, with no process run.
[ ] Tests in `tests/Shared.Tests` for the acceptance criteria under Pick in the [spec](../spec.md). The test names are chosen at build.

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The edit changes a decision in the [spec](../spec.md).

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names. The tests are named in Outputs.
[ ] All executed tests pass.
[ ] Rewrite `01-build.md` with the present line. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
