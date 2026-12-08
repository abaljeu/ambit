module Gambol.Server.Tests.DatabaseSetupTests

open System
open System.IO
open Npgsql
open Xunit
open Gambol.Server
open Gambol.Server.Tests.TestBackend
open Gambol.Shared

[<Fact>]
let ``statusFromMatches returns Ok when initial state matches`` () =
    let status = DatabaseSetup.statusFromMatches true false
    Assert.Equal(DatabaseSetup.DbStatus.Ok, status)

[<Fact>]
let ``statusFromMatches returns Mismatch1 when rebuild fixes mismatch`` () =
    let status = DatabaseSetup.statusFromMatches false true
    Assert.Equal(DatabaseSetup.DbStatus.Mismatch1, status)

[<Fact>]
let ``statusFromMatches returns Mismatch2 when rebuild does not fix mismatch`` () =
    let status = DatabaseSetup.statusFromMatches false false
    Assert.Equal(DatabaseSetup.DbStatus.Mismatch2, status)

[<Fact>]
let ``documentStatesMatch treats two outline reads as same when revision matches`` () =
    let outline = "\tSame text each load\n"
    let g1 = Snapshot.read outline
    let g2 = Snapshot.read outline
    Assert.False(GraphProjection.graphEquals g1 g2)

    let st1 =
        { graph = g1
          eventId = EventId.zero }

    let st2 =
        { graph = g2
          eventId = EventId.zero }

    Assert.True(DatabaseSetup.documentStatesMatch st1 st2)

[<Fact>]
let ``resolveConnectionString prefers TEST_DB_CONNECTION_STRING`` () =
    let priorTest = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION_STRING")
    let priorMain = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")

    try
        Environment.SetEnvironmentVariable("TEST_DB_CONNECTION_STRING", "test-conn")
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", "main-conn")

        let result = DatabaseSetup.resolveConnectionString ()
        Assert.Equal("test-conn", result)
    finally
        Environment.SetEnvironmentVariable("TEST_DB_CONNECTION_STRING", priorTest)
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", priorMain)

[<Fact>]
let ``resolveConnectionString falls back to DB_CONNECTION_STRING`` () =
    let priorTest = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION_STRING")
    let priorMain = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")

    try
        Environment.SetEnvironmentVariable("TEST_DB_CONNECTION_STRING", null)
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", "main-conn")

        let result = DatabaseSetup.resolveConnectionString ()
        Assert.Equal("main-conn", result)
    finally
        Environment.SetEnvironmentVariable("TEST_DB_CONNECTION_STRING", priorTest)
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", priorMain)

[<Fact>]
let ``resolveConnectionString returns empty when neither env var is set`` () =
    let priorTest = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION_STRING")
    let priorMain = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")

    try
        Environment.SetEnvironmentVariable("TEST_DB_CONNECTION_STRING", null)
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", null)

        let result = DatabaseSetup.resolveConnectionString ()
        Assert.Equal("", result)
    finally
        Environment.SetEnvironmentVariable("TEST_DB_CONNECTION_STRING", priorTest)
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", priorMain)

[<Fact>]
let ``resolveDbConnection logs a file-store fallback when the DB connection fails`` () =
    let dataDir = newTempDir ()
    let status =
        DatabaseSetup.resolveDbConnection
            DatabaseSetup.PersistenceMode.Db
            "host=127.0.0.1;port=1;database=x;username=x;password=x;timeout=1"
            dataDir
    Assert.Equal(DatabaseSetup.DbStatus.Absent, status)
    let text = File.ReadAllText(ErrorLog.logPath dataDir)
    Assert.Contains("DB-CONNECTION-FALLBACK", text)
    Assert.Contains("falling back to file store", text)

let private runSql (connStr: string) (sql: string) =
    task {
        use conn = Database.getConnection connStr
        do! conn.OpenAsync()
        use command = conn.CreateCommand()
        command.CommandText <- sql
        let! _ = command.ExecuteNonQueryAsync()
        return ()
    }

[<Fact>]
let ``initSchema gives a nodes table from before update_time the zero-time default`` () = task {
    let connStr = requireDbConnStr ()
    let schema = $"legacy_nodes_{Guid.NewGuid():N}"
    let scratch = NpgsqlConnectionStringBuilder(connStr)
    scratch.SearchPath <- schema
    try
        do! runSql connStr $"CREATE SCHEMA {schema};"
        do!
            runSql scratch.ConnectionString
                "CREATE TABLE nodes (id UUID PRIMARY KEY, text TEXT NOT NULL,
                    name TEXT NULL, css_classes JSONB NOT NULL);"
        do! Database.initSchema scratch.ConnectionString
        do!
            runSql scratch.ConnectionString
                "INSERT INTO nodes (id, text, css_classes)
                    VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'orphan', '[]');"
        use conn = Database.getConnection scratch.ConnectionString
        do! conn.OpenAsync()
        use command = conn.CreateCommand()
        command.CommandText <- "SELECT update_time FROM nodes;"
        let! stored = command.ExecuteScalarAsync()
        Assert.Equal(DateTimeOffset.MinValue, DateTimeOffset(stored :?> DateTime))
    finally
        (runSql connStr $"DROP SCHEMA IF EXISTS {schema} CASCADE;").GetAwaiter().GetResult()
}
