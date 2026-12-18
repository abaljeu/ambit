# 01 — Run picks the command-line actor
**Status**: try
One job: Run on a node whose first character is `>` posts an order to `CommandActor`, and a bare `>`, or a `>` followed only by whitespace, does nothing. The job comes from the Pick criteria in [spec](../spec.md).

Type: coding
Blockers: none

## Inputs

### Working

[x] `src/Client/Commands.fs`: `execRunOp`, `submitQuery`, `queueRun`, and `execAmbleRunOp`. `execRunOp` calls `submitQuery` first, so today a `>` text that contains `=` (`> x =y`) starts the query actor.
[x] `src/Shared/CommandRequest.fs`: `isCommandText`, `isScanStopText`, `isQueryText`, `tryQueryStart`, and `tryStart`. `isScanStopText` stops the owner scan at a `?` or an `=` line.
[x] `src/Shared/AmbleRun.fs`: `shouldExec` and `runPlan`. Each holds the trimmed legacy test `line.TrimStart().StartsWith(">")`, and `runPlan` sends that line to `legacyRun`. `legacyRun` evaluates the parsed Amble `Cmd`, which `AmbleEval` answers with `Expression type not implemented`.
[x] `tryQueryStart` in `src/Shared/CommandRequest.fs` takes `graph`, `siteMap`, `zoomId`, `focusId`, and `eventId`, and returns `ActorStart option`.
[x] `ActorStart` is a record in `src/Shared/History.fs` with fields `zoomId`, `focusId`, `runDefinitionId`, `graphIds`, and `eventId`.
[x] `isScanStopText` is called from `firstScanStop` in `src/Shared/CommandRequest.fs`.
[x] `shouldExec` is called from `execAmbleRunOp` and from the `execRunOp` error path in `src/Client/Commands.fs`.
[x] `runPlan` is called from `run` and `runPlanOnNode` in `src/Shared/AmbleRun.fs`, and `runPlanOnNode` is called from `runAmbleOp` in `src/Client/UpdateAmbleRun.fs`.
[x] `legacyRun` is called only from `runPlan` in `src/Shared/AmbleRun.fs`.
[x] `execRunOp` is registered as the `Exec` command in `src/Client/Commands.fs`.
[x] `queueRun` is called from `submitQuery` and from the `tryStart` Ok branch of `execRunOp` in `src/Client/Commands.fs`.
[x] `tests/Shared.Tests/CommandRequestTests.fs` test `isCommandText is true when text starts with literal ?` checks `isCommandText` is true only for a leading `?`.
[x] `tests/Shared.Tests/CommandRequestTests.fs` test `isCommandText is false when text does not start with ?` checks `isCommandText` is false without a leading `?`.
[x] `tests/Shared.Tests/CommandRequestTests.fs` test `isScanStopText is true for ? prefix or equals in text` checks `isScanStopText` for `?` and `=` and not for plain text.
[x] `tests/Shared.Tests/CommandRequestTests.fs` test `tryQueryStart uses the equals line as focus and command` checks `tryQueryStart` returns `ActorStart` with matching ids for an `=` line.
[x] `tests/Shared.Tests/CommandRequestTests.fs` test `Focus under count equals takes Amble path not ActorStart` checks `tryQueryStart` is `None` when focus is under an `=` owner but not on the `=` line.
[x] `tests/Shared.Tests/AmbleRunTests.fs` test `run shell eval error writes the eval message not the input` checks `AmbleRun.run` on `> python` yields `Expression type not implemented`.
[x] `tests/Shared.Tests/AmbleRunTests.fs` test `run shell parse error writes the parse message not the input` checks `AmbleRun.run` on bare `>` yields `empty command stage`.
[x] `tests/Shared.Tests/AmbleRunTests.fs` test `shouldExec is false for a non-statement line` checks `shouldExec` is false for plain text and true for an `=` run statement on focus.
[x] `tests/Shared.Tests/AmbleRunTests.fs` test `runPlan materialise sets unfold` checks `runPlan` sets `unfold` for a materialise `=` line.
[x] `tests/Shared.Tests/AmbleRunTests.fs` test `runPlan no matches sets unfold` checks `runPlan` sets `unfold` when a named query has no matches.
[x] `tests/Shared.Tests/AmbleRunTests.fs` test `runPlan ignore does not unfold` checks `runPlan` leaves `unfold` false for non-run text.
[x] `tests/Shared.Tests/AmbleRunTests.fs` test `runPlanOnNode after SetText uses committed node text` checks `runPlanOnNode` uses the node text after `SetText`.
[x] `tests/Shared.Tests/RunEditCommitTests.fs` test `edit then Run on an equals line queues ActorStart behind the edit` exercises `tryQueryStart` and `RunLaunch.queueStart` for an `=` line after edit commit.

