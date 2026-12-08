namespace Gambol.Server

open System
open System.Data
open System.IO
open System.Reflection
open System.Text
open System.Threading.Tasks
open Dapper
open Gambol.Shared
open Newtonsoft.Json
open Npgsql

/// PostgreSQL: append-only `events` plus normalized `graph` / `nodes` / `node_children`.
[<RequireQualifiedAccess>]
module Database =

    let getConnection (connectionString: string) =
        new NpgsqlConnection(connectionString)

    let private deadlockSqlState = "40P01"

    let private isDeadlock (ex: exn) =
        match ex with
        | :? PostgresException as pg ->
            pg.SqlState = deadlockSqlState
        | _ -> false

    /// Retry when Postgres aborts this transaction as the deadlock victim.
    /// Schema work locks `nodes` before `node_children`. A peer that already
    /// holds `node_children` and then waits for `nodes` deadlocks with it.
    let private executeWithDeadlockRetry
        (connectionString: string)
        (sql: string)
        : Task =
        let rec attempt (retriesLeft: int) : Task =
            task {
                try
                    use conn = getConnection connectionString
                    do! conn.OpenAsync()
                    use cmd = conn.CreateCommand()
                    cmd.CommandText <- sql
                    do! cmd.ExecuteNonQueryAsync() :> Task
                with ex when isDeadlock ex && retriesLeft > 0 ->
                    do! attempt (retriesLeft - 1)
            }

        attempt 4

    /// Embedded `Sql/*.sql`. A missing file throws here.
    let private loadSql (name: string) : string =
        let stream =
            Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
        if isNull stream then
            failwith $"Missing embedded SQL resource {name}"
        else
            use reader = new StreamReader(stream, Encoding.UTF8)
            reader.ReadToEnd()

    let private schemaSql = loadSql "schema.sql"
    let private appendEventSql = loadSql "append-event.sql"
    let private eventsAfterSql = loadSql "events-after.sql"
    let private eventsAllSql = loadSql "events-all.sql"
    let private eventBySubmissionSql = loadSql "event-by-submission.sql"
    let private readNodesSql = loadSql "read-nodes.sql"
    let private upsertGraphSql = loadSql "upsert-graph.sql"
    let private insertNodeSql = loadSql "insert-node.sql"
    let private insertNodeChildSql = loadSql "insert-node-child.sql"
    let private updateDocumentStateSql = loadSql "update-document-state.sql"
    let private updatePersistStateSql = loadSql "update-persist-state.sql"
    let private updatePersistedSql = loadSql "update-persisted-node.sql"
    let private updateReceivedNodeSql = loadSql "update-received-node.sql"

    /// Read every embedded SQL file. Call this at startup, outside the
    /// connection-failure handler, so a missing file stops the process.
    let ensureSqlLoaded () : unit =
        ignore
            [ schemaSql
              appendEventSql
              eventsAfterSql
              eventsAllSql
              eventBySubmissionSql
              readNodesSql
              upsertGraphSql
              insertNodeSql
              insertNodeChildSql
              updateDocumentStateSql
              updatePersistStateSql
              updatePersistedSql
              updateReceivedNodeSql ]

    let initSchema (connectionString: string) : Task =
        executeWithDeadlockRetry connectionString schemaSql

    type EventRow =
        { event_id: int
          payload: string
          recorded_at: DateTime }

    type EventStamp = {
        submissionId: Guid
        recordedAt: DateTime
    }

    /// Connection plus the stamp held from apply until the append.
    type EventStampHold = {
        connectionString: string
        stamp: EventStamp option ref
    }

    type GraphSingletonRow =
        { root_id: Guid
          revision: int }

    type NodeDbRow =
        { id: Guid
          text: string
          name: string // null from SQL when column is NULL
          css_classes: string
          update_time: DateTime
          kind: string
          document_state: string
          persist_state: string
          persisted_version: int
          changed_version: int }

    type NodeChildDbRow =
        { parent_id: Guid
          ordinal: int
          child_id: Guid
          ownership: string }

    let private cssJson (classes: CssClasses) : string =
        JsonConvert.SerializeObject(CssClass.toList classes)

    let private decodeCss (json: string) : CssClasses =
        if String.IsNullOrWhiteSpace json then
            CssClass.empty
        else
            try
                CssClass.ofList (JsonConvert.DeserializeObject<string list>(json))
            with _ ->
                CssClass.empty


    type private AppendedEvent = {
        eventId: int
        submissionId: Guid
        json: string
        recordedAt: DateTime
    }

    let private executeAppend
        (connectionString: string)
        (row: AppendedEvent)
        : Task =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            let! _ =
                conn.ExecuteAsync(
                    appendEventSql,
                    {| event_id = row.eventId
                       submission_id = row.submissionId
                       payload = row.json
                       recorded_at = row.recordedAt |})
            return ()
        }

    let appendEvent
        (connectionString: string)
        (eventId: int)
        (submissionId: Guid)
        (json: string)
        : Task =
        executeAppend
            connectionString
            { eventId = eventId
              submissionId = submissionId
              json = json
              recordedAt = NodeUpdateTime.now () }

    let private stampNode (time: DateTime) (nodeId: NodeId) (graph: Graph) =
        match Map.tryFind nodeId graph.nodes with
        | None -> graph
        | Some node ->
            let stamped = NodeUpdateTime.withStamp time node
            { graph with nodes = Map.add nodeId stamped graph.nodes }

    let private stampOp (time: DateTime) (graph: Graph) (op: Op) =
        match op with
        | Op.NewNode(nodeId, _) -> stampNode time nodeId graph
        | Op.NewSpecialNode(nodeId, _, _) -> stampNode time nodeId graph
        | Op.SetText(nodeId, _, _) -> stampNode time nodeId graph
        | Op.SetClasses(nodeId, _, _) -> stampNode time nodeId graph
        | Op.SetName(nodeId, _, _) -> stampNode time nodeId graph
        | Op.Replace(parentId, _, _) -> stampNode time parentId graph
        | Op.SetUpdateTime _ -> graph

    let private stampOps (time: DateTime) (ops: Op list) (state: GraphAtEvent) =
        { state with graph = List.fold (stampOp time) state.graph ops }

    let private rememberStamp
        (stamp: EventStamp option ref)
        (event: Ev)
        (time: DateTime)
        =
        stamp.Value <-
            Some {
                submissionId = event.submissionId
                recordedAt = time
            }

    /// Database apply uses one clock reading for the node and recorded_at.
    let stampPosted
        (hold: EventStampHold)
        (event: Ev)
        (ops: Op list)
        (state: GraphAtEvent)
        =
        if String.IsNullOrWhiteSpace hold.connectionString then
            state
        else
            let time = NodeUpdateTime.now ()
            rememberStamp hold.stamp event time
            stampOps time ops state

    let eventStampHold
        (connectionString: string)
        (stamp: EventStamp option ref)
        : EventStampHold =
        { connectionString = connectionString
          stamp = stamp }

    let private takeStamp (stamp: EventStamp option ref) (event: Ev) =
        match stamp.Value with
        | Some held when held.submissionId = event.submissionId ->
            stamp.Value <- None
            held.recordedAt
        | _ -> NodeUpdateTime.now ()

    let appendStampedEvent (hold: EventStampHold) (persisted: Ev) =
        executeAppend
            hold.connectionString
            { eventId = EventId.value persisted.id
              submissionId = persisted.submissionId
              json = EventLogFile.encodeEvent persisted
              recordedAt = takeStamp hold.stamp persisted }
        |> Async.AwaitTask
        |> Async.RunSynchronously

    let private nextApplied (event: Ev) (result: ApplyResult) =
        let state =
            match result with
            | ApplyResult.Changed next -> next
            | ApplyResult.Unchanged next -> next
            | ApplyResult.Invalid(next, _) -> next
        { state with eventId = event.id }

    let private consStamp
        (row: EventRow)
        (event: Ev)
        (result: ApplyResult)
        stamps
        =
        match result, Ev.ops event with
        | ApplyResult.Changed _, Some ops -> (row.recorded_at, ops) :: stamps
        | _ -> stamps

    let private foldStamp (cursor, stamps) (row: EventRow) =
        match EventLogFile.decodeEvent row.payload with
        | Error _ -> cursor, stamps
        | Ok event ->
            let result =
                match event.body with
                | EventBody.Notice _ -> ApplyResult.Unchanged cursor
                | _ -> Ev.apply event cursor
            nextApplied event result, consStamp row event result stamps

    let private stampsFor (before: GraphAtEvent) (rows: EventRow list) =
        let _, stamps = List.fold foldStamp (before, []) rows
        List.rev stamps

    let clearEvents (connectionString: string) : Task =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            do! conn.ExecuteAsync("DELETE FROM events") :> Task
        }

    /// Schema plus an empty graph. Identity on events restarts at 1.
    let resetStoredTables (connectionString: string) : Task<unit> =
        task {
            do! initSchema connectionString
            do!
                executeWithDeadlockRetry
                    connectionString
                    ("TRUNCATE TABLE events, node_children, nodes, graph " +
                     "RESTART IDENTITY CASCADE;")
            return ()
        }

    let getEventsAfter
        (connectionString: string)
        (afterEventId: int)
        : Task<EventRow list> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            let! rows =
                conn.QueryAsync<EventRow>(
                    eventsAfterSql,
                    {| after = afterEventId |})
            return rows |> Seq.toList
        }

    /// Replay stamps each applied node from that event's recorded_at.
    let stampReplayed
        (connectionString: string)
        (before: GraphAtEvent)
        (finalState: GraphAtEvent)
        =
        if String.IsNullOrWhiteSpace connectionString then
            finalState
        else
            let rows =
                getEventsAfter
                    connectionString
                    (EventId.value before.eventId)
                |> Async.AwaitTask
                |> Async.RunSynchronously
            stampsFor before rows
            |> List.fold
                (fun state (time, ops) -> stampOps time ops state)
                finalState

    let getEvents (connectionString: string) : Task<EventRow list> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            let! rows =
                conn.QueryAsync<EventRow>(eventsAllSql)
            return rows |> Seq.toList
        }

    /// One stored event for submission-id dedupe outside the hot window.
    let tryEventBySubmission
        (connectionString: string)
        (submissionId: Guid)
        : Task<EventRow option> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            let! row =
                conn.QueryFirstOrDefaultAsync<EventRow>(
                    eventBySubmissionSql,
                    {| id = submissionId |})
            if obj.ReferenceEquals(row, null) then
                return None
            else
                return Some row
        }

    /// Tip id, so startup can place `nextId` without loading every row.
    let getMaxEventId (connectionString: string) : Task<int option> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            use cmd = conn.CreateCommand()
            cmd.CommandText <- "SELECT MAX(event_id) FROM events"
            let! boxed = cmd.ExecuteScalarAsync()
            if isNull boxed || boxed = box DBNull.Value then
                return None
            else
                return Some (System.Convert.ToInt32 boxed)
        }

    let tryGetGraphSingleton (connectionString: string) : Task<GraphSingletonRow option> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()

            let! row =
                conn.QueryFirstOrDefaultAsync<GraphSingletonRow>(
                    "SELECT root_id, revision FROM graph WHERE singleton = 1")

            return if obj.ReferenceEquals(row, null) then None else Some row
        }

    let isEmpty (connectionString: string) : Task<bool> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()

            let! hasGraph =
                conn.QuerySingleAsync<bool>(
                    "SELECT EXISTS (SELECT 1 FROM graph)")

            return not hasGraph
        }

    let private readNodeRows (conn: NpgsqlConnection) : Task<NodeDbRow list> =
        task {
            let! rows =
                conn.QueryAsync<NodeDbRow>(readNodesSql)
            return rows |> Seq.toList
        }

    let private readChildRows (conn: NpgsqlConnection) : Task<NodeChildDbRow list> =
        task {
            let! rows =
                conn.QueryAsync<NodeChildDbRow>(
                    "SELECT parent_id, ordinal, child_id, ownership FROM node_children")

            return rows |> Seq.toList
        }

    let private decodeProjectionEventId (eventId: int) =
        EventId.fromJson eventId

    let tryLoadGraphFromProjection (connectionString: string) 
            : Task<Result<Graph * EventId, string>> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()

            let! singleton =
                conn.QueryFirstOrDefaultAsync<GraphSingletonRow>(
                    "SELECT root_id, revision FROM graph WHERE singleton = 1")

            match
                if obj.ReferenceEquals(singleton, null) then
                    None
                else
                    Some singleton
            with
            | None -> return Ok(Graph.create (), EventId.zero)
            | Some gRow ->
                let! nRows = readNodeRows conn |> Async.AwaitTask
                let! cRows = readChildRows conn |> Async.AwaitTask

                if List.isEmpty nRows then
                    return Ok(Graph.create (), decodeProjectionEventId gRow.revision)
                else

                let nPersist =
                    nRows
                    |> List.map (fun r ->
                        ({ id = r.id
                           text = r.text
                           name =
                            if isNull r.name then
                                None
                            else
                                Some r.name
                           kind = r.kind
                           documentState = r.document_state
                           persistState = r.persist_state
                           persistedVersion = r.persisted_version
                           changedVersion = r.changed_version
                           cssClassNames = CssClass.toList (decodeCss r.css_classes)
                           updateTime = NodeUpdateTime.toDbPrecision r.update_time }
                        : GraphProjection.NodePersistenceRow))

                let cPersist =
                    cRows
                    |> List.map (fun r ->
                        ({ parentId = r.parent_id
                           ordinal = r.ordinal
                           childId = r.child_id
                           ownership =
                            match r.ownership with
                            | "owner" -> Ownership.Owner
                            | "ref" -> Ownership.Ref
                            | x -> failwith $"invalid ownership: {x}" }
                        : GraphProjection.ChildPersistenceRow))

                let rootId = NodeId gRow.root_id

                return
                    match GraphProjection.graphFromPersistence rootId nPersist cPersist with
                    | Ok g -> Ok(g, decodeProjectionEventId gRow.revision)
                    | Error e -> Error e
        }

    let replaceGraphProjectionWithTx (tx: IDbTransaction) (graph: Graph) (revision: int) : Task =
        task {
            let conn = tx.Connection :?> NpgsqlConnection

            do! conn.ExecuteAsync("TRUNCATE node_children, nodes RESTART IDENTITY CASCADE", transaction = tx)
                :> Task

            do!
                conn.ExecuteAsync(
                    upsertGraphSql,
                    {| root = graph.root.Value; rev = revision |},
                    tx)
                :> Task

            let nodeRows = GraphProjection.nodeRowsFromGraph graph

            for r in nodeRows do
                let nameParam: obj = match r.name with | None -> null | Some n -> box n

                do!
                    conn.ExecuteAsync(
                        insertNodeSql,
                        {| id = r.id
                           text = r.text
                           name = nameParam
                           css = cssJson (CssClass.ofList r.cssClassNames)
                           update_time = NodeUpdateTime.toDbPrecision r.updateTime
                           kind = r.kind
                           document_state = r.documentState
                           persist_state = r.persistState
                           persisted_version = r.persistedVersion
                           changed_version = r.changedVersion |},
                        tx)
                    :> Task

            let childRows = GraphProjection.childRowsFromGraph graph

            for c in childRows do
                let own =
                    match c.ownership with
                    | Ownership.Owner -> "owner"
                    | Ownership.Ref -> "ref"

                do!
                    conn.ExecuteAsync(
                        insertNodeChildSql,
                        {| p = c.parentId
                           o = c.ordinal
                           c = c.childId
                           own = own |},
                        tx)
                    :> Task
        }

    let private logLoadFallback (dataDir: string option) (reason: string) =
        match dataDir with
        | None -> ()
        | Some dir -> ErrorLog.append dir "LOAD-FALLBACK" reason

    /// Same load as `loadPersistedState`. `Some` dataDir records a fallback.
    let loadPersistedStateFor
        (connectionString: string)
        (dataDir: string option)
        : Task<GraphAtEvent> =
        task {
            let! proj =
                tryLoadGraphFromProjection connectionString
                |> Async.AwaitTask

            let graph, eventId =
                match proj with
                | Ok (g, id) -> g, id
                | Error reason ->
                    logLoadFallback dataDir reason
                    Graph.create (), EventId.zero

            return
                { graph = graph
                  eventId = eventId }
        }

    let loadPersistedState (connectionString: string) : Task<GraphAtEvent> =
        loadPersistedStateFor connectionString None

    /// Truncate SQL tables and replace the projection from a pre-loaded file `GraphAtEvent`.
    let rebuildFromDocumentFiles (connectionString: string) (fileState: GraphAtEvent) : Task =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            use tx = conn.BeginTransaction()

            do!
                conn.ExecuteAsync(
                    "TRUNCATE node_children, nodes RESTART IDENTITY CASCADE",
                    transaction = tx)
                :> Task

            do! conn.ExecuteAsync("DELETE FROM graph", transaction = tx) :> Task

            do!
                replaceGraphProjectionWithTx
                    tx
                    fileState.graph
                    (EventId.value fileState.eventId)
                |> Async.AwaitTask
            tx.Commit()
        }

    let private executeSql
        (connectionString: string)
        (sql: string)
        (args: obj)
        : Task<unit> =
        task {
            use conn = getConnection connectionString
            do! conn.OpenAsync()
            let! _ = conn.ExecuteAsync(sql, args)
            return ()
        }

    let private rowOf (graph: Graph) (nodeId: NodeId) =
        Map.tryFind nodeId graph.nodes
        |> Option.map GraphProjection.nodeRowFromNode

    let private writeDocumentState connectionString graph nodeId =
        match rowOf graph nodeId with
        | None -> task { return () }
        | Some row ->
            executeSql
                connectionString
                updateDocumentStateSql
                {| id = row.id
                   document_state = row.documentState |}

    let private writePersistState connectionString graph nodeId =
        match rowOf graph nodeId with
        | None -> task { return () }
        | Some row ->
            executeSql
                connectionString
                updatePersistStateSql
                {| id = row.id
                   persist_state = row.persistState
                   persisted_version = row.persistedVersion
                   changed_version = row.changedVersion |}

    let private writePersistedNode connectionString graph nodeId =
        match rowOf graph nodeId with
        | None -> task { return () }
        | Some row ->
            executeSql
                connectionString
                updatePersistedSql
                {| id = row.id
                   persist_state = row.persistState
                   persisted_version = row.persistedVersion
                   changed_version = row.changedVersion
                   update_time = row.updateTime |}

    let private writeReceivedNode connectionString graph nodeId =
        match rowOf graph nodeId with
        | None -> task { return () }
        | Some row ->
            let nameParam: obj =
                match row.name with
                | None -> null
                | Some name -> box name
            executeSql
                connectionString
                updateReceivedNodeSql
                {| id = row.id
                   text = row.text
                   name = nameParam
                   css = cssJson (CssClass.ofList row.cssClassNames)
                   update_time = row.updateTime
                   kind = row.kind
                   document_state = row.documentState
                   persist_state = row.persistState
                   persisted_version = row.persistedVersion
                   changed_version = row.changedVersion |}

    /// One node row for a Notice. Other Notices do not write.
    let writeNoticeRow
        (connectionString: string)
        (notice: Notice)
        (graph: Graph)
        : Task =
        match notice with
        | Notice.NodeParsed nodeId
        | Notice.NodeUnparsed nodeId ->
            writeDocumentState connectionString graph nodeId
        | Notice.NodeUnpersisted nodeId ->
            writePersistState connectionString graph nodeId
        | Notice.NodePersisted (nodeId, _, _) ->
            writePersistedNode connectionString graph nodeId
        | Notice.NodeReceived nodeId ->
            writeReceivedNode connectionString graph nodeId
        | Notice.NodeUploading _
        | Notice.NodeParsing _
        | Notice.NodePersisting _
        | Notice.PersistFailed _
        | Notice.ParseFailed _
        | Notice.ActorStopped _ ->
            task { return () }
