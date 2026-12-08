# 18 — A Save's pull marks received files Unparsed

Ticket: [[18-a-saves-pull-marks-received-files-unparsed-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- **Judgement** — Argument Count in [[../../../context/SMELLS.md]]. `runSaveUntilPush` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` takes `dataDir`, `host`, `changes`, `focusId`, `root`, `pull`, and `check`.
- `python3 scripts/standards-scan.py --diff origin/staging` printed no lines. Exit code 0.

## 2. Spec

- No findings.

## 3. Arch

- No findings.

## 4. Tests

- No findings.
- `scripts/check-test.sh 2482` printed `Permission denied`.
- `bash scripts/check-test.sh 2482` printed `STILL_RUNNING` and `/tmp/ambit-full-suite-20261208-174353.log`.
- The log stops after the server test host starts. The host stack is `TestActorCommandErrorTests.production events door replies unknown actor` at `ServerTestReset.resetBetweenTests`, and `AgentRunnerFake.waitFakeStream`.
- `scripts/agent-test.sh --filter FullyQualifiedName~git Save pull server` passed 5, failed 0, skipped 0.
- Helper `createAdmittedFile` lives in `tests/Server.Tests/TestBackend.fs`. It builds the mailbox host and the core door.
- Helpers `seedDocs`, `markCurrent`, `seedCurrentFile`, `addNormalFocus`, `postChange`, `readGraph`, `fileNamed`, `saveWorkspaceRepo`, `commitSeed`, `writeTracked`, `pullCommit`, `pullAddsExtra`, `markingDependencies`, and `runSaveUntilPush` live in `tests/Server.Tests/GithubTransportLoadPullTests.fs`.
- `FileNodeOps.planCreateOwnedDirectory` and `FileNodeOps.planCreateOwnedFile` live in `src/Shared/FileNodeOps.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.
