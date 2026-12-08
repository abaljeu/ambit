module Gambol.Server.Tests.PersistApplyTests

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.Server.Tests.TestBackend

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error error ->
        Assert.Fail($"{label}: {error}")
        Unchecked.defaultof<_>

let private addRootChild text =
    let childId = NodeId.New()
    childId,
    [ Op.NewNode(childId, text)
      Op.Replace(Graph.rootId, [], [ ChildNode.owner childId ]) ]

let private appendRootChild text (graph: Graph) =
    let childId = NodeId.New()
    let oldChildren = GraphChildren.get graph Graph.rootId
    childId,
    [ Op.NewNode(childId, text)
      Op.Replace(
          Graph.rootId,
          oldChildren,
          oldChildren @ [ ChildNode.owner childId ]) ]

let private wireEvent submissionId ops : Ev =
    { id = EventIdFixtures.storedId 99
      submissionId = submissionId
      authority = Authority "Wire"
      commandName = "persist-apply"
      body = EventBody.Change ops }

let private eventsSince (handlers: CoreMailboxAccess) after =
    requireOk "getEventsSince" (handlers.getEventsSince after)

let private keepStore (event: Ev) (_accepted: CoreChangesAccepted) =
    Ok event

let private appendStore
    (handlers: CoreMailboxAccess)
    (event: Ev)
    (accepted: CoreChangesAccepted)
    =
    let confirmed =
        accepted.events
        |> List.tryFind (fun stored ->
            stored.submissionId = event.submissionId)
        |> Option.defaultValue event
    handlers.appendEvent confirmed |> Result.map (fun () -> confirmed)

let private applyThenAppend (handlers: CoreMailboxAccess) event =
    let _, accepted =
        requireOk
            "applyEvent"
            (handlers.applyEvent
                event
                false
                (appendStore handlers event))
    let stored = Assert.Single(eventsSince handlers (EventId.zero))
    Assert.Equal(event.submissionId, stored.submissionId)
    accepted

let private fileNodeWithText () =
    let fileId = NodeId.New()
    let node =
        Node.Create(
            fileId,
            text = "hello",
            name = Filename.create "note.txt",
            kind = Special File)
    fileId, node

let private editFileText eventId fileId oldText newText : Ev =
    { id = EventIdFixtures.storedId eventId
      submissionId = Guid.NewGuid()
      authority = Authority "Browser"
      commandName = "Edit"
      body = EventBody.Change [ Op.SetText(fileId, oldText, newText) ] }

[<Fact>]
let ``FileAgent applyEvent marks a File Node at the later Edit id`` () =
    let fileId, node = fileNodeWithText ()
    let agent = FileAgent.create (newTempDir ())
    let handlers = (FileAgent.persist agent).handlers
    let seeded =
        match handlers.graphAtEvent () with
        | Error error ->
            Assert.Fail($"graphAtEvent: {error}")
            Unchecked.defaultof<_>
        | Ok state ->
            Graph.addDetachedNode node state.graph
    handlers.replaceGraph (Notice.NodePersisting fileId) seeded
    let first = editFileText 4 fileId "hello" "first"
    let second = editFileText 5 fileId "first" "second"
    requireOk
        "first edit"
        (handlers.applyEvent first false (keepStore first))
    |> ignore
    requireOk
        "second edit"
        (handlers.applyEvent second false (keepStore second))
    |> ignore
    let state = requireOk "graphAtEvent" (handlers.graphAtEvent ())
    let live = state.graph.nodes.[fileId]
    Assert.Equal(PersistState.Unpersisted, live.documentState.persistState)
    Assert.Equal(EventIdFixtures.storedId 5, live.documentState.changedVersion)
    Assert.Equal("second", live.text)

