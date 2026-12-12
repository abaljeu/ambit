# 01 — Add an About command

Ticket: [[01-add-an-about-command-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `473804cc` on `cursor/about-command-ticket-f4c2` is [01: Add an About command](https://github.com/abaljeu/ambit/pull/728). The range is `origin/staging...HEAD`. The merge base is `6c36f358`, the tip of `origin/staging`.

`CommandEntry.productAboutLine` returns `Ambit. An editor of influence. Version <version>. Built <built>. Started <started>.` `Commands.aboutOp` places that sentence in `#cmd-last-result`. The program version, the build date, and the server start time come from the HTML `RouteAppShell.renderGambolHtml` serves for `GET /ambit`.

`plan/about-command/spec.md` and `plan/about-command/arch.md` are absent. Section 2 uses the ticket. Section 3 uses the map.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The scan printed no LONG line. The longest new function is `Commands.aboutOp` at 8 lines. `CommandEntry.productAboutLine` is 7 lines. `Commands.aboutStartedText` is 4 lines. `JsInterop.readProductVersion` and `JsInterop.readDeployStamp` are 2 lines each.
- **Line length.** [F# source](.agents/rules/fsharp-source.md) says 100 characters or less per line on source code. Commit `473804cc` splits the expected sentence in ``productAboutLine names Ambit, the version, the build date, and the start`` into four strings. Those lines are 41, 28, 42, and 44 characters. The format string in `CommandEntry.productAboutLine` is 74 characters.
- **Judgement.** No findings. `AmbitApp.create` takes seven positional arguments. Process step 2 requires `processStartUtc` as the last argument, and the function lists one argument per `AmbitApp` field. [Smell baseline](plan/context/SMELLS.md) Argument Count stays suppressed for that shape.
- **Rules.** Function length and file length stay inside the F# source rule cited above. The new public names are more than one word. `BuildInfo` keeps `[<RequireQualifiedAccess>]`. The diff uses `let` bindings and 4-space indents. [Core API](.agents/rules/core-api.md) is unchanged. The plan diff matches [Refer by name](.agents/rules/refer-by-name.md). Each new markdown link occurs once in its file, per [Writing markdown](.agents/rules/writing-markdown.md).

## 2. Spec

- **Product name.** `CommandEntry.productAboutLine` starts the sentence with `Ambit.`
- **Purpose.** `CommandEntry.productAboutLine` says `An editor of influence.` Commit `473804cc` sets that phrase in the ticket, in `productAboutLine`, and in the fact. The four expected strings join to `Ambit. An editor of influence. Version abc123. Built 2026-12-12 09:00:00 ET. Started 2026-12-12 09:01:00 ET.`
- **Wrong.** [About](doc/user/reference/commands/about.md) section About, line "What it does", says the purpose is a structured document and plan tool. The ticket names the purpose as an editor of influence.
- **Program version.** `RouteAppShell.renderGambolHtml` sets `window.__VERSION__` from `BuildInfo.programVersion`. `JsInterop.readProductVersion` reads that global and returns `unknown` when the global is absent. `Commands.aboutOp` passes that read as `version`.
- **Build date.** `RouteAppShell.createBuildStamps` freezes `deployUtc` and formats `DeployStamp` as `yyyy-MM-dd HH:mm:ss ET`. `renderGambolHtml` writes that stamp as `window.__BUILD__`. `JsInterop.readDeployStamp` reads it. `Commands.aboutOp` passes that read as `built`. `scripts/_deploy.sh` is unchanged in this range.
- **Server start.** `Main.configureApplication` binds `processStartUtc` to `DateTime.UtcNow` immediately before the `dataDirResult` match, stores it with `AmbitApp.create`, and calls `ErrorLog.appendProcessStart` with the program version. `RouteAppShell.createBuildStamps` sets `DeployEpochSec` to the epoch of `this.ProcessStartUtc`. `renderGambolHtml` writes that epoch as `window.__BUILD_TS__`. `Commands.aboutStartedText` uses `JsInterop.epochSecToTorontoString` when `JsInterop.readBuildEpochSec` is greater than `0`, and `unknown` when the epoch is `0`.
- **Palette.** `CommandEntry.allCommands` appends `About` after `CheckGraph`, with `name = "About"`, `keys = []`, `keyScope = SelectionOrEditing`, and `iconId = None`. `Commands.commandRegistry` registers `cmd About`. `Controller.paletteRunOp` and the palette click in `Overlays` run that op through `Controller.withDiagnostic`, so `#cmd-last-result` shows `About: ` plus the sentence.
- **Page.** The About page follows the Check graph section in [Run](doc/user/reference/commands/run.md). The Commands index links that page. The purpose sentence on the page is the Wrong item above.
- **Compile order.** The move in `src/Server/Gambol.Server.fsproj` places `BuildInfo.fs` immediately before `RouteAppShell.fs`. Process step 5 requires `RouteAppShell.renderGambolHtml` to name `BuildInfo.programVersion`. `01-build.md` records this move.

## 3. Arch

- No findings. The arch check uses [About command](plan/about-command/map.md). That map places the read on the HTML from `GET /ambit` and the show in `#cmd-last-result`. The diff follows that path. `RouteRegistration.registerRunningPersistence` calls `RouteAppShell.createBuildStamps` once. `RouteRegistration.registerStateRoutes` passes `stamps.DeployEpochSec ()` as `buildEpochSec` to `Api.postPoll`, `Api.postLoad`, and both `Api.postEvents` calls.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2762` printed `DONE` and `/tmp/ambit-full-suite-20261212-221432.log`. Shared.Tests returned non-zero, so the log has no `full suite finished` line. Server.Tests and Shared.Tests both finished.
- **Server.** Passed 840, failed 0, skipped 1. Total 841.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared.** Passed 1966, failed 1, skipped 4. Total 1971.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Shared skip.** ``listForPush without git still returns walk``
- **Shared fail.** ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` throws `KeyNotFoundException` on `next.graph.nodes.[suffixId]`. The stack is `tests/Shared.Tests/SplitOriginTraceTests.fs` line 216. That fact is the only failure. `tests/Shared.Tests/SplitOriginTraceTests.fs` and `src/Shared/ResidentProjection.fs` match `origin/staging`.
- **Sentence.** ``productAboutLine names Ambit, the version, the build date, and the start`` calls `CommandEntry.productAboutLine` with `abc123`, `2026-12-12 09:00:00 ET`, and `2026-12-12 09:01:00 ET`, and asserts the About sentence named in Inputs.
- **Union.** ``allCommands has unique ids for every CommandId case`` reflects `CommandId` with `FSharpType.GetUnionCases` and asserts the same count, distinct `id` values, and the same case set as `allCommands`. `About` is one of those cases.
- **Route log.** ``registerPersistenceAndRoutes logs file-agent load failure`` calls `AmbitApp.create` with `DateTime.UtcNow` as the last argument, then `RouteRegistration.registerPersistenceAndRoutes`, and asserts one `ROUTE-REGISTRATION-FAILURE` line containing `invalid ref line`.
- **Helpers.** `newTempDir` and `readErrorsLog` live in `tests/Server.Tests/TestBackend.fs`. `configFrom` lives in `tests/Server.Tests/RouteRegistrationLogTests.fs`. The sentence fact calls `CommandEntry.productAboutLine`. The union fact uses `FSharp.Reflection`.
- **Client compile.** The Server.Tests build produced `Gambol.Client.dll` before the server run, so `Commands.aboutOp`, `JsInterop.readProductVersion`, and `JsInterop.readDeployStamp` compiled with the reordered server project.

## 5. Miss

- **Wrong.** `doc/user/reference/commands/about.md` section About, line "What it does", names the purpose as a structured document and plan tool. The ticket names the purpose as an editor of influence. The fact ``productAboutLine names Ambit, the version, the build date, and the start`` in `tests/Shared.Tests/CommandEntryTests.fs` already asserts the sentence. This Wrong returns the ticket to build.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` fails. The `nodes` lookup of `suffixId` throws `KeyNotFoundException` in `tests/Shared.Tests/SplitOriginTraceTests.fs` line 216.
- **Fix.** The owner of `ResidentProjection.applyOpsForSync` fixes that fact. This ticket keeps its `src/Shared` diff on `CommandEntry.fs`.
- **Confirm.** This request says the failure is known on `origin/staging` and is handled elsewhere. Accepted. The fact is out of scope for this ticket. It is the only failure in this run.

## Fix brief

- Read `src/Shared/CommandEntry.fs` function `productAboutLine`.
- Read `tests/Shared.Tests/CommandEntryTests.fs` fact ``productAboutLine names Ambit, the version, the build date, and the start``. The fact stays.
- Change `doc/user/reference/commands/about.md` section About, line "What it does", so the purpose is an editor of influence.
