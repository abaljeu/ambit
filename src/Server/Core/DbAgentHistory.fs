namespace Gambol.Server

open System
open System.Threading.Tasks
open Gambol.Shared

/// Startup suffix and on-demand reads for the database event log.
[<RequireQualifiedAccess>]
module internal DbAgentHistory =

    let private overlayRowId (row: Database.EventRow) (event: Ev) : Ev =
        { event with id = EventId.fromJson row.event_id }

    let private advancePastRowIds (rows: Database.EventRow list) log =
        match rows with
        | [] -> log
        | _ ->
            rows
            |> List.map (fun row -> EventId.fromJson row.event_id)
            |> List.reduce EventId.max
            |> fun maxId -> EventLog.advancePast maxId log

    let private decodeRows
        (dataDir: string option)
        (rows: Database.EventRow list) =
        let step (decoded, span) (row: Database.EventRow) =
            match EventLogFile.decodeEvent row.payload with
            | Ok event -> (overlayRowId row event :: decoded, span)
            | Error error ->
                decoded,
                DbAgentStartupLog.noteStartupDrop
                    span
                    row.event_id
                    error
        let decoded, span = List.fold step ([], None) rows
        DbAgentStartupLog.writeDecodeDrops dataDir span
        List.rev decoded

    let private runTask (work: Task<'a>) =
        work |> Async.AwaitTask |> Async.RunSynchronously

    let private tipPast tip log =
        match tip with
        | None -> log
        | Some id -> EventLog.advancePast (EventId.fromJson id) log

    let private suffixLog
        (connectionString: string)
        (dataDir: string option)
        (state: GraphAtEvent) =
        if String.IsNullOrWhiteSpace connectionString then
            EventLog.empty
        else
            let tip = runTask (Database.getMaxEventId connectionString)
            let rows =
                runTask (
                    Database.getEventsAfter
                        connectionString
                        (EventId.value state.eventId))
            let decoded = decodeRows dataDir rows
            advancePastRowIds rows (EventLog.restorePersisted decoded)
            |> tipPast tip

    let private clearWhenRecoverEmpties
        (connectionString: string)
        (before: EventLog)
        (after: EventLog) =
        if
            not (String.IsNullOrWhiteSpace connectionString)
            && not (List.isEmpty before.events)
            && List.isEmpty after.events
        then
            Database.clearEvents connectionString
            |> Async.AwaitTask
            |> Async.RunSynchronously

    /// Hot window is the suffix after the projection checkpoint.
    /// nextId sits past the table tip, including rows that did not decode.
    let reconcileStartup
        (connectionString: string)
        (dataDir: string option)
        (state: GraphAtEvent) =
        let log = suffixLog connectionString dataDir state
        let recoveredState, recoveredLog =
            DbAgentStartupLog.recoverLogging dataDir state log
        let finalLog =
            { recoveredLog with
                nextId = EventId.max recoveredLog.nextId log.nextId }
        clearWhenRecoverEmpties connectionString log finalLog
        recoveredState, finalLog

    let private submissionFromRow (row: Database.EventRow) =
        match EventLogFile.decodeEvent row.payload with
        | Ok event -> Ok (Some (overlayRowId row event))
        | Error _ -> Ok None

    let private readSubmission connectionString submissionId =
        try
            match
                runTask (
                    Database.tryEventBySubmission
                        connectionString
                        submissionId)
            with
            | None -> Ok None
            | Some row -> submissionFromRow row
        with ex ->
            Error $"Database error: {ex.Message}"

    let findSubmissionEvent connectionString submissionId =
        if String.IsNullOrWhiteSpace connectionString then
            Ok None
        else
            CoreMailboxEvents.runBounded
                CoreMailboxEvents.ChangeProcessingTimeoutMs
                (fun () -> readSubmission connectionString submissionId)

    let private rememberFetched (log: EventLog ref) (fetched: Ev list) =
        let merged =
            fetched @ log.Value.events
            |> List.distinctBy (fun event -> event.submissionId)
            |> List.sortByDescending (fun event ->
                EventId.value event.id)
        log.Value <- { log.Value with events = merged }

    let private eventsFromDatabase
        (connectionString: string)
        (dataDir: string option)
        (log: EventLog ref)
        (after: EventId) =
        let rows =
            runTask (
                Database.getEventsAfter
                    connectionString
                    (EventId.value after))
        let fetched = decodeRows dataDir rows |> List.rev
        rememberFetched log fetched
        fetched

    let eventsSince
        (connectionString: string)
        (dataDir: string option)
        (log: EventLog ref)
        (after: EventId) =
        if
            String.IsNullOrWhiteSpace connectionString
            || EventLog.coversCursor after log.Value
        then
            (EventLog.since after log.Value).events
        else
            eventsFromDatabase connectionString dataDir log after