[<Fact>]
let ``FileAgent applyEvent applies Ev Ops without leftover Change`` () =
    let childId, ops = addRootChild "persist-apply-file"
    let event = wireEvent (Guid.NewGuid()) ops
    let agent = FileAgent.create (newTempDir ())
    let handlers = (FileAgent.persist agent).handlers
    let accepted = applyThenAppend handlers event
    let state = requireOk "graphAtEvent" (handlers.graphAtEvent ())
    Assert.Equal("persist-apply-file", state.graph.nodes.[childId].text)
    Assert.Equal(event.submissionId, Assert.Single(accepted.events).submissionId)

[<Fact>]
let ``DbAgent applyEvent applies Ev Ops without leftover Change`` () =
    let childId, ops = addRootChild "persist-apply-db"
    let event = wireEvent (Guid.NewGuid()) ops
    let initial =
        { graph = Graph.create (); eventId = EventId.zero }
    let agent = DbAgent.createForTest initial (fun _ -> Ok [])
    let handlers = (DbAgent.persist agent).handlers
    let accepted = applyThenAppend handlers event
    let state = requireOk "graphAtEvent" (handlers.graphAtEvent ())
    Assert.Equal("persist-apply-db", state.graph.nodes.[childId].text)
    Assert.Equal(event.submissionId, Assert.Single(accepted.events).submissionId)

[<Fact>]
let ``CoreEventDispatch persist apply does not copy Ev to leftover Change`` () =
    let childId, ops = addRootChild "no-change-copy"
    let event = { wireEvent (Guid.NewGuid()) ops with id = EventId.zero }
    let persist = FileAgent.persist (FileAgent.create (newTempDir ()))
    let host =
        CoreMailbox.host
            (CoreActorPool.create ())
            persist
            admittedCredentials
    try
        let stored =
            CoreMailboxApi.postEvent host testCaller event
            |> Async.RunSynchronously
            |> requireOk "postEvent"
        let state =
            CoreMailboxApi.graphAtEvent host
            |> Async.RunSynchronously
            |> requireOk "graphAtEvent"
        Assert.Equal("no-change-copy", state.graph.nodes.[childId].text)
        Assert.Equal(event.submissionId, stored.submissionId)
        match Ev.ops stored with
        | Some storedOps ->
            Assert.Equal<Op list>(ops, List.take ops.Length storedOps)
        | None -> Assert.Fail("expected Change EventBody Ops")
        let logged =
            CoreMailboxApi.getEventsSince host (EventId.zero)
            |> Async.RunSynchronously
        Assert.Equal(
            event.submissionId,
            Assert.Single(changesOnly logged).submissionId)
    finally
        CoreMailboxApi.dispose host

let private withPersistedVersions changed persisted node =
    { node with
        documentState =
            { node.documentState with
                persistState = PersistState.Persisted
                changedVersion = changed
                persistedVersion = persisted } }

let private fileAt text persisted =
    let fileId = NodeId.New()
    let node =
        Node.Create(
            fileId,
            text = text,
            name = Filename.create "note.txt",
            kind = Special File)
        |> withPersistedVersions EventId.zero persisted
    fileId, node

let private seedPersisted (handlers: CoreMailboxAccess) fileId node =
    let state = requireOk "seed graphAtEvent" (handlers.graphAtEvent ())
    handlers.replaceGraph
        (Notice.NodePersisting fileId)
        (Graph.addDetachedNode node state.graph)

let private editAction id body : Ev =
    { id = EventIdFixtures.storedId id
      submissionId = Guid.NewGuid()
      authority = Authority "Browser"
      commandName = "Edit"
      body = body }

let private fileHandlers () =
    let agent = FileAgent.create (newTempDir ())
    (FileAgent.persist agent).handlers

let private applyAction (handlers: CoreMailboxAccess) event =
    requireOk
        "applyEvent"
        (handlers.applyEvent event false (keepStore event))
    |> ignore
    requireOk "graphAtEvent" (handlers.graphAtEvent ())

