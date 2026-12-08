# 13 — Program version in the error log build

Ticket: [13 — Program version in the error log](13-program-version-in-error-log-ticket.md)

`ErrorLog.appendProcessStart` in `src/Server/ErrorLog.fs` appends one `START` line. The detail is the program version.

`Main.configureApplication` in `src/Server/Server.fs` calls that function in the `Ok dataDir` arm, before `HttpResponseLog.register`.

`BuildInfo.programVersion` in `src/Server/BuildInfo.fs` is `dev`. `scripts/_deploy.sh` saves that file, sets `programVersion` to `git rev-parse HEAD`, then runs `dotnet publish`. `cleanup` restores the saved bytes on EXIT.

## Tests

- ``appendProcessStart writes START with the program version`` in `tests/Server.Tests/ErrorLogTests.fs`
- ``appendProcessStart keeps a prior errors.log line`` in `tests/Server.Tests/ErrorLogTests.fs`
- ``a server process start appends one START line`` in `tests/Server.Tests/ErrorLogTests.fs`

## Check

`scripts/agent-test.sh` with no arguments passed 10, failed 0, skipped 0. The run was `tests/Server.Tests` with filter `FullyQualifiedName~ErrorLogTests`.

`scripts/agent-test.sh --filter` for each named test passed 1, failed 0, skipped 0.

The publish script stayed out of that run. The stamp steps, run on a copy, wrote `programVersion` as `git rev-parse HEAD`. EXIT restored `dev`. A missing `dev` line exited before publish and restored the file.

Check: pass
