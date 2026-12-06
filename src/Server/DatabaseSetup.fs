namespace Gambol.Server

open System
open Gambol.Shared
/// Database initialisation, schema setup, and agent caching at startup.
[<RequireQualifiedAccess>]
module DatabaseSetup =
    /// Resolves the connection string.
    /// Prefer TEST_DB_CONNECTION_STRING over DB_CONNECTION_STRING.
    let resolveConnectionString () : string =
        let testConn = System.Environment.GetEnvironmentVariable("TEST_DB_CONNECTION_STRING")
        if not (System.String.IsNullOrWhiteSpace(testConn)) then testConn
        else
            let mainConn = System.Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
            if not (System.String.IsNullOrWhiteSpace(mainConn)) then mainConn
            else ""

    type DbStatus =
        | Ok
        | Mismatch1
        | Mismatch2
        | Absent

    type PersistenceMode =
        | Db
        | File

    let statusFromMatches (matchesBeforeRebuild: bool) (matchesAfterRebuild: bool) : DbStatus =
        if matchesBeforeRebuild then
            DbStatus.Ok
        elif matchesAfterRebuild then
            DbStatus.Mismatch1
        else
            DbStatus.Mismatch2

    let private writtenOutline (state: GraphAtEvent) =
        let raw = Snapshot.write state.graph
        raw, Snapshot.normalizeOutlineForCompare raw

    type private DocumentAlignment =
        | Aligned
        | OutlineDiffers of detail: string * leftRaw: string * rightRaw: string
        | RevisionDiffers of detail: string

    let private alignDocuments (left: GraphAtEvent) (right: GraphAtEvent) =
        let leftRaw, leftOutline = writtenOutline left
        let rightRaw, rightOutline = writtenOutline right
        if leftOutline <> rightOutline then
            let detail = Snapshot.describeOutlineMismatch leftOutline rightOutline
            OutlineDiffers (detail, leftRaw, rightRaw)
        elif left.eventId <> right.eventId then
            let leftId = EventId.toJson left.eventId
            let rightId = EventId.toJson right.eventId
            RevisionDiffers $"eventId file={leftId} db={rightId}"
        else
            Aligned

    let private writeOutlineMismatchStderr (alignment: DocumentAlignment) =
        match alignment with
        | OutlineDiffers (detail, leftRaw, rightRaw) ->
            let dir = System.IO.Path.GetTempPath()
            let leftPath = System.IO.Path.Combine(dir, "gambol-outline-left.txt")
            let rightPath = System.IO.Path.Combine(dir, "gambol-outline-right.txt")
            System.IO.File.WriteAllText(leftPath, leftRaw)
            System.IO.File.WriteAllText(rightPath, rightRaw)
            eprintfn
                "Gambol: outline mismatch detail:%s%s"
                System.Environment.NewLine
                detail
            eprintfn "Gambol: wrote raw outlines to %s and %s" leftPath rightPath
        | RevisionDiffers _
        | Aligned -> ()

    let private alignmentMatches (alignment: DocumentAlignment) =
        match alignment with
        | Aligned -> true
        | OutlineDiffers _
        | RevisionDiffers _ -> false

    let private alignmentDetail (alignment: DocumentAlignment) =
        match alignment with
        | Aligned -> None
        | OutlineDiffers (detail, _, _) -> Some detail
        | RevisionDiffers detail -> Some detail

    let private compareDocuments (left: GraphAtEvent) (right: GraphAtEvent) =
        let alignment = alignDocuments left right
        writeOutlineMismatchStderr alignment
        alignment

    /// Disk vs DB: same persisted outline (Snapshot.write + normalize), then same revision.
    /// Structural `GraphProjection.graphEquals` is not used: file vs DB ids usually differ.
    let documentStatesMatch (left: GraphAtEvent) (right: GraphAtEvent) : bool =
        compareDocuments left right |> alignmentMatches

    let private bootstrapFromFileIfEmpty (connStr: string) (dataDir: string) : unit =
        let empty =
            Database.isEmpty connStr
            |> Async.AwaitTask
            |> Async.RunSynchronously

        if empty then
            let fileState = DocumentLoader.loadState dataDir
            Database.rebuildFromDocumentFiles connStr fileState
            |> Async.AwaitTask
            |> Async.RunSynchronously

    let private loadPersistedDbState
        (connStr: string)
        (dataDir: string)
        : GraphAtEvent =
        Database.loadPersistedStateFor connStr (Some dataDir)
        |> Async.AwaitTask
        |> Async.RunSynchronously

    let private mismatchStatusWord (status: DbStatus) =
        match status with
        | DbStatus.Ok -> "Ok"
        | DbStatus.Mismatch1 -> "Mismatch1"
        | DbStatus.Mismatch2 -> "Mismatch2"
        | DbStatus.Absent -> "Absent"

    let private logOutlineMismatch
        (dataDir: string)
        (alignment: DocumentAlignment)
        (status: DbStatus)
        =
        match alignmentDetail alignment with
        | None -> ()
        | Some detail ->
            let message =
                $"file/DB outline mismatch {mismatchStatusWord status}; {detail}"
            ErrorLog.appendOutlineMismatch (Some dataDir) message

    let private validateAmbNetworkAgainstDb (connStr: string) (dataDir: string) : DbStatus =
        let fileState =
            match DocumentLoader.tryLoadState dataDir with
            | Microsoft.FSharp.Core.Ok state -> state
            | Microsoft.FSharp.Core.Error msg -> failwith msg

        let dbState = loadPersistedDbState connStr dataDir
        let before = compareDocuments fileState dbState
        let matchesBefore = alignmentMatches before

        if not matchesBefore then
            Database.rebuildFromDocumentFiles connStr fileState
            |> Async.AwaitTask
            |> Async.RunSynchronously

        let dbAfter = loadPersistedDbState connStr dataDir
        let matchesAfter = documentStatesMatch fileState dbAfter
        let status = statusFromMatches matchesBefore matchesAfter
        logOutlineMismatch dataDir before status
        status

    /// Initialise schema. `file` mode may seed an empty DB from files.
    let resolveDbConnection
        (persistenceMode: PersistenceMode)
        (connStr: string)
        (dataDir: string)
        : DbStatus =
        Database.ensureSqlLoaded ()
        if connStr = "" then
            DbStatus.Absent
        else
            try
                Database.initSchema connStr |> Async.AwaitTask |> Async.RunSynchronously

                let status =
                    if persistenceMode = PersistenceMode.File then
                        let dbEmpty =
                            Database.isEmpty connStr
                            |> Async.AwaitTask
                            |> Async.RunSynchronously

                        if dbEmpty then
                            bootstrapFromFileIfEmpty connStr dataDir
                            DbStatus.Ok
                        else
                            validateAmbNetworkAgainstDb connStr dataDir
                    else
                        DbStatus.Ok

                status
            with ex ->
                let message =
                    "Gambol: DB connection failed - falling back to file store. "
                    + ex.Message
                eprintfn "%s" message
                ErrorLog.appendDbConnectionFallback (Some dataDir) message
                DbStatus.Absent

    /// Former two-host Db cache. CoreRuntime starts one host; tests still call this.
    let resetAgentCacheForTest () = ()