let private assertVersions state fileId text changed persisted =
    let live = state.graph.nodes.[fileId]
    Assert.Equal(text, live.text)
    Assert.Equal(PersistState.Unpersisted, live.documentState.persistState)
    Assert.Equal(changed, live.documentState.changedVersion)
    Assert.Equal(persisted, live.documentState.persistedVersion)

/// Edit at V, then Undo or Redo at a later id. persistedVersion stays.
let private editThenAction
    (handlers: CoreMailboxAccess)
    actionId
    bodyFor
    =
    let version = EventIdFixtures.storedId 4
    let persisted = EventIdFixtures.storedId 2
    let fileId, node = fileAt "hello" persisted
    seedPersisted handlers fileId node
    let edit =
        editAction 4 (EventBody.Change [ Op.SetText(fileId, "hello", "edited") ])
    applyAction handlers edit |> ignore
    let action = editAction actionId (bodyFor version fileId)
    let state = applyAction handlers action
    fileId, persisted, state

[<Fact>]
let ``Undo sets changedVersion to the Undo event and leaves persistedVersion`` () =
    let undo version fileId =
        EventBody.Undo(version, [ Op.SetText(fileId, "edited", "hello") ])
    let fileId, persisted, state =
        editThenAction (fileHandlers ()) 9 undo
    assertVersions
        state fileId "hello" (EventIdFixtures.storedId 9) persisted

[<Fact>]
let ``Redo sets changedVersion to the Redo event and leaves persistedVersion`` () =
    let handlers = fileHandlers ()
    let version = EventIdFixtures.storedId 4
    let persisted = EventIdFixtures.storedId 2
    let fileId, node = fileAt "hello" persisted
    seedPersisted handlers fileId node
    applyAction handlers (
        editAction 4 (EventBody.Change [ Op.SetText(fileId, "hello", "edited") ]))
    |> ignore
    applyAction handlers (
        editAction 9 (
            EventBody.Undo(version, [ Op.SetText(fileId, "edited", "hello") ])))
    |> ignore
    let state =
        applyAction handlers (
            editAction 12 (
                EventBody.Redo(
                    EventIdFixtures.storedId 9,
                    [ Op.SetText(fileId, "hello", "edited") ])))
    assertVersions
        state fileId "edited" (EventIdFixtures.storedId 12) persisted

let private assertPersistMark state fileId text persisted changed =
    let live = state.graph.nodes.[fileId]
    Assert.Equal(text, live.text)
    Assert.Equal(PersistState.Unpersisted, live.documentState.persistState)
    Assert.Equal(persisted, live.documentState.persistedVersion)
    Assert.Equal(changed, live.documentState.changedVersion)
    Assert.Equal(ParseState.Parsed, live.documentState.parseState)

[<Fact>]
let ``Undo sets persistState Unpersisted and leaves persistedVersion`` () =
    let undo version fileId =
        EventBody.Undo(version, [ Op.SetText(fileId, "edited", "hello") ])
    let handlers = fileHandlers ()
    let fileId, persisted, state = editThenAction handlers 9 undo
    assertPersistMark
        state fileId "hello" persisted (EventIdFixtures.storedId 9)

[<Fact>]
let ``Redo sets persistState Unpersisted and leaves persistedVersion`` () =
    let handlers = fileHandlers ()
    let version = EventIdFixtures.storedId 4
    let undoId = EventIdFixtures.storedId 9
    let persisted = EventIdFixtures.storedId 2
    let redoId = EventIdFixtures.storedId 12
    let fileId, node = fileAt "hello" persisted
    seedPersisted handlers fileId node
    applyAction handlers (
        editAction 4 (EventBody.Change [ Op.SetText(fileId, "hello", "edited") ]))
    |> ignore
    applyAction handlers (
        editAction 9 (
            EventBody.Undo(version, [ Op.SetText(fileId, "edited", "hello") ])))
    |> ignore
    let state =
        applyAction handlers (
            editAction 12 (
                EventBody.Redo(
                    undoId, [ Op.SetText(fileId, "hello", "edited") ])))
    assertPersistMark state fileId "edited" persisted redoId

