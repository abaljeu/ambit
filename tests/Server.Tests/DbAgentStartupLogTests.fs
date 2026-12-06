module Gambol.Server.Tests.DbAgentStartupLogTests

open System
open System.Threading.Tasks
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.Server.Tests.TestBackend

let private host agent = admittedHostDb agent

let private oneLogLine (text: string) =
    text.Replace("\r\n", "\\n").Replace("\n", "\\n")

let private logLines (kind: string) (text: string) =
    text.Split([| '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (fun line -> line.Contains(kind))

let private decodeFailure (payload: string) =
    match EventLogFile.decodeEvent payload with
    | Error error -> error
    | Ok _ -> failwith "expected EventLogFile.decodeEvent to reject the payload"

let private assertOneSummary (kind: string) (text: string) (parts: string list) =
    let line = Assert.Single(logLines kind text)
    parts |> List.iter (fun part -> Assert.Contains(part, line))

[<Fact>]
let ``DbAgent logs an EventLogFile.decodeEvent drop`` () = task {
    let connStr = requireDbConnStr ()
    do! resetTestDatabase connStr
    let dataDir = newTempDir ()
    let eventId = 7
    let payload = "not-json"
    let decodeError = decodeFailure payload
    do! Database.appendEvent connStr eventId (Guid.NewGuid()) payload

    let agent = DbAgent.createWithDataDir connStr dataDir
    try
        let text = readErrorsLog dataDir
        assertOneSummary
            "EVENT-DECODE-DROP"
            text
            [ "count=1"
              $"firstEventId={eventId}"
              $"lastEventId={eventId}"
              oneLogLine decodeError ]
    finally
        (DbAgent.persist agent).dispose ()
}

[<Fact>]
let ``DbAgent logs one summary for many EventLogFile.decodeEvent drops`` () = task {
    let connStr = requireDbConnStr ()
    do! resetTestDatabase connStr
    let dataDir = newTempDir ()
    let firstId = 7
    let lastId = 9
    let firstPayload =
        """{"eventId":7,"submissionId":"00000000-0000-0000-0000-000000000007","authority":"Browser","commandName":"Edit","body":{"kind":"change"}}"""
    let lastPayload = "not-json"
    let firstError = decodeFailure firstPayload
    let lastError = decodeFailure lastPayload
    do! Database.appendEvent connStr firstId (Guid.NewGuid()) firstPayload
    do! Database.appendEvent connStr lastId (Guid.NewGuid()) lastPayload

    let agent = DbAgent.createWithDataDir connStr dataDir
    try
        let text = readErrorsLog dataDir
        assertOneSummary
            "EVENT-DECODE-DROP"
            text
            [ "count=2"
              $"firstEventId={firstId}"
              $"lastEventId={lastId}"
              oneLogLine firstError ]
        let line = Assert.Single(logLines "EVENT-DECODE-DROP" text)
        Assert.DoesNotContain(oneLogLine lastError, line)
        let! revision =
            CoreMailboxApi.getEventId (host agent) |> Async.StartAsTask
        Assert.Equal(EventId.zero, revision)
    finally
        (DbAgent.persist agent).dispose ()
}

[<Fact>]
let ``DbAgent logs an ApplyResult.Invalid skip from EventLog.recover`` () = task {
    let connStr = requireDbConnStr ()
    do! resetTestDatabase connStr
    let dataDir = newTempDir ()
    let eventId = 4
    let reason = "cannot NewNode with canonical root id"
    let event =
        { id = EventId.fromJson eventId
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = "Edit"
          body = EventBody.Change [ Op.NewNode(Graph.rootId, "nope") ] }
    do! Database.appendEvent
            connStr
            eventId
            event.submissionId
            (EventLogFile.encodeEvent event)

    let agent = DbAgent.createWithDataDir connStr dataDir
    try
        let text = readErrorsLog dataDir
        assertOneSummary
            "RECOVER-INVALID"
            text
            [ "count=1"
              $"firstEventId={eventId}"
              $"lastEventId={eventId}"
              reason ]
        let! revision =
            CoreMailboxApi.getEventId (host agent) |> Async.StartAsTask
        Assert.Equal(EventId.fromJson eventId, revision)
    finally
        (DbAgent.persist agent).dispose ()
}

let private sweepFailureReason = "Startup projection sweep failed: blocked"

let private emptyChange () =
    [ { id = EventId.zero
        submissionId = Guid.NewGuid()
        authority = Authority "Browser"
        commandName = ""
        body = EventBody.Change [] } ]

[<Fact>]
let ``DbAgent startup sweep failure appends the failure reason to errors.log`` () = task {
    let dataDir = newTempDir ()
    let initial = { graph = Graph.create (); eventId = EventId.zero }
    let agent =
        DbAgent.createForTestWithDependencies
            initial
            (Some dataDir)
            (fun _ _ _ -> Error "unused")
            (fun _ -> Error sweepFailureReason)
    let mailbox = admittedHostDb agent
    try
        let! postResult =
            CoreDoor.postEvents (admittedChanges mailbox) (emptyChange ())
            |> Async.StartAsTask
        match postResult with
        | Error error -> Assert.Contains(sweepFailureReason, error)
        | Ok _ ->
            Assert.Fail(
                "Expected mutation rejection after startup sweep failure.")
        let text = readErrorsLog dataDir
        let line = Assert.Single(logLines "STARTUP-SWEEP-FAILURE" text)
        Assert.Contains(sweepFailureReason, line)
    finally
        (DbAgent.persist agent).dispose ()
}
