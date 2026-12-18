# 03 — The actor builds children from stdout

Ticket: [[03-actor-builds-children-from-stdout.md]]
Spec: [[../spec.md]]
Arch: [[../arch.md]]

The range is the net diff against `staging`, build and refactor: `src/Shared/ExprRun.fs`, `src/Server/CommandActor.fs`, `tests/Server.Tests/CommandActorTests.fs`.

## 1. Standards

1. No Hard findings. `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The largest added binding is `readCapped` at 14 lines.
2. **Judgement — ignored Result.** `postOps` in `src/Server/CommandActor.fs` drops the `Result` from `changes.postChanges` (`let! _ = changes.postChanges [ event ]`), so a refused child Change still ends `ActorSucceeded`. `postErrorClass` in 02 — The actor runs the command in the node directory dropped it the same way.
3. **Judgement — blocking wait.** `captureOutput` in `src/Server/CommandActor.fs` calls `proc.WaitForExit()` inside `async` after stdout reaches end of stream. The wait is short because stdout closes at exit. [05 — The actor stops on Cancel](05-actor-stops-on-cancel.md) rewrites this wait for the kill.

## 2. Spec

1. **Child per line.** `CommandActor.outputChildOps` maps each line to `ExprAnswer.Text` and calls public `ExprRun.materialise`; `functionActorAt` posts its ops in one `EventBody.Change` after the runner returns.
2. **Cap.** `CommandActor.readCapped` keeps the first `maxOutputLines` (1000) lines, sets `truncated` on more, and reads to end of stream; `outputChildOps` appends `output truncated`.
3. **Re-run and zero lines.** `materialise` emits `Op.Replace` from the children of the Graph read at exit (`run.getGraph ()`), so a re-run replaces them and zero lines replaces them with `[]`.
4. No Missing, Partial, Wrong, Extra, or Unnamed finding.

## 3. Arch

1. No findings. `CommandActor` uses `ProcessExec.start` (the `ProcessExec.startInfo` wrapper) and `ExprRun.materialise` as the module map names. The exit-code `Op.SetClasses` in the same Change stays with [04 — The actor handles stderr and the exit code](04-actor-handles-stderr-and-exit-code.md).

## 4. Tests

1. **Suite.** `scripts/check-test.sh 40580` printed `DONE` and `/tmp/ambit-full-suite-20261218-015425.log`. The log ends `==> full suite finished`. `tests/Server.Tests` passed 851, failed 0, skipped 1. `tests/Shared.Tests` passed 1978, failed 0, skipped 4.
2. **Named tests.** `tests/Server.Tests/CommandActorTests.fs`:
   - ``CommandActor replaces prior children with one plain owned child per stdout line`` checks Owner, `Normal`, no classes, and text per line, and that the seeded child is gone.
   - ``CommandActor clears prior children when stdout has no lines`` checks two seeded children become none.
   - ``CommandActor re-run replaces the children of the first run`` checks two children after run one and only `second` after run two.
   - ``CommandActor keeps 1000 stdout lines then output truncated and drains to exit`` runs `productionRunner` on `seq 1 20000` (`cmd /c for /L` on Windows), past the pipe buffer, and checks `1`..`1000` then `output truncated`.
3. **Test helpers.** `createCommandHostWith`, `createCommandHost`, `seedRootCommand`, `startCommand`, `childRows`, `textsOf`, `linesRunner`, and `newCommandDataDir` in `tests/Server.Tests/CommandActorTests.fs`; `newTempDir` and `testCaller` in `tests/Server.Tests/TestBackend.fs`.

## 5. Miss

1. No findings.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

1. **Problem.** `plan/command-line-actor/arch.md` §3 AMBLE child materialisation and §5 Module map keep `[ ] Make materialise public` unchecked after this change. **Fix.** Check both lines.