let private postBody host commandName body =
    let event =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = commandName
          body = body }
    CoreMailboxApi.postEvent host testCaller event |> Async.StartAsTask

let private stateOf host = task {
    let! state = CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
    return requireOk "graphAtEvent" state
}

let private artifactText dataDir graph fileId =
    let path =
        DocumentPersistPath.resolveArtifactPath dataDir graph fileId
        |> requireOk "path"
    if File.Exists path then File.ReadAllText path else ""

/// Loaded Windows runs missed a four-second poll. The bound is a backstop.
let private persistWait = TimeSpan.FromSeconds 30.0

let rec private pollUntil label ready (start: DateTime) : Task<unit> = task {
    let! ok = ready ()
    if ok || (DateTime.UtcNow - start) >= persistWait then
        Assert.True(ok, label)
    else
        do! Task.Delay 20
        return! pollUntil label ready start
}

let private waitUntil label ready = pollUntil label ready DateTime.UtcNow

/// PersistThread posts this after the write, stamped with the state it read.
let private persistedFileAtOrAfter fileId version event =
    match event.body with
    | EventBody.Notice (Notice.NodePersisted (id, written, _)) ->
        id = fileId
        && EventId.value written >= EventId.value version
    | _ -> false

let private eventsOf host =
    CoreMailboxApi.getEventsSince host EventId.zero
    |> Async.StartAsTask

let private childUnlinked graph fileId childId =
    GraphChildren.get graph fileId
    |> List.forall (fun child -> child.id <> childId)

[<Fact>]
let ``Undo pushes the document root and the persist thread writes the undone graph`` () =
    task {
        let dataDir = newTempDir ()
        let host = admittedHostFile (FileAgent.create dataDir)
        try
            let! initial = stateOf host
            let workspaceId, workspaceOps =
                FileNodeOps.planCreateWorkspace initial.graph "home"
            let! workspace =
                postBody host "Create workspace" (EventBody.Change workspaceOps)
            requireOk "workspace" workspace |> ignore
            let! afterWorkspace = stateOf host
            let fileId, fileOps =
                FileNodeOps.planCreateOwnedFile
                    afterWorkspace.graph workspaceId "note.txt"
            let! file =
                postBody host "Create file" (EventBody.Change fileOps)
            requireOk "file" file |> ignore
            CoreMailboxApi.postNotice host (Notice.NodeParsed fileId)
            do!
                waitUntil "parsed file" (fun () -> task {
                    let! state = stateOf host
                    return
                        state.graph.nodes.[fileId].parseState
                        = ParseState.Parsed
                })
            let! afterFile = stateOf host
            let childId = NodeId.New()
            let oldChildren = GraphChildren.get afterFile.graph fileId
            let addChild =
                EventBody.Change [
                    Op.NewNode(childId, "edited")
                    Op.Replace(
                        fileId,
                        oldChildren,
                        oldChildren @ [ ChildNode.owner childId ])
                ]
            let! edited = postBody host "Edit" addChild
            let storedEdit = requireOk "edit" edited
            do!
                waitUntil "edited file" (fun () -> task {
                    let! state = stateOf host
                    let text = artifactText dataDir state.graph fileId
                    return text.Contains "edited"
                })
            let! undone =
                postBody
                    host
                    "Edit"
                    (EventBody.Undo(storedEdit.id, []))
            let storedUndo = requireOk "undo" undone
            do!
                waitUntil "undone file" (fun () -> task {
                    let! state = stateOf host
                    let! events = eventsOf host
                    let text = artifactText dataDir state.graph fileId
                    let unlinked =
                        childUnlinked state.graph fileId childId
                    let wrote =
                        List.exists
                            (persistedFileAtOrAfter fileId storedUndo.id)
                            events
                    return
                        unlinked
                        && wrote
                        && not (text.Contains "edited")
                })
            let! final = stateOf host
            let! events = eventsOf host
            let wroteFile =
                List.exists
                    (persistedFileAtOrAfter fileId storedUndo.id)
                    events
            Assert.True(wroteFile, "persist thread wrote the file after Undo")
            Assert.Equal(
                storedUndo.id,
                final.graph.nodes.[fileId].documentState.changedVersion)
        finally
            CoreMailboxApi.dispose host
    }

