# 01 — Add an About command
**Status**: review
One job: A person runs About from the command palette and sees Ambit, its purpose as a structured document and plan tool, the program version, the build date, and the server start time. The job is Alan's ask on 2026-12-12.

Type: normal
Blockers: none

## Decisions

1. Alan, 2026-12-12: the version, the build date, and the server start time are in the HTML the Browser fetches on its initial download. `RouteAppShell.renderGambolHtml` writes them into the script it injects in `gambol.template.html`, and `GET /ambit` serves that HTML. The three values stay fixed for the life of that server run.
2. Alan, 2026-12-12: the server start time is the `DateTime.UtcNow` bound in `Main.configureApplication` for the `ErrorLog.appendProcessStart` call. `AmbitApp` stores that instant. `RouteAppShell.createBuildStamps` uses it for `DeployEpochSec`, so `window.__BUILD_TS__` and the existing poll `buildEpochSec` are that same instant.

## Done

[x] The palette command About shows the product name Ambit.
[x] The palette command About shows the purpose as a structured document and plan tool.
[x] The palette command About shows the program version.
[x] The palette command About shows the build date.
[x] The palette command About shows the server start time.

## Inputs

### Working

#### Version

[x] `BuildInfo.programVersion` in `src/Server/BuildInfo.fs` is the string `dev`. The module `BuildInfo` has `[<RequireQualifiedAccess>]`.
[x] `scripts/_deploy.sh`, before `dotnet publish`, replaces `let programVersion = "dev"` with `git rev-parse HEAD`. `cleanup` on `trap EXIT` restores `src/Server/BuildInfo.fs`.
[x] `buildNumber` in `src/Client/BuildInfo.fs` is `dev`.
[x] [13 — Program version in the error log](plan/fix-children-wipe/issues/13-program-version-in-error-log/13-program-version-in-error-log-ticket.md) owns `ErrorLog.appendProcessStart` in `src/Server/ErrorLog.fs`. The signature is `(dataDir: string) -> (version: string) -> unit`. `Main.configureApplication` in `src/Server/Server.fs` calls it in the `Ok dataDir` arm of `dataDirResult`.

#### Build date

[x] `Directory.Build.props`, `Directory.Build.targets`, and the fsproj files have no build-date property and no product `Version` property.
[x] `scripts/_deploy.sh` stamps `programVersion` and stamps no date.
[x] `RouteAppShell.createBuildStamps` in `src/Server/RouteAppShell.fs` freezes `deployUtc` as the max of the server assembly last-write UTC and the page-artifact last-write UTC. `DeployStamp` formats that instant as `yyyy-MM-dd HH:mm:ss ET`. `renderGambolHtml` writes it as `window.__BUILD__`.
[x] The About build date is that existing `DeployStamp`. The slice adds no date line to `scripts/_deploy.sh`.

#### Server start

[ ] `createBuildStamps` today sets `processStartUtc = DateTime.UtcNow` inside that function. `DeployEpochSec` returns the Unix epoch seconds of that instant. `renderGambolHtml` writes it as `window.__BUILD_TS__`.
[x] `DeployEpochSec` and `window.__BUILD_TS__` use the instant stored on `AmbitApp` from `Main.configureApplication`.
[x] `RouteRegistration.registerPersistenceAndRoutes` passes `stamps.DeployEpochSec ()` as `buildEpochSec` to `Api.postPoll`, `Api.postLoad`, and both `Api.postEvents` calls. That argument stays.

#### Injection and read

[x] `RouteAppShell.renderGambolHtml` replaces `</head>` with a `<script>`. The script sets `window.__BUILD__`, `window.__PAGE_BUILD__`, `window.__BUILD_TS__`, `window.__PAGE_BUILD_TS__`, and `window.__DB_PRESENT__`. The served page is `GET /ambit` from `registerAppShellRoute`, reading `wwwroot/gambol.template.html`.
[x] The same script sets `window.__VERSION__` to `BuildInfo.programVersion`, a `dev` string or a git commit hex, inside double quotes.
[x] `JsInterop.readBuildEpochSec` in `src/Client/JsInterop.fs` reads `window.__BUILD_TS__` and returns `0` when the global is absent. `JsInterop.epochSecToTorontoString` formats an epoch as `yyyy-MM-dd HH:mm:ss ET`.
[x] `JsInterop.readProductVersion` reads `window.__VERSION__` and returns `unknown` when the global is absent.
[x] `JsInterop.readDeployStamp` reads `window.__BUILD__` and returns `unknown` when the global is absent.
[x] `Controller.setCmdLastResultDisplay` in `src/Client/Controller.fs` writes `#cmd-last-result` `textContent` from `CmdLastResult.formatDisplay`. `Controller.withDiagnostic` stamps the registry command name onto a result the op already set.
[x] `CommandId` is a union in `src/Shared/CommandEntry.fs`. `allCommands` is the metadata table. `commandRegistry` in `src/Client/Commands.fs` is the palette list. `CommandEntry.displayName` looks up `allCommands`.
[x] ``allCommands has unique ids for every CommandId case`` in `tests/Shared.Tests/CommandEntryTests.fs` requires one `allCommands` row per union case.
[x] The `CheckGraph` row in `allCommands` has `name = "Check graph"`, `keys = []`, `keyScope = SelectionOrEditing`, and `iconId = None`. `commandRegistry` registers it with `cmd CheckGraph`.
[ ] `AmbitApp.create` in `src/Server/AmbitApp.fs` takes `config`, `auth`, `publicAssetBaseOpt`, `dataDirResult`, `app`, and `httpLogFile`, in that order. Callers are `Main.configureApplication` and ``registerPersistenceAndRoutes logs file-agent load failure`` in `tests/Server.Tests/RouteRegistrationLogTests.fs`.
[x] `AmbitApp.create` takes `processStartUtc` after `httpLogFile` and stores it as `ProcessStartUtc`. The same two callers pass that argument.
[x] `RouteAppShell.createBuildStamps` takes `(this: AmbitApp)` and returns `RouteAssets * BuildStamps`.
[x] `CommandEntry.productAboutLine` takes `version`, `built`, and `started`, and returns `Ambit. A structured document and plan tool. Version <version>. Built <built>. Started <started>.`

