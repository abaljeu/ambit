# 13 — Program version in the error log
**Status**: cancelled
2026-12-08 — Alan: obsolete; struck from the index.
One job: The Server appends one `START` line to `<dataDir>/SYSTEM/errors.log` each time the process starts, and that line holds the program version. A reader of the log can match the log to the git commit the server was published from. [Program version in the error log](plan/fix-children-wipe/project.md) in the Decisions list is the reason.

Type: coding
Blockers: none

## Inputs

### Working

#### Version

[x] `Gambol.Client.BuildInfo.buildNumber` in `src/Client/BuildInfo.fs` is `let buildNumber = "dev"`.
[x] Server `programVersion` is the new binding in `src/Server/BuildInfo.fs`. Client `buildNumber` stays in `src/Client/BuildInfo.fs`.
[x] `src/Server/Gambol.Server.fsproj` compiles `ErrorLog.fs` and, later, `Server.fs`. The compile list has no `BuildInfo.fs` item.
[x] `src/Server/Gambol.Server.fsproj` has no `AssemblyInformationalVersion` and no git-commit property.
[x] `scripts/_deploy.sh` runs `dotnet publish src/Server -c Release -o ./publish`. That script has no `git rev-parse` step and no version write.
[x] `cleanup` in `scripts/_deploy.sh` is the function on `trap cleanup EXIT`.
[x] The script's paths (`src/Server`, `scripts/start.sh`) are from the repo root.

#### Error log

[x] `ErrorLog.logPath` in `src/Server/ErrorLog.fs` has signature `string -> string` and returns `<dataDir>/SYSTEM/errors.log`.
[x] `ErrorLog.formatLine` in `src/Server/ErrorLog.fs` is private with signature `DateTime -> string -> string -> string`.
[x] `ErrorLog.formatLine` builds `sprintf "%s %s %s" (utc.ToString("o")) kind (oneLine detail)`.
[x] `ErrorLog.append` in `src/Server/ErrorLog.fs` has signature `string -> string -> string -> unit`.
[x] `ErrorLog.append` writes one line through `formatLine` and `tryAppendLine`. A write error ends the call.
[x] `ErrorLog.appendLine` opens `FileMode.Append`, `FileAccess.Write`, and `FileShare.Read`.

#### Process start

[x] `Main.configureApplication` in `src/Server/Server.fs` has signature `bool -> Main.ServerLocation -> WebApplication -> unit`.
[x] `Main.main` in `src/Server/Server.fs` calls `configureApplication` once, then `app.Run()`.
[x] `Main.configureApplication` binds `dataDirResult` from `resolveDataDir`. The `Ok dataDir` arm calls `HttpResponseLog.register`. The function then calls `RouteRegistration.registerPersistenceAndRoutes`.
[x] The `ErrorLog` writers on this tree are the kinds in the error-log doc. `Main.configureApplication` is outside that list.
[x] `Main.resolveDataDir` reads `config.["DataDir"]`. An absolute `DataDir` is the directory `DataDir.resolve` creates.
[x] `DataDir.normalize` appends a trailing separator. `Path.Combine` on that path and on the temp directory passed as `DataDir` both name `<dataDir>/SYSTEM/errors.log`.

#### Tests to copy

[x] ``append writes one timestamped line`` in `tests/Server.Tests/ErrorLogTests.fs` calls `ErrorLog.append` and asserts the kind, the detail, and a parseable UTC prefix.
[x] ``append never truncates content written before this process started`` in `tests/Server.Tests/ErrorLogTests.fs` seeds `2026-01-01T00:00:00.0000000Z PRIOR-RUN before restart` and asserts that line stays.
[x] ``upload-error-report appends ERROR-REPORT to SYSTEM http-responses.log`` in `tests/Server.Tests/HttpResponseLogTests.fs` starts `WebApplicationFactory<Program>` with `DataDir`, `Persistence:Mode` `file`, and an empty `DB_CONNECTION_STRING`.
[x] `readErrorsLog` in `tests/Server.Tests/TestBackend.fs` opens `ErrorLog.logPath` with `FileShare.ReadWrite`.
[x] `tests/Server.Tests/ErrorLogTests.fs` opens `Gambol.Server.Tests.TestBackend`.

### Reference

[x] [Size limit](plan/context/size-limit.md) allows 8 source files and 4 tests. This ticket changes 5 source files, adds 3 tests, and edits the error-log doc.
[x] [13 — Program version in the error log scope](plan/fix-children-wipe/reports/13-program-version-in-error-log-scope.md) is the scope report for this ticket.
[x] [Error log](doc/current/error-log.md) lists the kinds under ## Entries and the writers under ## Sources.

## Do not load