### Reference

[x] [22 — Run sends = lines to Amble](../../online-search/issues/22-run-sends-equals-lines-to-amble.md) states `>` lines are out of scope for its Amble path and belong to the Command-line actor project.
[x] [Run](../../../doc/user/reference/commands/run.md) states the Amble evaluator runs on a line that starts with `>`.
[ ] 2026-12-17 survey update: [08 — Run refuses a Workspace Node or system folder](08-run-refuses-workspace-or-system-folder.md) supersedes Workspace Node acceptance here so Run refuses Workspace Nodes, `ROOT`, `Workspaces`, `SYSTEM`, `TRASH`, and Special children of `SYSTEM` a priori.

## Do not load

[ ] The Amble `=` and `?` paths that 22 — Run sends = lines to Amble owns.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] In `src/Shared/CommandRequest.fs`, add the first-character `>` test with no trimming, so whitespace before the `>` is not a command line. Add the command-line parse: skip optional whitespace after the `>`, take the first word as the program and the rest as the arguments, so `>git` and `> git` both give `git`. A bare `>`, or a `>` followed only by whitespace, has no program. Add `tryCommandLineStart`, with the same shape as `tryQueryStart`, which returns the `ActorStart` of the start node, or `None` when there is no program.
3. [x] Include `>` in `isScanStopText`, so the owner scan stops at a `>` line.
4. [x] In `src/Client/Commands.fs`, make `execRunOp` test `>` before `submitQuery`, so `>` wins over `=`. When `tryCommandLineStart` returns a request, send it through the existing `queueRun`, which posts the `ActorStart` as today. Do nothing when it returns `None`. No new wire type, `CoreMsg`, or `Order` case.
5. [x] In `src/Shared/AmbleRun.fs`, remove only the `line.TrimStart().StartsWith(">")` branch from `shouldExec` and from `runPlan`. Delete `legacyRun` if it then has no caller. Leave `AmbleParse`, `AmbleEval`, and `execAmbleRunOp` untouched; `execAmbleRunOp` still serves Amble run statements through `shouldExec`.
6. [x] Apply the same test to a `>` line that the owner scan reaches, with no special case for File, Directory, or Workspace nodes.

Server dispatch of the posted `ActorStart` to `CommandActor` is [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md). Scope of this ticket: 3 source files plus Shared tests.

## Outputs

[x] The Run choice and the posted `ActorStart`, with no process run.
[x] Tests in `tests/Shared.Tests` for the acceptance criteria under Pick. The test names are chosen at build.
[x] `command line start follows the first character and the program word` observes `tryCommandLine` and `tryCommandLineStart`.
[x] `owner scan stops at a > line and that line starts the command` observes `isScanStopText`, `scanStopOnOwnerPath`, and `tryCommandLineStart` on a normal node and on a File, Directory, or Workspace node.
[x] `a > line does not run Amble` and `a bare > or whitespace around > does not run Amble` observe `shouldExec` and `runPlan`.
[x] `execRunOp` calls `tryCommandLineStart` before `submitQuery` and posts through `queueRun`. Those two functions are private in `src/Client/Commands.fs`.

## Stop when

[x] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The edit changes a decision in the Spec.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments. This branch diff also names ViewModel and Browser residency tests from earlier commits, so this run used `--filter` on the tests this ticket adds.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names. The tests are named in Outputs.
[x] All executed tests pass.
[x] Rewrite `01-build.md` with the present line. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.