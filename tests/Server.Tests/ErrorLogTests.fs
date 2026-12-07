module Gambol.Server.Tests.ErrorLogTests

open System
open System.IO
open Microsoft.AspNetCore.Mvc.Testing
open Microsoft.Extensions.Configuration
open Xunit
open Gambol.Server
open Gambol.Server.Tests.TestBackend

[<Fact>]
let ``append writes one timestamped line`` () =
    let dataDir = newTempDir ()
    ErrorLog.append dataDir "SOME-KIND" "some detail"
    let line = File.ReadAllText(ErrorLog.logPath dataDir)
    Assert.Contains("SOME-KIND some detail", line)
    let timestamp = line.Split(' ').[0]
    Assert.True(DateTime.TryParse(timestamp) |> fst, $"not a timestamp: {timestamp}")

[<Fact>]
let ``append is append-only: a later call keeps the earlier line`` () =
    let dataDir = newTempDir ()
    ErrorLog.append dataDir "FIRST" "one"
    ErrorLog.append dataDir "SECOND" "two"
    let lines = File.ReadAllLines(ErrorLog.logPath dataDir)
    Assert.Equal(2, lines.Length)
    Assert.Contains("FIRST one", lines.[0])
    Assert.Contains("SECOND two", lines.[1])

[<Fact>]
let ``append never truncates content written before this process started`` () =
    // Simulates a restart: content from a prior run already sits in the file
    // before this process's first `ErrorLog.append` call.
    let dataDir = newTempDir ()
    let logPath = ErrorLog.logPath dataDir
    Directory.CreateDirectory(Path.GetDirectoryName logPath) |> ignore
    File.WriteAllText(logPath, "2026-01-01T00:00:00.0000000Z PRIOR-RUN before restart\n")

    ErrorLog.append dataDir "AFTER-RESTART" "after restart"

    let lines = File.ReadAllLines(logPath)
    Assert.Equal(2, lines.Length)
    Assert.Contains("PRIOR-RUN before restart", lines.[0])
    Assert.Contains("AFTER-RESTART after restart", lines.[1])

[<Fact>]
let ``appendProjectionRepair writes the projection repair message`` () =
    let dataDir = newTempDir ()
    ErrorLog.appendProjectionRepair (Some dataDir) "DbAgent: projection repair deleted=1"
    let text = File.ReadAllText(ErrorLog.logPath dataDir)
    Assert.Contains("PROJECTION-REPAIR", text)
    Assert.Contains("deleted=1", text)

[<Fact>]
let ``appendDbConnectionFallback writes the fallback message`` () =
    let dataDir = newTempDir ()
    ErrorLog.appendDbConnectionFallback (Some dataDir) "falling back to file store"
    let text = File.ReadAllText(ErrorLog.logPath dataDir)
    Assert.Contains("DB-CONNECTION-FALLBACK", text)
    Assert.Contains("falling back to file store", text)

[<Fact>]
let ``a None data directory is a no-op, not an exception`` () =
    ErrorLog.appendProjectionRepair None "unused"
    ErrorLog.appendDbConnectionFallback None "unused"

[<Fact>]
let ``logPath sits at SYSTEM errors.log under the data directory`` () =
    let dataDir = newTempDir ()
    let expected = Path.Combine(dataDir, "SYSTEM", "errors.log")
    Assert.Equal(expected, ErrorLog.logPath dataDir)

[<Fact>]
let ``appendProcessStart writes START with the program version`` () =
    let dataDir = newTempDir ()
    ErrorLog.appendProcessStart dataDir "abc1234"
    let fields = File.ReadAllText(ErrorLog.logPath dataDir).Trim().Split(' ')
    Assert.Equal("START", fields.[1])
    Assert.Equal("abc1234", fields.[2])

[<Fact>]
let ``appendProcessStart keeps a prior errors.log line`` () =
    let dataDir = newTempDir ()
    let logPath = ErrorLog.logPath dataDir
    Directory.CreateDirectory(Path.GetDirectoryName logPath) |> ignore
    File.WriteAllText(logPath, "2026-01-01T00:00:00.0000000Z PRIOR-RUN before restart\n")

    ErrorLog.appendProcessStart dataDir "abc1234"

    let lines = File.ReadAllLines(logPath)
    Assert.Contains("PRIOR-RUN before restart", lines.[0])
    Assert.Equal("START", lines.[1].Split(' ').[1])

[<Fact>]
let ``a server process start appends one START line`` () =
    let dataDir = newTempDir ()
    use factory =
        (new WebApplicationFactory<Program>())
            .WithWebHostBuilder(fun builder ->
                builder.ConfigureAppConfiguration(fun _ config ->
                    config.AddInMemoryCollection(
                        dict [
                            "DataDir", dataDir
                            "Persistence:Mode", "file"
                            "DB_CONNECTION_STRING", ""
                        ]
                    )
                    |> ignore
                )
                |> ignore
            )
    use _ = factory.CreateClient()
    let lines =
        (readErrorsLog dataDir).Split([| '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
    let first = lines.[0].Split(' ')
    Assert.Equal("START", first.[1])
    Assert.Equal(BuildInfo.programVersion, first.[2])
    let startLines =
        lines |> Array.filter (fun line -> line.Split(' ').[1] = "START")
    Assert.Equal(1, startLines.Length)
