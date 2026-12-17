# 01 — Run picks the command-line actor

Ticket: [[01-run-picks-the-command-line-actor.md]]
Spec: [[../spec.md]]
Arch: [[../arch.md]]

The range is the net diff against staging, including the build and the refactor. `execRunOp` calls `execCommandLine` before `submitQuery`. A first-character `>` with a program posts `ActorStart` through `queueRun`. A bare `>`, or a `>` followed only by whitespace, posts nothing. `shouldExec` and `runPlan` leave that line out of Amble.

## 1. Standards

1. No findings. `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The scan printed no `LONG`, `TAB`, `MUTABLE`, `BARE_ID`, `PHRASE`, or `FILE` line. The new bindings are under 40 lines. The longest is `execRunAfterCommand` at 31 lines, lines 176-206 of `src/Client/Commands.fs`. `submitQuery` and `queueCommandLine` share `queueRunOption`. The comment on `scanStopOnOwnerPath` names the first `?`, `>`, or `=` owner. `isAmbleScanStop` returns `isQueryText` for the scan-stop text.

## 2. Spec

1. **First character.** `isCommandLineText` reads the first character. Whitespace before the `>` is outside a command line.
2. **Program word.** `tryCommandLine` gives program `git` for `>git` and `> git`. A bare `>`, and a `>` followed only by whitespace, return no program.
3. **Precedence.** `execCommandLine` runs before `submitQuery`. `isQueryText` is false for a `>` line, including `> x =y`.
4. **Amble.** `shouldExec` and `runPlan` return an empty plan for a first-character `>` line. `legacyRun` is deleted with the trimmed `>` branch. `execAmbleRunOp` stays for Amble run statements.
5. **Any node.** `tryCommandLineStart` uses the same start for a normal node, a File Node, a Directory Node, and a Workspace Node.
6. **Owner scan.** `commandLineNode` follows `scanStopOnOwnerPath` and posts that line.
7. **Later slice.** Server dispatch of the posted `ActorStart` stays on [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md).
8. **Names.** `CommandLine` is the Command line parse. `isCommandLineText` is the first-character test. `tryCommandLine` is the parse. Arch section 2 Types and section 3 Interfaces name that parse and that test.
9. No Missing, Partial, Wrong, Extra, or Unnamed finding.

## 3. Arch

1. No findings. Section 3 Interfaces items 1 and 2 hold in `execCommandLine`. Section 4 Flow paths item 3 holds in `commandLineNode`. Section 5 Module map Run choice and Run text test hold in `execRunOp`, `CommandRequest`, and `AmbleRun`. The admitted-queue branch stays on 02 — The actor runs the command in the node directory.

## 4. Tests

1. **Suite.** `scripts/check-test.sh 2948` printed `DONE` and `/tmp/ambit-full-suite-20261217-200811.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 842, failed 0, skipped 1. `tests/Shared.Tests` passed 1977, failed 0, skipped 4.
2. **Parse seam.** ``command line start follows the first character and the program word`` calls `tryCommandLine` and `tryCommandLineStart`. It checks program `git` for `>git` and `> git`, arguments `=y` for `> x =y`, and `None` for `git`, ` >git`, `>`, and `>   `. The helper is `commandStart` in `tests/Shared.Tests/CommandRequestTests.fs`.
3. **Owner scan seam.** ``owner scan stops at a > line and that line starts the command`` calls `isScanStopText`, `scanStopOnOwnerPath`, and `tryCommandLineStart` on a normal node and on a File Node, a Directory Node, and a Workspace Node. The helper is `ownerChain` in `tests/Shared.Tests/CommandRequestTests.fs`.
4. **Amble seam.** ``a > line does not run Amble`` and ``a bare > or whitespace around > does not run Amble`` call `shouldExec` and `runPlan` through `ignoredPlan`. The helper is `RefExprTestTree.build`.
5. **Private Run.** `execRunOp` calls `execCommandLine` before `submitQuery`, and a returned request goes through `queueRun`. Those functions are private in `src/Client/Commands.fs`. The Shared tests cover the seams Outputs names.

## 5. Miss

1. No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

1. **Accepted.** Problem. [Run](../../../doc/user/reference/commands/run.md) says the Amble evaluator runs on a line that starts with `>`. Fix. [07 — Document the command-line actor](07-document-the-command-line-actor.md) should say Run posts the command-line actor for a first-character `>` and that a bare `>` does nothing.