let private execSql connStr sql = task {
    use conn = Database.getConnection connStr
    do! conn.OpenAsync()
    use command = conn.CreateCommand()
    command.CommandText <- sql
    let! _ = command.ExecuteNonQueryAsync()
    return ()
}

let private scalar connStr sql = task {
    use conn = Database.getConnection connStr
    do! conn.OpenAsync()
    use command = conn.CreateCommand()
    command.CommandText <- sql
    return! command.ExecuteScalarAsync()
}

let private projectionRevision connStr = task {
    let! result =
        scalar connStr "SELECT revision FROM graph WHERE singleton = 1"
    if isNull result || result = box DBNull.Value then
        return None
    else
        return Some(Convert.ToInt32 result)
}

let private nodeStored connStr (nodeId: NodeId) = task {
    let! result =
        scalar
            connStr
            ("SELECT COUNT(*)::int FROM nodes WHERE id = '"
             + nodeId.Value.ToString()
             + "'")
    return Convert.ToInt32 result
}

let private projectionWrites connStr = task {
    let! result =
        scalar
            connStr
            ("SELECT COALESCE(string_agg(revision::text, ',' ORDER BY id), '') "
             + "FROM ambit_test_projection_writes")
    match string result with
    | "" -> return []
    | text ->
        return text.Split(',') |> Array.map int |> Array.toList
}

let private eventRowCount connStr = task {
    let! result = scalar connStr "SELECT COUNT(*)::int FROM events"
    return Convert.ToInt32 result
}

/// Persist notices are their own rows. This counts the Change row.
let private changeRowCount connStr = task {
    let! result =
        scalar
            connStr
            ("SELECT COUNT(*)::int FROM events "
             + "WHERE payload NOT LIKE '%\"kind\":\"notice\"%'")
    return Convert.ToInt32 result
}

let private fixtureSql name =
    Path.Combine(AppContext.BaseDirectory, "fixtures", name)
    |> File.ReadAllText

let private orderGuardInstall = fixtureSql "order-guard-install.sql"

let private orderGuardDrop = fixtureSql "order-guard-drop.sql"

let private projectionFailInstall = fixtureSql "projection-fail-install.sql"

let private projectionFailDrop = fixtureSql "projection-fail-drop.sql"

/// One Change that adds a Workspace and a File under it.
let private fileUnderNewWorkspace (graph: Graph) fileName =
    let state = { graph = graph; eventId = EventId.zero }
    let workspaceId, workspaceOps =
        FileNodeOps.planCreateWorkspace graph "home"
    let withWorkspace =
        match Op.applyAll workspaceOps state with
        | ApplyResult.Changed next -> next.graph
        | ApplyResult.Unchanged next -> next.graph
        | ApplyResult.Invalid (_, error) ->
            Assert.Fail(error)
            graph
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile
            withWorkspace
            workspaceId
            fileName
    fileId, workspaceOps @ fileOps

let private hostWithAppend connStr appendEvent =
    let persist = DbAgent.persist (DbAgent.create connStr)
    let filling = {
        persist with
            handlers = {
                persist.handlers with
                    appendEvent = appendEvent
            }
    }
    CoreMailbox.host
        (CoreActorPool.create ())
        filling
        admittedCredentials

