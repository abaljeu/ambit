Check: pass

# 13 — Program version in the error log

Ticket: [[13-program-version-in-error-log-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Commit `b40bbd19` on `cursor/program-version-in-error-log-3fa0` is [13: Program version in the error log](https://github.com/abaljeu/ambit/pull/673). Commit `e091d47c` defines the ticket. Commit `3daa6197` adds `[<RequireQualifiedAccess>]` on `Gambol.Client.BuildInfo`. The range is `origin/staging...HEAD`. The merge base is `51dc7f73`, the tip of `origin/staging`.

`ErrorLog.appendProcessStart` in `src/Server/ErrorLog.fs` appends one `START` line. The detail is the program version. `Main.configureApplication` in `src/Server/Server.fs` calls that function in the `Ok dataDir` arm, before `HttpResponseLog.register` and before `RouteRegistration.registerPersistenceAndRoutes`. `BuildInfo.programVersion` in `src/Server/BuildInfo.fs` is `dev`. `scripts/_deploy.sh` saves that file, sets `programVersion` to `git rev-parse HEAD`, then runs `dotnet publish`. `cleanup` restores the saved bytes on EXIT. `Gambol.Client.BuildInfo.buildNumber` stays `dev`. The module carries `[<RequireQualifiedAccess>]`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are under the 40-line limit. The longest new function is `ErrorLog.appendProcessStart` at 3 lines. `BuildInfo.programVersion` is 1 line. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Hard.** [Writing markdown](../../../../../.agents/rules/writing-markdown.md) says a link occurs once in a file. [Fix children wipe](../../project.md) links the ticket in the issues table and again in Decision **Program version in the error log**.
- **Judgement.** No findings.
- **Rules.** The F# diff matches [F# source](../../../../../.agents/rules/fsharp-source.md) on line length, function length, and file length. `Server.fs` is 295 lines. `ErrorLog.fs` is 73. `src/Server/BuildInfo.fs` is 6. `src/Client/BuildInfo.fs` is 4. `Main.configureApplication` is 27 lines. The new public name `appendProcessStart` is more than one word. `BuildInfo` and `Gambol.Client.BuildInfo` carry `[<RequireQualifiedAccess>]`. The diff matches [Refer by name](../../../../../.agents/rules/refer-by-name.md). [Core API](../../../../../.agents/rules/core-api.md) is unchanged: EventLog still assigns stored serials.

## 2. Spec

- **All history kept.** Startup still leaves rows at or before the checkpoint in the `events` table. This diff leaves that path in place.
- **No history at startup.** The hot window is still the suffix after the checkpoint. This diff leaves `Database.getMaxEventId` and `Database.getEventsAfter` in place.
- **Old client catches up.** A Poll cursor still reads the hot window or the database. This diff leaves that path in place.
- **Read on demand.** A cursor outside the hot window still reads the database. This diff leaves that read in place.
- **Program version in the error log.** `Main.configureApplication` appends one `START` line when the data directory resolves. The detail is `BuildInfo.programVersion`. `scripts/_deploy.sh` stamps that binding with `git rev-parse HEAD` before `dotnet publish`, and `cleanup` restores `dev` on EXIT. The call sits in the `Ok dataDir` arm only. The other kind strings stay as they are.

## 3. Arch

- No findings. The arch startup path is `DbAgent.loadReconciled`, `Database.getMaxEventId`, `Database.getEventsAfter` the checkpoint, then `EventLog.recoverOnInvalid`. The Poll path is the hot window or `Database.getEventsAfter`. This diff writes the `START` line in `Main.configureApplication` before `RouteRegistration.registerPersistenceAndRoutes`. It leaves those paths in place.

## 4. Tests

- **Suite command.** `scripts/check-test.sh 2967` printed `Permission denied`. `bash scripts/check-test.sh 2967` printed `DONE` and `/tmp/ambit-full-suite-20261207-163634.log`.
- **Server.** `scripts/agent-test.sh --full` passed 810, failed 0, skipped 1. Total 811. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** The same run passed 1952, failed 0, skipped 4. Total 1956.
- **Skip.** ``listForPush without git still returns walk``
- **Skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Skip.** ``reuses existing owned path without duplicating``
- **Skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Version line.** ``appendProcessStart writes START with the program version`` calls `ErrorLog.appendProcessStart` with `abc1234` and reads the line with `File.ReadAllText`. The second field is `START`. The third field is `abc1234`.
- **Prior line.** ``appendProcessStart keeps a prior errors.log line`` seeds `2026-01-01T00:00:00.0000000Z PRIOR-RUN before restart`, then calls `ErrorLog.appendProcessStart`. The prior line stays line 1. Line 2 has kind `START`.
- **Process start.** ``a server process start appends one START line`` starts `WebApplicationFactory<Program>` with `DataDir`, `Persistence:Mode` `file`, and an empty `DB_CONNECTION_STRING`, calls `CreateClient()`, and reads `readErrorsLog`. The first line's second field is `START`. Its third field is `BuildInfo.programVersion`. One line has kind `START`.
- **Helpers.** `newTempDir` and `readErrorsLog` live in `tests/Server.Tests/TestBackend.fs`.
- **Stamp.** A copy of the stamp steps in `scripts/_deploy.sh` wrote `programVersion` as `6f4450e5fed4bff9a16e35d60b9132b3418fc069`. EXIT restored `let programVersion = "dev"`. A copy with no `dev` line exited 1 and restored the saved bytes. `src/Server/BuildInfo.fs` in the repo stayed `dev`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `src/Client/BuildInfo.fs` binds `buildNumber` as one public word, and the module has no `[<RequireQualifiedAccess>]`.
- **Fix.** Add `[<RequireQualifiedAccess>]` on `Gambol.Client.BuildInfo`. Leave the value `dev`.
- **Accepted.** Alan approved that attribute. Commit `3daa6197` adds it. `let buildNumber = "dev"` stays. The tree names `buildNumber` in that module and in the ticket. `dotnet build src/Client/Gambol.Client.fsproj` succeeded with 0 warnings and 0 errors.
