# 01 — Run picks the command-line actor

Ticket: [[01-run-picks-the-command-line-actor.md]]
Spec: [[../spec.md]]
Arch: [[../arch.md]]

`execRunOp` posts `ActorStart` through `queueRun` when the first character is `>`. A bare `>`, or a `>` followed only by whitespace, posts nothing. `shouldExec` and `runPlan` leave a first-character `>` line out of Amble.

## 1. Standards

1. **Scan.** `python` is absent. `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The scan printed no `LONG`, `TAB`, `MUTABLE`, `BARE_ID`, `PHRASE`, or `FILE` line. The new bindings are under 40 lines. The longest is `execRunAfterCommand` at 31 lines. `measure-fs-size.py` uses a two-dot diff, so it also listed bindings in `FocusView.fs`, `UpdateHelpers.fs`, `ViewModel.fs`, `ViewModelRowState.fs`, and `ViewModelSelection.fs`. Those files sit outside this pull request's three-dot diff. `origin/staging` has moved past the merge base. Each of those bindings is under 40 lines.
2. **Copied query queue.** **Judgement.** Duplicated Code. `queueCommandLine` in `src/Client/Commands.fs` repeats `submitQuery`. Source: [[../../context/SMELLS.md]]. The hunk is `Some (queueRun request committed commitEffects)`.
3. **Scan-stop comment.** **Judgement.** Mysterious Name. `scanStopOnOwnerPath` in `src/Shared/CommandRequest.fs` still says the stop is a `?` or an `=`. `isScanStopText` also stops on a first-character `>`. The hunk is `First ? or = owner from Focus toward Zoom`.
4. **Repeated command-line exclusion.** **Judgement.** Overcomplication. `isAmbleScanStop` in `src/Shared/CommandRequest.fs` adds `not (isCommandLineText text)` after `isQueryText`, and `isQueryText` already excludes a command line. The hunk is `isQueryText text && not (isCommandLineText text)`.

## 2. Spec

1. **Pick for this ticket.** A first character `>` is `isCommandLineText`, with no trim. `tryCommandLine` gives program `git` for `>git` and `> git`. A bare `>` and a `>` followed only by whitespace return no program. `execCommandLine` runs before `submitQuery`. `isQueryText` is false for a `>` line, including `> x =y`. `shouldExec` and `runPlan` return an empty plan for that line. `tryCommandLineStart` ignores node kind, so a File Node, a Directory Node, and a Workspace Node use the same start. `commandLineNode` follows `scanStopOnOwnerPath` and posts that line.
2. **Later slice.** The live-actor refusal and the `CommandActor` dispatch stay on [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md), as this ticket's scope states. This diff posts `ActorStart`. `admittedQueue` in `src/Server/Core/CoreMailboxActors.fs` replies `unknown actor` for that start until 02 — The actor runs the command in the node directory adds the branch.
3. **Unnamed.** `CommandRequest.CommandLine` is a new public record. The ticket and the spec describe the program and the arguments and leave this type unnamed. Arch section 2 names the parse "Command line".
4. **Unnamed.** `CommandRequest.isCommandLineText` and `CommandRequest.tryCommandLine` are new public functions. The ticket names `tryCommandLineStart` and leaves these two unnamed.

## 3. Arch

1. No findings.

## 4. Tests

1. **Suite.** `scripts/check-test.sh 2768` printed `DONE` and `/tmp/ambit-full-suite-20261217-194505.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 842, failed 0, skipped 1. `tests/Shared.Tests` passed 1976, failed 0, skipped 4.
2. **Parse seam.** ``command line start follows the first character and the program word`` calls `tryCommandLine` and `tryCommandLineStart`. It checks program `git` for `>git` and `> git`, arguments `=y` for `> x =y`, and `None` for `git`, ` >git`, `>`, and `>   `.
3. **Owner scan seam.** ``owner scan stops at a > line and that line starts the command`` calls `isScanStopText`, `scanStopOnOwnerPath`, and `tryCommandLineStart` on a normal node and on a File Node, a Directory Node, and a Workspace Node. The helper is `ownerChain` in `tests/Shared.Tests/CommandRequestTests.fs`.
4. **Amble seam.** ``a > line does not run Amble`` and ``a bare > or whitespace around > does not run Amble`` call `shouldExec` and `runPlan` through `ignoredPlan`. The helper is `RefExprTestTree.build`.
5. **Private Run.** `execRunOp` calls `execCommandLine` before `submitQuery`, and a returned request goes through `queueRun`. Those functions are private in `src/Client/Commands.fs`, as the ticket states. No Shared test calls them.

## 5. Miss

1. No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

1. **Accepted.** Problem. [Run](../../../doc/user/reference/commands/run.md) says the Amble evaluator runs on a line that starts with `>`. Fix. [07 — Document the command-line actor](07-document-the-command-line-actor.md) should say Run posts the command-line actor for a first-character `>` and that a bare `>` does nothing.