### Reference

[x] Ticket rules are `plan/context/ticket-rules.md`.
[x] 13 — Program version in the error log is the version stamp named under Version.
[x] [Check graph](doc/user/reference/commands/run.md) is the palette-only command page this command's page follows.
[x] [Commands](doc/user/reference/commands.md) is the command index.

## Do not load

[ ] Closed: `src/Client/BuildInfo.fs`. `buildNumber` stays `dev`.
[ ] Closed: a new HTTP endpoint, a capabilities field, and a poll response field. The three values ride in the HTML from `GET /ambit`.
[ ] Closed: the command dock. About has `iconId = None`.
[ ] Closed: `scripts/_deploy.sh`. The version stamp stays as it is.
[ ] Closed: `GLOSSARY.md`, and a separate spec file. The job is Alan's ask.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Expand `AmbitApp` in `src/Server/AmbitApp.fs` with `ProcessStartUtc : DateTime`. Expand `AmbitApp.create` with that value as the last argument, and store it on the record.
3. [x] Change `Main.configureApplication` in `src/Server/Server.fs`. Bind `processStartUtc` to `DateTime.UtcNow` immediately before the `dataDirResult` match. The `Ok dataDir` arm calls `ErrorLog.appendProcessStart` and takes no second clock. Pass `processStartUtc` into `AmbitApp.create`.
4. [x] Change `RouteAppShell.createBuildStamps` in `src/Server/RouteAppShell.fs`. `DeployEpochSec` returns the epoch of `this.ProcessStartUtc`. `deployUtc` and `DeployStamp` stay as they are. The function signature stays `(this: AmbitApp)`.
5. [x] Change `RouteAppShell.renderGambolHtml` in `src/Server/RouteAppShell.fs`. The existing head script also sets `window.__VERSION__` from `BuildInfo.programVersion`.
6. [x] Expand `src/Client/JsInterop.fs` with `readProductVersion` and `readDeployStamp`, beside `readBuildEpochSec`. An absent global returns `unknown`.
7. [x] Expand `CommandId` and `allCommands` in `src/Shared/CommandEntry.fs`. Append `About` after `CheckGraph`, with `name = "About"`, `keys = []`, `keyScope = SelectionOrEditing`, and `iconId = None`. Add `productAboutLine`.
8. [x] Expand `commandRegistry` in `src/Client/Commands.fs` with `cmd About`. The op sets `CmdLastResult.Detail` to `productAboutLine` of `readProductVersion ()`, `readDeployStamp ()`, and the start text. The start text is `epochSecToTorontoString` of `readBuildEpochSec ()` when that epoch is greater than `0`, and `unknown` when the epoch is `0`.
9. [x] Add `doc/user/reference/commands/about.md` in the shape of the Check graph page, and link it from the Commands index.
10. [x] Add ``productAboutLine names Ambit, the version, the build date, and the start`` in `tests/Shared.Tests/CommandEntryTests.fs`. The fact calls `productAboutLine` with a version, a build date, and a start time, and asserts the sentence in Inputs.
11. [x] Change the `AmbitApp.create` call in ``registerPersistenceAndRoutes logs file-agent load failure`` so the last argument is `DateTime.UtcNow`.

## Outputs

[x] `src/Server/Server.fs`
[x] `src/Server/AmbitApp.fs`
[x] `src/Server/RouteAppShell.fs`
[x] `src/Client/JsInterop.fs`
[x] `src/Client/Commands.fs`
[x] `src/Shared/CommandEntry.fs`
[x] `doc/user/reference/commands/about.md`
[x] `doc/user/reference/commands.md`
[x] `tests/Shared.Tests/CommandEntryTests.fs` — ``productAboutLine names Ambit, the version, the build date, and the start``
[x] ``productAboutLine names Ambit, the version, the build date, and the start`` calls `CommandEntry.productAboutLine` with sample `version`, `built`, and `started` strings and asserts the return value is the About sentence named in Inputs.
[x] `tests/Shared.Tests/CommandEntryTests.fs` — ``allCommands has unique ids for every CommandId case``
[x] ``allCommands has unique ids for every CommandId case`` reflects `CommandId` union cases and asserts `allCommands` has the same count, distinct `id` values, and the same case set as the union.
[x] `tests/Server.Tests/RouteRegistrationLogTests.fs` — ``registerPersistenceAndRoutes logs file-agent load failure``
[x] ``registerPersistenceAndRoutes logs file-agent load failure`` calls `AmbitApp.create` and `RouteRegistration.registerPersistenceAndRoutes` with a temp data dir and an invalid `.amb` ref line, then asserts the data-dir error log contains one `ROUTE-REGISTRATION-FAILURE` line with `invalid ref line`.

## Stop when

[x] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the version, the build date, or the server start time leaves the HTML from `GET /ambit`.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``productAboutLine names Ambit, the version, the build date, and the start``
  - `tests/Shared.Tests`: ``allCommands has unique ids for every CommandId case``
  - `tests/Server.Tests`: ``registerPersistenceAndRoutes logs file-agent load failure``
[x] All executed tests pass.
[x] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
