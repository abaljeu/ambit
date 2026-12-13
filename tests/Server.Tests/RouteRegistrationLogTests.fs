module Gambol.Server.Tests.RouteRegistrationLogTests

open System.IO
open Microsoft.AspNetCore.Builder
open Microsoft.Extensions.Configuration
open Xunit
open Gambol.Server
open Gambol.Server.Tests.TestBackend

let private configFrom pairs =
    ConfigurationBuilder()
        .AddInMemoryCollection(dict pairs)
        .Build()

[<Fact>]
let ``registerPersistenceAndRoutes logs file-agent load failure`` () =
    let dataDir = newTempDir ()
    File.WriteAllText(Path.Combine(dataDir, ".amb"), "-> not-a-ref\n")
    let config =
        configFrom
            [ "DB_CONNECTION_STRING", ""
              "Auth:Username", ""
              "Auth:Password", "" ]
    let builder = WebApplication.CreateBuilder(WebApplicationOptions())
    use app = builder.Build()
    let ambit =
        AmbitApp.create
            config
            (RouteAuthentication.create config)
            None
            (Ok dataDir)
            app
            ""
            System.DateTime.UtcNow
    let returned = RouteRegistration.registerPersistenceAndRoutes ambit
    let text = readErrorsLog dataDir
    let lines =
        text.Split('\n')
        |> Array.filter (fun line -> line.Contains("ROUTE-REGISTRATION-FAILURE"))
    Assert.Equal(1, lines.Length)
    Assert.Contains("invalid ref line", lines.[0])
    Assert.Equal(dataDir, returned.DataDir)
