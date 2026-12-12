# 01 — Add an About command

Ticket: [[01-add-an-about-command-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `799cf1cb` on `cursor/about-command-ticket-f4c2` is [01: Add an About command](https://github.com/abaljeu/ambit/pull/728). The range is `origin/staging...HEAD`. The merge base is `6c36f358`, the tip of `origin/staging`.

`Commands.aboutOp` shows one line in `#cmd-last-result`. The line is `CommandEntry.productAboutLine` of the program version, the build date, and the server start time. Those three values come from the HTML `RouteAppShell.renderGambolHtml` serves for `GET /ambit`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The command on this machine is `python3`. The new functions are under the 40-line limit. The longest new function is `Commands.aboutOp` at 8 lines. The scan printed one limit line: `tests/Shared.Tests/CommandEntryTests.fs:64 LONG (132)`.
- **Hard.** [F# source](../../../../.agents/rules/fsharp-source.md) says 100 characters or less per line on source code. In ``productAboutLine names Ambit, the version, the build date, and the start``, the `Assert.Equal` expected string is 132 characters: `Ambit. A structured document and plan tool. Version abc123. Built 2026-12-12 09:00:00 ET. Started 2026-12-12 09:01:00 ET.`
- **Judgement.** No findings. `AmbitApp.create` takes seven positional arguments. Process step 2 requires `processStartUtc` as the last argument, and the function already listed one argument per `AmbitApp` field. [Smell baseline](../../../../plan/context/SMELLS.md) suppresses that Argument Count smell.
- **Rules.** Function length and file length stay inside the F# source rule cited above. `aboutOp` is 8 lines. `productAboutLine` is 7 lines. `readProductVersion` and `readDeployStamp` are 2 lines each. The new public names are more than one word. `BuildInfo` keeps `[<RequireQualifiedAccess>]`. The diff uses `let` bindings and 4-space indents. [Core API](../../../../.agents/rules/core-api.md) is unchanged. The plan diff matches [Refer by name](../../../../.agents/rules/refer-by-name.md). Each new markdown link occurs once in its file, per [Writing markdown](../../../../.agents/rules/writing-markdown.md).

## 2. Spec

- **Product name and purpose.** `CommandEntry.productAboutLine` returns `Ambit. A structured document and plan tool. Version <version>. Built <built>. Started <started>.`
- **Program version.** `RouteAppShell.renderGambolHtml` sets `window.__VERSION__` from `BuildInfo.programVersion`. `JsInterop.readProductVersion` reads that global and returns `unknown` when the global is absent. `Commands.aboutOp` passes that read as `version`.
- **Build date.** `RouteAppShell.createBuildStamps` still freezes `deployUtc` and formats `DeployStamp` as `yyyy-MM-dd HH:mm:ss ET`. `renderGambolHtml` still writes that stamp as `window.__BUILD__`. `JsInterop.readDeployStamp` reads it. `Commands.aboutOp` passes that read as `built`. `scripts/_deploy.sh` is unchanged in this range.
- **Server start.** `Main.configureApplication` binds `processStartUtc` to `DateTime.UtcNow` immediately before the `dataDirResult` match, stores it with `AmbitApp.create`, and calls `ErrorLog.appendProcessStart` with the program version and no second clock. `RouteAppShell.createBuildStamps` sets `DeployEpochSec` to the epoch of `this.ProcessStartUtc`. `renderGambolHtml` writes that epoch as `window.__BUILD_TS__`. `Commands.aboutStartedText` uses `JsInterop.epochSecToTorontoString` when `JsInterop.readBuildEpochSec` is greater than `0`, and `unknown` when the epoch is `0`.
- **Palette.** `CommandEntry.allCommands` appends `About` after `CheckGraph`, with `name = "About"`, `keys = []`, `keyScope = SelectionOrEditing`, and `iconId = None`. `Commands.commandRegistry` registers `cmd About`. `Controller.paletteRunOp` and the palette click in `Overlays` run that op through `Controller.withDiagnostic`, so `#cmd-last-result` shows `About: ` plus the sentence.
- **Page.** `doc/user/reference/commands/about.md` follows the Check graph section in `doc/user/reference/commands/run.md`. The Commands index links that page.
- **Compile order.** The move in `src/Server/Gambol.Server.fsproj` is the minimal correct change. That file is outside Inputs. F# compiles files in listed order, and a later file is the file that can name an earlier module. `BuildInfo` has `[<RequireQualifiedAccess>]` and its body is the binding `programVersion`, so it compiles in the new place. Process step 5 requires `RouteAppShell.renderGambolHtml` to name `BuildInfo.programVersion`. The old list compiled `BuildInfo.fs` after `RouteAppShell.fs`. The edit moves that one `Compile` line to immediately before `RouteAppShell.fs` and removes it from the old place. Passing the string from `Main.configureApplication`, copying the `dev` binding, or moving the script out of `renderGambolHtml` would drop process step 5 or add a second version source. `scripts/_deploy.sh` stamps `src/Server/BuildInfo.fs` only. The three values stay in the HTML from `GET /ambit`. `01-build.md` records this move as the deviation.

## 3. Arch

- No findings. The arch check uses [About command](../../map.md). That map places the read on the HTML from `GET /ambit` and the show in `#cmd-last-result`. The diff follows that path. `RouteRegistration.registerRunningPersistence` still calls `RouteAppShell.createBuildStamps` once and still passes `stamps.DeployEpochSec ()` as `buildEpochSec`.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2754` printed `DONE` and `/tmp/ambit-full-suite-20261212-215444.log`.
- **Server.** `scripts/agent-test.sh --full` passed 840, failed 0, skipped 1. Total 841.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared.** The same run passed 1966, failed 1, skipped 4. Total 1971.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **Shared fail.** ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` throws `KeyNotFoundException` on `next.graph.nodes.[suffixId]`. The stack is `tests/Shared.Tests/SplitOriginTraceTests.fs` line 216. `src/Shared` in this range changes `CommandEntry.fs` only. The test file and `ResidentProjection.applyOpsForSync` match `origin/staging`.
- **Sentence.** ``productAboutLine names Ambit, the version, the build date, and the start`` calls `CommandEntry.productAboutLine` with `abc123`, `2026-12-12 09:00:00 ET`, and `2026-12-12 09:01:00 ET`, and asserts the About sentence named in Inputs.
- **Union.** ``allCommands has unique ids for every CommandId case`` reflects `CommandId` with `FSharpType.GetUnionCases` and asserts the same count, distinct `id` values, and the same case set as `allCommands`. `About` is one of those cases.
- **Route log.** ``registerPersistenceAndRoutes logs file-agent load failure`` calls `AmbitApp.create` with `DateTime.UtcNow` as the last argument, then `RouteRegistration.registerPersistenceAndRoutes`, and asserts one `ROUTE-REGISTRATION-FAILURE` line containing `invalid ref line`.
- **Helpers.** `newTempDir` and `readErrorsLog` live in `tests/Server.Tests/TestBackend.fs`. `configFrom` lives in `tests/Server.Tests/RouteRegistrationLogTests.fs`. The sentence fact calls `CommandEntry.productAboutLine`. The union fact uses `FSharp.Reflection`.
- **Client compile.** The Server.Tests build produced `Gambol.Client.dll` before the server run, so `Commands.aboutOp`, `JsInterop.readProductVersion`, and `JsInterop.readDeployStamp` compiled with the reordered server project.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` fails. The `nodes` lookup of `suffixId` throws `KeyNotFoundException` in `tests/Shared.Tests/SplitOriginTraceTests.fs`.
- **Fix.** The owner of `ResidentProjection.applyOpsForSync` fixes that fact. This ticket keeps its `src/Shared` diff on `CommandEntry.fs`.
- **Confirm.** This item is open for a decision.