[x] `src/Client/BuildInfo.fs` stays `let buildNumber = "dev"`.
[x] `ErrorLog.formatLine`, `ErrorLog.appendLine`, and `FileShare.Read` stay as they are.
[x] The existing kind strings stay as they are. `START` is the added kind.
[x] `BuildFableBeforePublish` in `src/Server/Gambol.Server.fsproj` stays as it is. The fsproj edit adds the `BuildInfo.fs` compile item only.
[x] The version stamp is the `scripts/_deploy.sh` edit in Process. The SSH steps in that script stay as they are.
[x] The check runs the lines in Check. `scripts/_deploy.sh` stays out of that run.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. When a scope report for the ticket already exists, apply this step only to the lines that Existing scope report in Cursor scope names.
2. [x] Expand `src/Server/BuildInfo.fs`. Namespace `Gambol.Server`. Module `BuildInfo` with `[<RequireQualifiedAccess>]`. `programVersion` is the string `dev`.
3. [x] Change `src/Server/Gambol.Server.fsproj`. Add `<Compile Include="BuildInfo.fs" />` immediately before `<Compile Include="Server.fs" />`.
4. [x] Change `scripts/_deploy.sh`. Before `dotnet publish`, save the bytes of `src/Server/BuildInfo.fs` and replace the line `let programVersion = "dev"` with `programVersion` set to `git rev-parse HEAD` from the repo root. A missing `dev` line stops the script before publish. `cleanup` restores the saved bytes on EXIT, so the committed source stays `dev` and the published assembly keeps the commit.
5. [x] Expand `src/Server/ErrorLog.fs` with `appendProcessStart`. Signature `string -> string -> unit`. The body is `append dataDir "START" version`.
6. [x] Change the `Ok dataDir` arm of `Main.configureApplication` in `src/Server/Server.fs`. The first call in that arm is `ErrorLog.appendProcessStart dataDir BuildInfo.programVersion`, before `HttpResponseLog.register` and before `RouteRegistration.registerPersistenceAndRoutes`. The `appendProcessStart` call sits in the `Ok dataDir` arm only.
7. [x] Expand `doc/current/error-log.md`. Under ## Sources, add `START` for `Main.configureApplication` and `BuildInfo.programVersion`. Under ## Entries, add one `START` fact: one line when the data directory resolves, and the detail is `BuildInfo.programVersion`.
8. [x] Expand `tests/Server.Tests/ErrorLogTests.fs` with the three tests Outputs names.

## Outputs

[x] `src/Server/BuildInfo.fs`
[x] `src/Server/Gambol.Server.fsproj`
[x] `scripts/_deploy.sh`
[x] `src/Server/ErrorLog.fs`
[x] `src/Server/Server.fs`
[x] `doc/current/error-log.md`
[x] `tests/Server.Tests/ErrorLogTests.fs` — ``appendProcessStart writes START with the program version``
[x] `tests/Server.Tests/ErrorLogTests.fs` — ``appendProcessStart keeps a prior errors.log line``
[x] `tests/Server.Tests/ErrorLogTests.fs` — ``a server process start appends one START line``
[x] ``appendProcessStart writes START with the program version`` calls `ErrorLog.appendProcessStart` with detail `abc1234` and reads the line with `File.ReadAllText`. The second field is `START`. The third field is `abc1234`.
[x] ``appendProcessStart keeps a prior errors.log line`` seeds the prior-run line from ``append never truncates content written before this process started``, then calls `ErrorLog.appendProcessStart`. The prior line stays line 1. Line 2 has kind `START`.
[x] ``a server process start appends one START line`` starts `WebApplicationFactory<Program>` with the `DataDir` keys from ``upload-error-report appends ERROR-REPORT to SYSTEM http-responses.log``, calls `CreateClient()`, and reads `readErrorsLog` on that temp directory. The first line's second field is `START`. Its third field is `BuildInfo.programVersion`. One line has kind `START`.

## Stop when

[x] Rewrite `plan/fix-children-wipe/issues/13-program-version-in-error-log/13-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the edit changes a kind other than the new `START` line.
[ ] Stop when the published `programVersion` is a value other than `git rev-parse HEAD`.
[ ] Stop when the script exits with `programVersion` still set to that commit.
[ ] Stop when the `Error` arm of `dataDirResult` calls `appendProcessStart`.
[ ] Stop when the edit contradicts Decision **Program version in the error log** in the project file linked from the One job line.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``appendProcessStart writes START with the program version``
  - `tests/Server.Tests`: ``appendProcessStart keeps a prior errors.log line``
  - `tests/Server.Tests`: ``a server process start appends one START line``
[x] All executed tests pass.
[x] Rewrite `plan/fix-children-wipe/issues/13-program-version-in-error-log/13-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
