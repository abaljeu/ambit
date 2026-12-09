# [13 — Program version in the error log](../issues/13-program-version-in-error-log/13-program-version-in-error-log-ticket.md) — write-ticket scope

Slice (Alan, 2026-12-06). Each server process start appends one `START` line to `<dataDir>/SYSTEM/errors.log` with the git commit stamped at publish. No other `errors.log` line kinds change.

### Signatures

[ ] `ErrorLog.logPath` in `src/Server/ErrorLog.fs` has signature `string -> string`.
[ ] `ErrorLog.append` in `src/Server/ErrorLog.fs` has signature `string -> string -> string -> unit`.
[ ] `ErrorLog.appendForDataDir` in `src/Server/ErrorLog.fs` has signature `string option -> string -> string -> unit` and is `internal`.
[ ] `ErrorLog.appendProjectionRepair` in `src/Server/ErrorLog.fs` has signature `string option -> string -> unit`.
[ ] `ErrorLog.appendDbConnectionFallback` in `src/Server/ErrorLog.fs` has signature `string option -> string -> unit`.
[ ] `ErrorLog.appendStartupSweepFailure` in `src/Server/ErrorLog.fs` has signature `string option -> string -> unit`.
[ ] `ErrorLog.appendOutlineMismatch` in `src/Server/ErrorLog.fs` has signature `string option -> string -> unit`.
[ ] `ErrorLog.appendRouteRegistrationFailure` in `src/Server/ErrorLog.fs` has signature `string -> string -> unit`.
[ ] `ErrorLog.formatLine` in `src/Server/ErrorLog.fs` is `private` with signature `DateTime -> string -> string -> string`.
[ ] `ErrorLog.appendLine` in `src/Server/ErrorLog.fs` is `private` with signature `string -> string -> unit`.
[ ] `ErrorLog.tryAppendLine` in `src/Server/ErrorLog.fs` is `private` with signature `string -> string -> unit`.
[ ] `Bookkeeping.systemDir` in `src/Server/Bookkeeping.fs` has signature `string -> string`.
[ ] `Main.resolveDataDir` in `src/Server/Server.fs` has signature `string -> IConfiguration -> string`.
[ ] `Main.configureApplication` in `src/Server/Server.fs` has signature `bool -> Main.ServerLocation -> WebApplication -> unit`.
[ ] `Main.main` in `src/Server/Server.fs` has signature `string[] -> int` and is `[<EntryPoint>]`.
[ ] `Gambol.Client.BuildInfo.buildNumber` in `src/Client/BuildInfo.fs` is `let buildNumber = "dev"` with no explicit type annotation.
[ ] `RouteRegistration.registerPersistenceAndRoutes` in `src/Server/RouteRegistration.fs` has signature `AmbitApp -> AmbitApp`.
[ ] `RouteRegistration.registerRunningPersistence` in `src/Server/RouteRegistration.fs` is `private` with signature `AmbitApp -> AmbitApp`.
[ ] `AmbitApp.CreateBoot` in `src/Server/RouteRegistration.fs` is a member with return type `CoreBoot`.
[ ] `DatabaseSetup.resolveDbConnection` in `src/Server/DatabaseSetup.fs` has signature `PersistenceMode -> string -> string -> DbStatus`.
[ ] `Database.logLoadFallback` in `src/Server/Database.fs` is `private` with signature `string option -> string -> unit`.
[ ] `DbAgentStartupLog.writeSpan` in `src/Server/Core/DbAgentStartupLog.fs` is `private` with signature `string option -> string -> LogSpan option -> unit`.
[ ] `Gambol.Server.fsproj` target `BuildFableBeforePublish` in `src/Server/Gambol.Server.fsproj` runs `dotnet fable` and `npm run bundle` before `ComputeFilesToPublish`.
[ ] `cleanup` in `scripts/_deploy.sh` is a shell function registered on `trap cleanup EXIT`.

### Match sites