/// The first post's guard lookup succeeds. The store lookup, before append, fails.
let private hostWithFirstStoreLookup connStr =
    let persist = DbAgent.persist (DbAgent.create connStr)
    let original = persist.handlers.findSubmissionEvent
    let firstId = ref None
    let failed = ref false
    let filling = {
        persist with
            handlers = {
                persist.handlers with
                    findSubmissionEvent = fun submissionId ->
                        match firstId.Value, failed.Value with
                        | None, _ ->
                            firstId.Value <- Some submissionId
                            original submissionId
                        | Some id, false when id = submissionId ->
                            failed.Value <- true
                            Error "lookup failed"
                        | _ -> original submissionId
            }
    }
    CoreMailbox.host
        (CoreActorPool.create ())
        filling
        admittedCredentials

[<Fact>]
let ``a failed append leaves the projection and the graph unchanged`` () =
    task {
        let connStr = requireDbConnStr ()
        do! resetTestDatabase connStr
        let host =
            hostWithAppend connStr (fun _ -> Error "append failed")
        try
            let childId, ops = addRootChild "failed-append"
            let! before = stateOf host
            let! revisionBefore = projectionRevision connStr
            let! countBefore = eventRowCount connStr
            let! posted =
                postBody host "Create" (EventBody.Change ops)
            match posted with
            | Ok _ -> Assert.Fail("expected append Error")
            | Error error -> Assert.Contains("append failed", error)
            let! after = stateOf host
            let! revisionAfter = projectionRevision connStr
            let! countAfter = eventRowCount connStr
            Assert.Equal(before.eventId, after.eventId)
            Assert.False(after.graph.nodes.ContainsKey childId)
            Assert.Equal(revisionBefore, revisionAfter)
            Assert.Equal(countBefore, countAfter)
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``a posted Change keeps the projection revision on the stored event id`` () =
    task {
        let connStr = requireDbConnStr ()
        do! resetTestDatabase connStr
        try
            do! execSql connStr orderGuardInstall
            let host = admittedHostDb (DbAgent.create connStr)
            try
                let childId, ops = addRootChild "stored-before-projection"
                let! revisionBefore = projectionRevision connStr
                let! countBefore = changeRowCount connStr
                let! posted =
                    postBody host "Create" (EventBody.Change ops)
                let stored = requireOk "post" posted
                let! after = stateOf host
                let! revision = projectionRevision connStr
                let! countAfter = changeRowCount connStr
                let storedId = EventId.value stored.id
                Assert.Equal(
                    "stored-before-projection",
                    after.graph.nodes.[childId].text)
                Assert.Equal(Some storedId, revision)
                Assert.Equal(countBefore + 1, countAfter)
                Assert.NotEqual(revisionBefore, revision)
            finally
                CoreMailboxApi.dispose host
        finally
            execSql connStr orderGuardDrop
            |> fun drop -> drop.GetAwaiter().GetResult()
    }

[<Fact>]
let ``a failed projection after a stored event advances the graph and the next edit writes both projections`` () =
    task {
        let connStr = requireDbConnStr ()
        do! resetTestDatabase connStr
        try
            do! execSql connStr projectionFailInstall
            let host = admittedHostDb (DbAgent.create connStr)
            try
                let! initial = stateOf host
                let fileId, opsA =
                    fileUnderNewWorkspace initial.graph "projection-one"
                let! revisionBefore = projectionRevision connStr
                let! posted =
                    postBody host "Create" (EventBody.Change opsA)
                let storedFirst = requireOk "first post" posted
                let storedId = storedFirst.id
                let! afterFail = stateOf host
                let flagged = afterFail.graph.nodes.[fileId]
                Assert.True(
                    EventId.value afterFail.eventId >= EventId.value storedId,
                    "live graph follows the stored event")
                Assert.Equal(storedId, flagged.documentState.changedVersion)
                let! logged = eventsOf host
                let fileFlagged =
                    logged
                    |> List.exists (fun event ->
                        match event.body with
                        | EventBody.Notice (Notice.NodeUnpersisted id) ->
                            id = fileId
                        | _ -> false)
                Assert.True(fileFlagged, "file flagged for persistence")
                Assert.Equal("projection-one", flagged.text)
                let! revisionAfterFail = projectionRevision connStr
                Assert.Equal(revisionBefore, revisionAfterFail)
                let! storedA = nodeStored connStr fileId
                Assert.Equal(0, storedA)
                let! writesAfterFail = projectionWrites connStr
                Assert.Empty(writesAfterFail)
                let childB, opsB =
                    appendRootChild "projection-two" afterFail.graph
                let! second =
                    postBody host "Create" (EventBody.Change opsB)
                let storedSecond = requireOk "second post" second
                let! afterSecond = stateOf host
                let! revision = projectionRevision connStr
                let! writes = projectionWrites connStr
                let! nodeA = nodeStored connStr fileId
                let! nodeB = nodeStored connStr childB
                let secondId = EventId.value storedSecond.id
                Assert.Equal(
                    "projection-one",
                    afterSecond.graph.nodes.[fileId].text)
                Assert.Equal(
                    "projection-two",
                    afterSecond.graph.nodes.[childB].text)
                Assert.True(
                    EventId.value afterSecond.eventId >= secondId,
                    "live graph follows the second stored event")
                Assert.Equal(Some secondId, revision)
                Assert.Equal(1, nodeA)
                Assert.Equal(1, nodeB)
                Assert.Equal<int list>(
                    [ EventId.value storedId; secondId ],
                    writes)
            finally
                CoreMailboxApi.dispose host
        finally
            execSql connStr projectionFailDrop
            |> fun drop -> drop.GetAwaiter().GetResult()
    }

[<Fact>]
let ``a store Error before the append leaves nothing for the next edit to write`` () =
    task {
        let connStr = requireDbConnStr ()
        do! resetTestDatabase connStr
        let host = hostWithFirstStoreLookup connStr
        try
            let childA, opsA = addRootChild "lookup-one"
            let! before = stateOf host
            let! posted =
                postBody host "Create" (EventBody.Change opsA)
            match posted with
            | Ok _ -> Assert.Fail("expected lookup Error")
            | Error error -> Assert.Contains("lookup failed", error)
            let! afterFail = stateOf host
            Assert.Equal(before.eventId, afterFail.eventId)
            Assert.False(afterFail.graph.nodes.ContainsKey childA)
            let childB, opsB =
                appendRootChild "lookup-two" afterFail.graph
            let! second =
                postBody host "Create" (EventBody.Change opsB)
            let storedSecond = requireOk "second post" second
            let! afterSecond = stateOf host
            let! revision = projectionRevision connStr
            let! nodeA = nodeStored connStr childA
            let! nodeB = nodeStored connStr childB
            let secondId = EventId.value storedSecond.id
            Assert.False(afterSecond.graph.nodes.ContainsKey childA)
            Assert.Equal(
                "lookup-two",
                afterSecond.graph.nodes.[childB].text)
            Assert.Equal(Some secondId, revision)
            Assert.Equal(0, nodeA)
            Assert.Equal(1, nodeB)
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``a file step Error after a stored event still returns Ok`` () =
    task {
        let connStr = requireDbConnStr ()
        do! resetTestDatabase connStr
        let persist = DbAgent.persist (DbAgent.create connStr)
        let append = persist.handlers.appendEvent
        let filling = {
            persist with
                handlers = {
                    persist.handlers with
                        appendEvent = fun event ->
                            match event.body with
                            | EventBody.Notice _ ->
                                Error "file step failed"
                            | _ -> append event
                }
        }
        let host =
            CoreMailbox.host
                (CoreActorPool.create ())
                filling
                admittedCredentials
        try
            let! initial = stateOf host
            let _, ops =
                fileUnderNewWorkspace initial.graph "file-step-error"
            let! posted =
                postBody host "Create" (EventBody.Change ops)
            let stored = requireOk "post" posted
            Assert.Equal("Create", stored.commandName)
            Assert.True(EventId.value stored.id > 0)
            let! _ = stateOf host
            return ()
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``a post does not wait on the projection write`` () =
    task {
        let connStr = requireDbConnStr ()
        do! resetTestDatabase connStr
        let entered =
            TaskCompletionSource<unit>(
                TaskCreationOptions.RunContinuationsAsynchronously)
        let release =
            TaskCompletionSource<unit>(
                TaskCreationOptions.RunContinuationsAsynchronously)
        let agent = DbAgent.create connStr
        DbAgent.holdProjection agent (fun () ->
            entered.TrySetResult() |> ignore
            release.Task.Wait())
        let host = admittedHostDb agent
        try
            let childId, ops = addRootChild "projection-after-reply"
            let! revisionBefore = projectionRevision connStr
            let posting =
                postBody host "Create" (EventBody.Change ops)
            do! entered.Task
            Assert.True(
                posting.IsCompleted,
                "post returns before the projection write")
            let stored = requireOk "post" posting.Result
            let! revisionHeld = projectionRevision connStr
            Assert.Equal(revisionBefore, revisionHeld)
            Assert.Equal("Create", stored.commandName)
            release.TrySetResult() |> ignore
            let! after = stateOf host
            let! revision = projectionRevision connStr
            let! storedNode = nodeStored connStr childId
            Assert.Equal(
                "projection-after-reply",
                after.graph.nodes.[childId].text)
            Assert.Equal(Some(EventId.value stored.id), revision)
            Assert.Equal(1, storedNode)
        finally
            release.TrySetResult() |> ignore
            CoreMailboxApi.dispose host
    }

let private dbTime (value: obj) =
    match value with
    | :? DateTime as time -> NodeUpdateTime.toDbPrecision time
    | :? DateTimeOffset as time ->
        NodeUpdateTime.toDbPrecision time.UtcDateTime
    | other ->
        failwith $"recorded_at came back as {other.GetType().Name}"

let private recordedAt (connStr: string) (eventId: EventId) = task {
    use conn = Database.getConnection connStr
    do! conn.OpenAsync()
    use command = conn.CreateCommand()
    command.CommandText <-
        "SELECT recorded_at FROM events WHERE event_id = @id"
    command.Parameters.AddWithValue("id", EventId.value eventId) |> ignore
    let! result = command.ExecuteScalarAsync()
    return dbTime result
}

[<Fact>]
let ``a replayed node keeps its event time`` () = task {
    let connStr = requireDbConnStr ()
    do! resetTestDatabase connStr
    let entered =
        TaskCompletionSource<unit>(
            TaskCreationOptions.RunContinuationsAsynchronously)
    let release =
        TaskCompletionSource<unit>(
            TaskCreationOptions.RunContinuationsAsynchronously)
    let agent = DbAgent.create connStr
    DbAgent.holdProjection agent (fun () ->
        entered.TrySetResult() |> ignore
        release.Task.Wait())
    let host = admittedHostDb agent
    try
        let childId, ops = addRootChild "replay-time"
        let posting =
            postBody host "Create" (EventBody.Change ops)
        do! entered.Task
        let stored = requireOk "post" posting.Result
        let! recorded = recordedAt connStr stored.id
        let replay = DbAgent.create connStr
        let replayHost = admittedHostDb replay
        try
            let! state = stateOf replayHost
            Assert.Equal(
                recorded,
                NodeUpdateTime.toDbPrecision
                    state.graph.nodes.[childId].updateTime)
        finally
            CoreMailboxApi.dispose replayHost
    finally
        release.TrySetResult() |> ignore
        CoreMailboxApi.dispose host
}
