# 02 — The actor runs the command in the node directory

Ticket: [[02-actor-runs-the-command-in-the-node-directory.md]]
Spec: [[../spec.md]]
Arch: [[../arch.md]]

The range is the net diff against `staging`, including the build and the refactor. `CommandActor` resolves the focus node's enclosing container directory, skips execution on `Unparsed` or `PullingFile` documents, launches the first word after `>` directly via `ProcessExec.runCapture` with no shell, and marks `error` with `ActorFailed` on missing directory or launch failure while `CoreMailboxActors.admittedQueue` dispatches `>` actor starts through `BootActors.command`.

## 1. Standards

1. No findings. `python3 scripts/standards-scan.py --diff origin/staging` exited 0 with no `LONG`, `TAB`, `MUTABLE`, `BARE_ID`, `PHRASE`, or `FILE` hits. Every added or modified function stays at 30 lines or fewer (`defaultMaxOutputLines` 2 lines, `errorCssClass` 2 lines, `unparsedError` 3 lines, `isCommandRequest` 5 lines, `resolveContainerPath` 13 lines, `resolveWorkingDirectory` 20 lines, `productionRunner` 17 lines, `addErrorClassOps` 10 lines, `postErrorClass` 19 lines, `prepareRun` 22 lines, and `functionActorAt` 30 lines in `src/Server/CommandActor.fs`; `queueAdmittedCommand` 15 lines and `admittedQueue` 22 lines in `src/Server/Core/CoreMailboxActors.fs`).

## 2. Spec

1. **Command dispatch and `BootActors.command`.** `BootActors` in `src/Server/GrokBotSettings.fs` adds `command: Gambol.Shared.NodeId -> Gambol.Shared.NodeId -> Gambol.Shared.ActorFunction`, wired to `CommandActor.functionActorAt dataDir CommandActor.productionRunner` in both `AmbitApp.CreateBoot` (`src/Server/RouteRegistration.fs`) and `createHost` (`tests/Server.Tests/AskCancelHarness.fs`). `CoreMailboxActors.admittedQueue` uses `CommandActor.isCommandRequest` and `queueAdmittedCommand` in `src/Server/Core/CoreMailboxActors.fs` to dispatch `>` command lines as `Order.StartActor` with `actorName = "command"` without altering `replyClientRequest` behavior.
2. **Command execution without a shell.** `CommandActor.productionRunner` wraps `ProcessExec.runCapture` (`UseShellExecute = false`, no shell) in `Result`, passing the first whitespace-delimited word after `>` as the executable and the remainder as arguments inside the resolved working directory.
3. **Directory resolution.** `CommandActor.resolveWorkingDirectory` walks enclosing nodes, mapping `ROOT` to `DataDir` and `Special` Workspace or Directory nodes via `DocumentPartition.artifactDirectoryRelative` and `DocumentPersistPath.resolveUnderDataDir` while skipping `Normal` and `File` Nodes, and verifies `Directory.Exists`.
4. **Unparsed and error handling.** `DocumentPartition.isMemberOfInaccessibleDocument` rejects `Unparsed` and `PullingFile` documents inside `prepareRun` before any process launch or `Op.SetClasses`, returning `ActorFailed`. Missing directories and launch failures post `Op.SetClasses` adding `"error"` (styled by `.redletter, .error { color: #f00; }` in `src/Server/wwwroot/style.css`) with zero child additions and return `ActorFailed`.
5. **Scope boundary.** Stdout child replacement ([[03-actor-builds-children-from-stdout.md]]), interleaved stderr and exit-code error handling ([[04-actor-handles-stderr-and-exit-code.md]]), and Cancel stop handling ([[05-actor-stops-on-cancel.md]]) stay separate.
6. No Missing, Partial, Wrong, Extra, or Unnamed finding.

## 3. Arch

1. No findings. The changes wire `CommandActor` through `BootActors.command` and `CoreMailboxActors.queueAdmittedCommand` with no exceptions thrown across module boundaries, zero premature stdout child replacement, and deterministic `persistNode` injection in test harnesses.

## 4. Tests

1. **Suite.** `scripts/check-test.sh 175435` printed `DONE` and `/tmp/ambit-full-suite-20261218-010737.log`. The log ends `==> full suite finished`. `tests/Server.Tests` passed 847, failed 0, skipped 1. `tests/Shared.Tests` passed 1978, failed 0, skipped 4.
2. **CommandActor seam (`tests/Server.Tests/CommandActorTests.fs`).** Four `[<Fact>]` tests cover directory resolution and launch (``CommandActor resolves directory for ROOT Workspace Directory File Normal and runs``), missing directory error marking (``CommandActor sets error class and returns ActorFailed on missing directory``), launch failure error marking (``CommandActor sets error class and returns ActorFailed when process launch fails``), and unparsed document pre-check (``CommandActor fails with no launch and no SetClasses on an Unparsed document``), using `FileAgent.createWithDependencies` (`persistNode`) so background `PersistThread` directory creation does not race missing-directory assertions.
3. **Test helpers.** `posted`, `requireOk`, `commandStartEvent`, `createCommandHost`, and `seedCommandTree` in `tests/Server.Tests/CommandActorTests.fs`; `newTempDir`, `testCaller`, `admittedCredentials`, and `hasStartActor` in `tests/Server.Tests/TestBackend.fs`; `unusedGrokBinding` in `tests/Server.Tests/AskCancelHarness.fs`; `AiKeys.empty` in `src/Server/AiKeys.fs`.

## 5. Miss

1. No findings.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

1. No findings.