[ ] `ErrorLog.append` calls `tryAppendLine (logPath dataDir) (formatLine DateTime.UtcNow kind detail)` in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.appendForDataDir` calls `Option.iter (fun dir -> append dir kind detail)` in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.formatLine` builds `sprintf "%s %s %s" (utc.ToString("o")) kind (oneLine detail)` in `src/Server/ErrorLog.fs`.
[ ] `ErrorLog.oneLine` replaces `\r\n` and `\n` in the detail with `\n` in `src/Server/ErrorLog.fs`.
[ ] `Database.logLoadFallback` in `src/Server/Database.fs` calls `ErrorLog.append dir "LOAD-FALLBACK" reason` when `dataDir` is `Some dir`.
[ ] `Database.loadPersistedStateFor` in `src/Server/Database.fs` calls `logLoadFallback` on projection `Error` before returning an empty graph at `EventId.zero`.
[ ] `DatabaseSetup.resolveDbConnection` in `src/Server/DatabaseSetup.fs` calls `ErrorLog.appendDbConnectionFallback (Some dataDir) message` in the `with ex` arm after `eprintfn`.
[ ] `DatabaseSetup.logOutlineMismatch` in `src/Server/DatabaseSetup.fs` calls `ErrorLog.appendOutlineMismatch (Some dataDir) message`.
[ ] `DatabaseSetup.validateAmbNetworkAgainstDb` in `src/Server/DatabaseSetup.fs` calls `logOutlineMismatch` after `statusFromMatches`.
[ ] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` calls `ErrorLog.appendProjectionRepair dataDir message` on sweep `Ok`.
[ ] `DbAgent.recordStartupSweepFailure` in `src/Server/Core/DbAgent.fs` calls `ErrorLog.appendStartupSweepFailure loaded.liveSaveDataDir error`.
[ ] `DbAgent.startupPrelude` in `src/Server/Core/DbAgent.fs` calls `recordStartupSweepFailure` on sweep `Error`, sweep exception text, or `applyMaintenance` `Error`.
[ ] `DbAgentStartupLog.writeDecodeDrops` in `src/Server/Core/DbAgentStartupLog.fs` calls `writeSpan` with kind `"EVENT-DECODE-DROP"`.
[ ] `DbAgentStartupLog.recoverLogging` in `src/Server/Core/DbAgentStartupLog.fs` calls `writeSpan` with kind `"RECOVER-INVALID"`.
[ ] `RouteRegistration.recordRouteRegistrationFailure` in `src/Server/RouteRegistration.fs` calls `ErrorLog.appendRouteRegistrationFailure this.DataDir detail`.
[ ] `RouteRegistration.registerPersistenceAndRoutes` in `src/Server/RouteRegistration.fs` matches `DataDirResult`; on `Error ex` it calls `registerStartupError` only; on `Ok _` it calls `registerRunningPersistence` inside `try/with`, and on `with ex` calls `recordRouteRegistrationFailure`.
[ ] `AmbitApp.CreateBoot` in `src/Server/RouteRegistration.fs` calls `DatabaseSetup.resolveDbConnection` with `this.DataDir` during `registerRunningPersistence`.
[ ] `Main.main` in `src/Server/Server.fs` calls `configureApplication hasHead location app` once per process before `app.Run()`.
[ ] `Main.configureApplication` in `src/Server/Server.fs` resolves `dataDirResult` with `resolveDataDir`; on `Ok dataDir` it calls `HttpResponseLog.register dataDir app`; then `RouteRegistration.registerPersistenceAndRoutes ambit`.
[ ] `Main.configureApplication` does not call `ErrorLog` today.
[ ] `scripts/_deploy.sh` runs `dotnet fable src/Client --outDir src/Server/wwwroot --sourceMaps`, then `dotnet publish src/Server -c Release -o ./publish`, with no `git rev-parse` or version write step.
[ ] `Gambol.Server.fsproj` has no `AssemblyInformationalVersion`, `InformationalVersion`, or git-commit MSBuild property on this tree.
[ ] `RouteAppShell.createBuildStamps` in `src/Server/RouteAppShell.fs` reads `Assembly.GetExecutingAssembly().Location` last-write UTC; it does not read git commit or `BuildInfo`.

### Existing tests

[ ] ``append writes one timestamped line`` in `tests/Server.Tests/ErrorLogTests.fs` calls `ErrorLog.append` and asserts the file text contains `SOME-KIND some detail` and a parseable UTC timestamp prefix.
[ ] ``append is append-only: a later call keeps the earlier line`` in `tests/Server.Tests/ErrorLogTests.fs` asserts two lines stay in order after two `ErrorLog.append` calls.
[ ] ``append never truncates content written before this process started`` in `tests/Server.Tests/ErrorLogTests.fs` seeds a prior-run line then asserts it remains after `ErrorLog.append`.
[ ] ``appendProjectionRepair writes the projection repair message`` in `tests/Server.Tests/ErrorLogTests.fs` asserts `PROJECTION-REPAIR` and repair text after `ErrorLog.appendProjectionRepair`.
[ ] ``appendDbConnectionFallback writes the fallback message`` in `tests/Server.Tests/ErrorLogTests.fs` asserts `DB-CONNECTION-FALLBACK` and fallback text after `ErrorLog.appendDbConnectionFallback`.
[ ] ``a None data directory is a no-op, not an exception`` in `tests/Server.Tests/ErrorLogTests.fs` calls projection and fallback helpers with `None` and does not throw.
[ ] ``logPath sits at SYSTEM errors.log under the data directory`` in `tests/Server.Tests/ErrorLogTests.fs` compares `ErrorLog.logPath` to `Path.Combine(dataDir, "SYSTEM", "errors.log")`.
[ ] ``resolveDbConnection logs a file-store fallback when the DB connection fails`` in `tests/Server.Tests/DatabaseSetupTests.fs` asserts `DB-CONNECTION-FALLBACK` in `errors.log` after `DatabaseSetup.resolveDbConnection`.
[ ] ``DbAgent startup sweep repair logs a PROJECTION-REPAIR entry`` in `tests/Server.Tests/DbAgentTests.fs` asserts `PROJECTION-REPAIR` and repair counts while the agent is still running.
[ ] ``loadPersistedState logs the fallback reason`` in `tests/Server.Tests/DbAgentTests.fs` asserts `LOAD-FALLBACK` after `Database.loadPersistedStateFor` with no `DbAgent`.
[ ] ``startup logs LOAD-FALLBACK and replays events after zero`` in `tests/Server.Tests/DbAgentTests.fs` asserts `LOAD-FALLBACK` while a `DbAgent` from `withAgent` is still live.
[ ] ``DbAgent logs an EventLogFile.decodeEvent drop`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` asserts one `EVENT-DECODE-DROP` summary via `readErrorsLog` while the agent is live.
[ ] ``DbAgent logs one summary for many EventLogFile.decodeEvent drops`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` asserts one `EVENT-DECODE-DROP` line with `count=2` via `readErrorsLog`.
[ ] ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` asserts one `RECOVER-INVALID` summary via `readErrorsLog`.
[ ] ``DbAgent startup sweep failure appends the failure reason to errors.log`` in `tests/Server.Tests/DbAgentStartupLogTests.fs` asserts a `STARTUP-SWEEP-FAILURE` line via `readErrorsLog`.
[ ] ``registerPersistenceAndRoutes logs file-agent load failure`` in `tests/Server.Tests/RouteRegistrationLogTests.fs` asserts one `ROUTE-REGISTRATION-FAILURE` line via `readErrorsLog` after `RouteRegistration.registerPersistenceAndRoutes`.
[ ] `readErrorsLog` in `tests/Server.Tests/TestBackend.fs` opens `ErrorLog.logPath` with `FileShare.ReadWrite` for tests that read beside a live writer.
[ ] No existing test asserts a `START` kind or a program version in `errors.log`.
[ ] No existing test exercises full `Main.configureApplication` or `Main.main` against `errors.log`; `WebApplicationFactory<Program>` hosts in `tests/Server.Tests/TestBackend.fs` do not assert `errors.log` content today.

### Copy-from

[ ] `Gambol.Client.BuildInfo.buildNumber` in `src/Client/BuildInfo.fs` holds a compile-time string (`"dev"` today); nothing in `scripts/_deploy.sh` rewrites it at publish.
[ ] `RouteAppShell.createBuildStamps` in `src/Server/RouteAppShell.fs` freezes deploy time from the server assembly file mtime and wwwroot artifact mtimes; it does not stamp or read a git commit.
[ ] `HttpResponseLog.prepareFresh` in `src/Server/HttpResponseLog.fs` runs on each process start from `Main.configureApplication` when `dataDir` is `Ok`; it wipes `http-responses.log`, not `errors.log`.
[ ] `BuildFableBeforePublish` in `src/Server/Gambol.Server.fsproj` is the publish-time hook that already runs before `ComputeFilesToPublish`; it is the closest MSBuild seam to stamp a commit without adding a new script entry.

### write-ticket

[ ] Source file `src/Server/BuildInfo.fs` (new): `[<RequireQualifiedAccess>]` module `BuildInfo` with `programVersion` set to `dev`. Publish overwrites that binding with `git rev-parse HEAD`.
[ ] Source file `src/Server/Gambol.Server.fsproj`: compile `BuildInfo.fs` immediately before `Server.fs`. The version stamp stays in `scripts/_deploy.sh`.
[ ] Source file `scripts/_deploy.sh`: before `dotnet publish`, save `src/Server/BuildInfo.fs` and set `programVersion` to `git rev-parse HEAD`. `cleanup` restores the saved bytes on EXIT.
[ ] Source file `src/Server/ErrorLog.fs`: public `appendProcessStart` with signature `string -> string -> unit` calls `append dataDir "START" version`.
[ ] Source file `src/Server/Server.fs`: in the `Ok dataDir` arm of `Main.configureApplication`, call `ErrorLog.appendProcessStart dataDir BuildInfo.programVersion` before `HttpResponseLog.register`.
[ ] Doc file `doc/current/error-log.md`: add `START` under ## Sources and ## Entries.
[ ] Test ``appendProcessStart writes START with the program version`` in `tests/Server.Tests/ErrorLogTests.fs`. Public seam `ErrorLog.appendProcessStart`. Detail `abc1234` is the third field.
[ ] Test ``appendProcessStart keeps a prior errors.log line`` in `tests/Server.Tests/ErrorLogTests.fs`. Public seam `ErrorLog.appendProcessStart` after the seeded prior-run line.
[ ] Test ``a server process start appends one START line`` in `tests/Server.Tests/ErrorLogTests.fs`. Public seam `WebApplicationFactory<Program>` with the `DataDir` keys from ``upload-error-report appends ERROR-REPORT to SYSTEM http-responses.log``, then `readErrorsLog`. The first line's kind is `START` and its detail is `BuildInfo.programVersion`.
[ ] Three tests. The publish script stays outside `scripts/agent-test.sh`.

### Slice checkpoints

[ ] One existing `errors.log` line shape from `ErrorLog.formatLine` is `{utc-o} {kind} {detail}`; the restart test seeds `2026-01-01T00:00:00.0000000Z PRIOR-RUN before restart`.
[ ] `doc/current/error-log.md` documents kinds `PROJECTION-REPAIR`, `DB-CONNECTION-FALLBACK`, `LOAD-FALLBACK`, `EVENT-DECODE-DROP`, `RECOVER-INVALID`, `STARTUP-SWEEP-FAILURE`, `OUTLINE-MISMATCH`, and `ROUTE-REGISTRATION-FAILURE`.
[ ] `doc/current/error-log.md` lists kinds under ## Entries. 13 — Program version in the error log adds `START` there. [09 — Error log remaining uses](plan/fix-children-wipe/issues/09-error-log-remaining-uses.md) keeps its doc step in `09-doc.md`.
[ ] The server startup function that should append `START` is `Main.configureApplication` in `src/Server/Server.fs` with signature `bool -> Main.ServerLocation -> WebApplication -> unit`, called once from `Main.main` before `app.Run()`.
[ ] Today no code writes a program version or `START` line to `errors.log`; publish does not stamp a commit; an unpublished server has no server `BuildInfo` module and no version-read path on the server.
[ ] `Gambol.Client.BuildInfo.buildNumber` is not referenced from any file under `src/Server` on this tree.
[ ] [07 — Persistent server error log](plan/fix-children-wipe/issues/07-persistent-error-log.md) leaves 13 — Program version in the error log unblocked: `src/Server/ErrorLog.fs`, `ErrorLog.logPath`, and `<dataDir>/SYSTEM/errors.log` already exist on this tree.
[ ] [plan/fix-children-wipe/spec.md](plan/fix-children-wipe/spec.md) has no section on program version in `errors.log`. The Alan 2026-12-06 decision is **Program version in the error log** in [plan/fix-children-wipe/project.md](plan/fix-children-wipe/project.md) Decisions.