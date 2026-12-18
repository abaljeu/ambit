module Gambol.Shared.Tests.ChangeAmendmentTests

open System
open Xunit
open Gambol.Shared
open GraphChildMapHelpers

let private applyFirst ops state =
    match ChangeAmendment.applyOps ops state with
    | ApplyResult.Changed st, false, _ -> st
    | other -> failwith $"first: {other}"

let private postedEvent commandName ops =
    { id = EventId.fromJson 5
      submissionId = Guid.NewGuid()
      authority = Authority "Browser"
      commandName = commandName
      body = EventBody.Change ops }

let private applyPosted graphOnly commandName ops state =
    let event = postedEvent commandName ops
    let result, amended, applied =
        ChangeAmendment.applyPosted graphOnly event.id event ops state
    result, amended, applied, event

let private assertStoredDiffers
    (posted: Op list)
    (applied: Op list)
    (event: Ev)
    =
    Assert.NotEqual<Op list>(posted, applied)
    let stored = { event with body = EventBody.Change applied }
    let postedOps: Op list option = Ev.ops event
    let storedOps: Op list option = Ev.ops stored
    Assert.NotEqual(postedOps, storedOps)

let private stateWithChild (text: string) =
    let initialState =
        { graph = Graph.create ()
          eventId = EventId.zero }

    let childId = NodeId.New()
    let ops =
        [ Op.NewNode(childId, text)
          Op.Replace(Graph.rootId, [], [ ChildNode.owner childId ]) ]

    match ChangeValidation.applyOps ops initialState with
    | ApplyResult.Changed st -> st, childId
    | _ -> failwith "bootstrap failed"

[<Fact>]
let ``applyOps amends stale SetText collision`` () =
    let state, nodeId = stateWithChild "x0"
    let opsA = [ Op.SetText(nodeId, "x0", "xA") ]
    let state =
        match ChangeAmendment.applyOps opsA state with
        | ApplyResult.Changed st, false, _ -> st
        | other -> failwith $"changeA: {other}"

    let opsB = [ Op.SetText(nodeId, "x0", "xB") ]
    let result, amended, applied = ChangeAmendment.applyOps opsB state
    Assert.True(amended)
    Assert.NotEqual<Op list>(opsB, applied)
    match result with
    | ApplyResult.Changed st ->
        Assert.Equal("xA", st.graph.nodes.[nodeId].text)
        Assert.Equal(1, (Graph.children st.graph nodeId).Length)
    | _ -> failwith $"changeB result: {result}"

[<Fact>]
let ``applyOps amends stale SetClasses with set delta`` () =
    let state, nodeId = stateWithChild "tagged"
    let prior = CssClass.ofList [ "a"; "b" ]
    let setup = [ Op.SetClasses(nodeId, CssClass.empty, prior) ]
    let state =
        match ChangeAmendment.applyOps setup state with
        | ApplyResult.Changed st, false, _ -> st
        | other -> failwith $"setup: {other}"

    let opsA = [ Op.SetClasses(nodeId, prior, CssClass.ofList [ "b" ]) ]
    let state =
        match ChangeAmendment.applyOps opsA state with
        | ApplyResult.Changed st, false, _ -> st
        | other -> failwith $"changeA: {other}"

    let opsB =
        [ Op.SetClasses(nodeId, prior, CssClass.ofList [ "a"; "b"; "c" ]) ]
    let result, amended, applied = ChangeAmendment.applyOps opsB state
    Assert.True(amended)
    Assert.NotEqual<Op list>(opsB, applied)
    match result with
    | ApplyResult.Changed st ->
        let classes = st.graph.nodes.[nodeId].cssClasses |> CssClass.toList |> Set.ofList
        Assert.Equal<Set<string>>(Set.ofList [ "b"; "c" ], classes)
    | _ -> failwith $"changeB result: {result}"

let private stateWithParentChild (parentText: string) (childText: string) =
    let initialState =
        { graph = Graph.create ()
          eventId = EventId.zero }

    let parentId = NodeId.New()
    let childId = NodeId.New()
    let ops =
        [ Op.NewNode(parentId, parentText)
          Op.NewNode(childId, childText)
          Op.Replace(Graph.rootId, [], [ ChildNode.owner parentId ])
          Op.Replace(parentId, [], [ ChildNode.owner childId ]) ]

    match ChangeValidation.applyOps ops initialState with
    | ApplyResult.Changed st -> st, parentId, childId
    | _ -> failwith "bootstrap failed"

[<Fact>]
let ``applyOps amends stale Replace collision`` () =
    let state, parentId, child0 = stateWithParentChild "p" "c0"
    let childA = NodeId.New()
    let opsA =
        [ Op.NewNode(childA, "a")
          Op.Replace(
              parentId,
              [ ChildNode.owner child0 ],
              [ ChildNode.owner childA ]) ]
    let state =
        match ChangeAmendment.applyOps opsA state with
        | ApplyResult.Changed st, false, _ -> st
        | other -> failwith $"changeA: {other}"

    let childB = NodeId.New()
    let opsB =
        [ Op.NewNode(childB, "b")
          Op.Replace(
              parentId,
              [ ChildNode.owner child0 ],
              [ ChildNode.owner childB ]) ]
    let result, amended, applied = ChangeAmendment.applyOps opsB state
    Assert.True(amended)
    Assert.NotEqual<Op list>(opsB, applied)
    match result with
    | ApplyResult.Changed st ->
        let children = Graph.children st.graph parentId
        Assert.Equal(2, children.Length)
        Assert.Contains(ChildNode.owner childA, children)
        Assert.Contains(ChildNode.owner childB, children)
    | _ -> failwith $"changeB result: {result}"

let private stateWithNamed (name: string) =
    let initialState =
        { graph = Graph.create ()
          eventId = EventId.zero }
    let childId = NodeId.New()
    let ops =
        [ Op.NewNode(childId, "body")
          Op.SetName(childId, "", name)
          Op.Replace(Graph.rootId, [], [ ChildNode.owner childId ]) ]
    match ChangeValidation.applyOps ops initialState with
    | ApplyResult.Changed st -> st, childId
    | _ -> failwith "bootstrap failed"

[<Fact>]
let ``applyPosted amended SetText stores ops that differ from posted`` () =
    let state, nodeId = stateWithChild "x0"
    let state = applyFirst [ Op.SetText(nodeId, "x0", "xA") ] state
    let posted = [ Op.SetText(nodeId, "x0", "xB") ]
    let doors =
        [ false, "Edit"
          true, "Edit"
          false, "Parse"
          true, "Parse" ]
    for graphOnly, commandName in doors do
        let result, amended, applied, event =
            applyPosted graphOnly commandName posted state
        Assert.True(amended)
        assertStoredDiffers posted applied event
        match result with
        | ApplyResult.Changed _ -> ()
        | other -> failwith $"result: {other}"

[<Fact>]
let ``applyPosted amended SetName stores ops that differ from posted`` () =
    let state, nodeId = stateWithNamed "alpha"
    let state = applyFirst [ Op.SetName(nodeId, "alpha", "nameA") ] state
    let posted = [ Op.SetName(nodeId, "alpha", "nameB") ]
    let result, amended, applied, event =
        applyPosted false "Edit" posted state
    Assert.True(amended)
    assertStoredDiffers posted applied event
    match result with
    | ApplyResult.Changed st ->
        Assert.Equal(
            "nameA",
            Filename.tryValue st.graph.nodes.[nodeId].name |> Option.get)
    | other -> failwith $"result: {other}"

[<Fact>]
let ``applyPosted amended SetClasses stores ops that differ from posted`` () =
    let state, nodeId = stateWithChild "tagged"
    let prior = CssClass.ofList [ "a"; "b" ]
    let state =
        applyFirst [ Op.SetClasses(nodeId, CssClass.empty, prior) ] state
    let state =
        applyFirst [ Op.SetClasses(nodeId, prior, CssClass.ofList [ "b" ]) ] state
    let posted =
        [ Op.SetClasses(nodeId, prior, CssClass.ofList [ "a"; "b"; "c" ]) ]
    let result, amended, applied, event =
        applyPosted false "Edit" posted state
    Assert.True(amended)
    assertStoredDiffers posted applied event
    match result with
    | ApplyResult.Changed st ->
        let classes =
            st.graph.nodes.[nodeId].cssClasses |> CssClass.toList |> Set.ofList
        Assert.Equal<Set<string>>(Set.ofList [ "b"; "c" ], classes)
    | other -> failwith $"result: {other}"

[<Fact>]
let ``applyPosted amended Replace stores ops that differ from posted`` () =
    let state, parentId, child0 = stateWithParentChild "p" "c0"
    let childA = NodeId.New()
    let state =
        applyFirst
            [ Op.NewNode(childA, "a")
              Op.Replace(
                  parentId,
                  [ ChildNode.owner child0 ],
                  [ ChildNode.owner childA ]) ]
            state
    let childB = NodeId.New()
    let posted =
        [ Op.NewNode(childB, "b")
          Op.Replace(
              parentId,
              [ ChildNode.owner child0 ],
              [ ChildNode.owner childB ]) ]
    let result, amended, applied, event =
        applyPosted false "Edit" posted state
    Assert.True(amended)
    assertStoredDiffers posted applied event
    match result with
    | ApplyResult.Changed st ->
        let children = Graph.children st.graph parentId
        Assert.Equal(2, children.Length)
        Assert.Contains(ChildNode.owner childA, children)
        Assert.Contains(ChildNode.owner childB, children)
    | other -> failwith $"result: {other}"

[<Fact>]
let ``applyPosted amended mixed list stores ops that differ from posted`` () =
    let state, nodeId = stateWithChild "x0"
    let state = applyFirst [ Op.SetText(nodeId, "x0", "xA") ] state
    let extra = NodeId.New()
    let posted =
        [ Op.NewNode(extra, "keep")
          Op.SetText(nodeId, "x0", "xB") ]
    let result, amended, applied, event =
        applyPosted false "Edit" posted state
    Assert.True(amended)
    assertStoredDiffers posted applied event
    match result with
    | ApplyResult.Changed _ -> Assert.Equal(4, applied.Length)
    | other -> failwith $"result: {other}"

[<Fact>]
let ``applyPosted without amendment stores the posted ops`` () =
    let state, nodeId = stateWithChild "x0"
    let posted = [ Op.SetText(nodeId, "x0", "xA") ]
    let result, amended, applied, event =
        applyPosted false "Edit" posted state
    Assert.False(amended)
    Assert.Equal<Op list>(posted, applied)
    let storedOps: Op list option =
        Ev.ops { event with body = EventBody.Change applied }
    Assert.Equal(Ev.ops event, storedOps)
    match result with
    | ApplyResult.Changed _ -> ()
    | other -> failwith $"result: {other}"

let private namedNode id kind name owner state text =
    Node.Create(
        id,
        text = text,
        name = Filename.create name,
        owner = owner,
        kind = Special kind,
        documentState = state)

let private placeOwned parentId childId graph =
    let len = (Graph.children graph parentId).Length
    Graph.replace parentId len [] [ ChildNode.owner childId ] graph
    |> ModelBuilder.requireOk "place"

/// Workspace `home` owns `name`. TRASH already owns another Node of that name.
let private workspaceWithTrashTwin kind name state text =
    let wsId = NodeId.New()
    let incomingId = NodeId.New()
    let previousId = NodeId.New()
    let graph =
        Graph.create ()
        |> addDetachedMany
            [ namedNode wsId Workspace "home" Graph.workspacesId Current "home"
              namedNode incomingId kind name wsId state text
              namedNode previousId kind name Graph.trashId state text ]
        |> placeOwned Graph.workspacesId wsId
        |> placeOwned wsId incomingId
        |> placeOwned Graph.trashId previousId
    graph, wsId, incomingId, previousId

let private assertPurgedTwin
    (kindName: string)
    (name: string)
    (state: DocumentStateEnum)
    (text: string)
    (graph: Graph)
    (wsId: NodeId)
    (incomingId: NodeId)
    (previousId: NodeId)
    : Graph
    =
    let client =
        ResidentProjection.visibleClosureGraph (Some incomingId) graph
    Assert.False(
        Map.containsKey previousId client.nodes,
        $"{kindName} occupant Header is absent from the client closure")
    let classified =
        ViewModelDeleteOps.classifyDeleteForChildSpan client wsId 0 1
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.MoveToTrash, classified.[0].action)
    let ops = ViewModelDeleteOps.planDeleteChildSpan client classified
    match
        ResidentProjection.applyOps
            ops
            { graph = client; eventId = EventId.zero }
    with
    | ApplyResult.Changed _ -> ()
    | other -> failwith $"client apply: {other}"
    let serverState = { graph = graph; eventId = EventId.zero }
    match ChangeValidation.applyOps ops serverState with
    | ApplyResult.Invalid (_, msg) ->
        Assert.Contains("name conflict", msg)
        Assert.Contains(name, msg)
    | other -> failwith $"expected name conflict, got {other}"
    let result, amended, applied, _ =
        applyPosted false "Delete" ops serverState
    Assert.True(amended)
    Assert.False(
        applied
        |> List.exists (function
            | Op.SetName(id, _, _) when id = incomingId -> true
            | _ -> false),
        "incoming Node keeps its name")
    match result with
    | ApplyResult.Changed st ->
        Assert.False(
            Map.containsKey previousId st.graph.ownerParentByChild,
            "older TRASH Node is omitted from ownership")
        Assert.False(
            Graph.children st.graph Graph.trashId
            |> List.exists (fun c -> c.id = previousId),
            "older TRASH Node is absent from TRASH")
        Assert.Equal(state, Node.documentStateEnum st.graph.nodes.[incomingId])
        Assert.Equal(text, st.graph.nodes.[incomingId].text)
        Assert.Equal(Filename.Ok name, st.graph.nodes.[incomingId].name)
        Assert.Equal(
            Some Graph.trashId,
            Map.tryFind incomingId st.graph.ownerParentByChild)
        Assert.True(
            Graph.children st.graph Graph.trashId
            |> List.exists (fun c ->
                c.id = incomingId && c.ref = Ownership.Owner),
            "incoming Node is Owned under TRASH")
        st.graph
    | other -> failwith $"applyPosted: {other}"

[<Fact>]
let ``applyPosted deletes the older TRASH File and keeps the incoming name`` () =
    let graph, wsId, incomingId, previousId =
        workspaceWithTrashTwin File "notes.txt" Unparsed ""
    assertPurgedTwin
        "File"
        "notes.txt"
        Unparsed
        ""
        graph
        wsId
        incomingId
        previousId
    |> ignore

[<Fact>]
let ``applyPosted deletes the older TRASH Directory and keeps the incoming name`` () =
    let graph0, wsId, incomingId, previousId =
        workspaceWithTrashTwin Directory "docs" Current "docs"
    let pageId = NodeId.New()
    let graph =
        graph0
        |> addDetachedMany
            [ Node.Create(pageId, text = "page", owner = previousId) ]
        |> placeOwned previousId pageId
    let stored =
        assertPurgedTwin
            "Directory"
            "docs"
            Current
            "docs"
            graph
            wsId
            incomingId
            previousId
    Assert.False(
        Map.containsKey pageId stored.ownerParentByChild,
        "older Directory subtree leaves ownership")

[<Fact>]
let ``applyPosted rejects a name conflict outside TRASH`` () =
    let wsId = NodeId.New()
    let existingId = NodeId.New()
    let graph =
        Graph.create ()
        |> addDetachedMany
            [ namedNode wsId Workspace "home" Graph.workspacesId Current "home"
              namedNode existingId File "notes.txt" wsId Current "body" ]
        |> placeOwned Graph.workspacesId wsId
        |> placeOwned wsId existingId
    let incomingId = NodeId.New()
    let ops =
        [ Op.NewSpecialNode(incomingId, File, "notes.txt")
          ChildListWire.append
              wsId
              (Graph.children graph wsId)
              [ ChildNode.owner incomingId ] ]
    let result, amended, _, _ =
        applyPosted false "Delete" ops { graph = graph; eventId = EventId.zero }
    Assert.False(amended)
    match result with
    | ApplyResult.Invalid (_, msg) -> Assert.Contains("name conflict", msg)
    | other -> failwith $"expected Invalid, got {other}"

[<Fact>]
let ``applyPosted no-op SetText collision amends to empty ops`` () =
    let state, nodeId = stateWithChild "x0"
    let state = applyFirst [ Op.SetText(nodeId, "x0", "xB") ] state
    let posted = [ Op.SetText(nodeId, "x0", "xB") ]
    let result, amended, applied, event =
        applyPosted false "Edit" posted state
    Assert.True(amended)
    assertStoredDiffers posted applied event
    Assert.Equal<Op list>([], applied)
    match result with
    | ApplyResult.Unchanged _ -> ()
    | other -> failwith $"result: {other}"

[<Fact>]
let ``applyPosted amends stale TRASH Replace on prefix reorder omit and duplicate`` () =
    let baseGraph, wsId, incomingId, previousId =
        workspaceWithTrashTwin File "notes.txt" Unparsed ""
    let lateId = NodeId.New()
    let serverGraph =
        baseGraph
        |> addDetachedMany
            [ namedNode lateId File "late.txt" Graph.trashId Unparsed "" ]
        |> placeOwned Graph.trashId lateId

    let runCase
        (label: string)
        (server: Graph)
        (clientTrash: ChildNode list)
        (dropped: NodeId list)
        =
        let closure0 =
            ResidentProjection.visibleClosureGraph (Some incomingId) server
        let client =
            Graph.fromNodes
                closure0.root
                closure0.nodes
                (Map.add Graph.trashId clientTrash closure0.childMap)
        let classified =
            ViewModelDeleteOps.classifyDeleteForChildSpan client wsId 0 1
        let ops = ViewModelDeleteOps.planDeleteChildSpan client classified
        let result, amended, _, _ =
            applyPosted false "Delete" ops { graph = server; eventId = EventId.zero }
        Assert.True(amended, $"{label}: expected amended")
        match result with
        | ApplyResult.Changed st ->
            for occId in dropped do
                Assert.False(
                    Map.containsKey occId st.graph.ownerParentByChild,
                    $"{label}: occupant {occId} omitted from ownership")
            Assert.Equal<ChildNode list>(
                [ ChildNode.owner lateId; ChildNode.owner incomingId ],
                Graph.children st.graph Graph.trashId)
            Assert.Equal(Filename.Ok "notes.txt", st.graph.nodes.[incomingId].name)
        | other -> failwith $"{label}: {other}"

    runCase "prefix" serverGraph [ ChildNode.owner previousId ] [ previousId ]
    runCase
        "reorder"
        serverGraph
        [ ChildNode.owner lateId; ChildNode.owner previousId ]
        [ previousId ]
    runCase "omit" serverGraph [ ChildNode.owner lateId ] [ previousId ]

    let dupId = NodeId.New()
    let dupNode = namedNode dupId File "Notes.TXT" Graph.trashId Unparsed ""
    let dupNodes = Map.add dupId dupNode serverGraph.nodes
    let dupTrash =
        [ ChildNode.owner previousId
          ChildNode.owner dupId
          ChildNode.owner lateId ]
    let dupServer =
        Graph.fromNodes
            serverGraph.root
            dupNodes
            (Map.add Graph.trashId dupTrash serverGraph.childMap)
    runCase
        "duplicate occupants"
        dupServer
        [ ChildNode.owner previousId ]
        [ previousId; dupId ]

    let staleRemove =
        [ Op.Replace(Graph.trashId, [ ChildNode.owner lateId ], []) ]
    let removeRes, removeAmended, _, _ =
        applyPosted
            false
            "Delete"
            staleRemove
            { graph = serverGraph; eventId = EventId.zero }
    Assert.True(removeAmended, "stale removal: expected amended")
    match removeRes with
    | ApplyResult.Changed st ->
        Assert.Equal<ChildNode list>(
            [ ChildNode.owner previousId ],
            Graph.children st.graph Graph.trashId)
    | other -> failwith $"stale removal: {other}"

[<Fact>]
let ``applyPosted purges TRASH twins of artifacts under a deleted Normal Node`` () =
    let wsId = NodeId.New()
    let sectionId = NodeId.New()
    let incomingFileId = NodeId.New()
    let incomingDirId = NodeId.New()
    let olderWrapperId = NodeId.New()
    let olderNestedFileId = NodeId.New()
    let keepFileId = NodeId.New()
    let olderDirId = NodeId.New()
    let olderPageId = NodeId.New()
    let graph =
        Graph.create ()
        |> addDetachedMany
            [ namedNode wsId Workspace "home" Graph.workspacesId Current "home"
              Node.Create(sectionId, text = "wrapper", owner = wsId)
              namedNode incomingFileId File "notes.txt" sectionId Unparsed ""
              namedNode incomingDirId Directory "docs" sectionId Current "docs"
              Node.Create(olderWrapperId, text = "old", owner = Graph.trashId)
              namedNode olderNestedFileId File "Notes.TXT" olderWrapperId Unparsed ""
              namedNode keepFileId File "keep.txt" olderWrapperId Unparsed ""
              namedNode olderDirId Directory "docs" Graph.trashId Current "docs"
              Node.Create(olderPageId, text = "page", owner = olderDirId) ]
        |> placeOwned Graph.workspacesId wsId
        |> placeOwned wsId sectionId
        |> placeOwned sectionId incomingFileId
        |> placeOwned sectionId incomingDirId
        |> placeOwned Graph.trashId olderWrapperId
        |> placeOwned olderWrapperId olderNestedFileId
        |> placeOwned olderWrapperId keepFileId
        |> placeOwned Graph.trashId olderDirId
        |> placeOwned olderDirId olderPageId

    let client = ResidentProjection.visibleClosureGraph (Some sectionId) graph
    Assert.False(Map.containsKey olderNestedFileId client.nodes)
    Assert.False(Map.containsKey olderDirId client.nodes)
    let classified = ViewModelDeleteOps.classifyDeleteForChildSpan client wsId 0 1
    let ops = ViewModelDeleteOps.planDeleteChildSpan client classified
    let serverState = { graph = graph; eventId = EventId.zero }
    match ChangeValidation.applyOps ops serverState with
    | ApplyResult.Invalid (_, msg) -> Assert.Contains("name conflict", msg)
    | other -> failwith $"expected name conflict, got {other}"
    let result, amended, _, _ = applyPosted false "Delete" ops serverState
    Assert.True(amended)
    match result with
    | ApplyResult.Changed st ->
        Assert.False(Map.containsKey olderNestedFileId st.graph.ownerParentByChild)
        Assert.False(Map.containsKey olderDirId st.graph.ownerParentByChild)
        Assert.False(Map.containsKey olderPageId st.graph.ownerParentByChild)
        Assert.Equal(
            Some Graph.trashId,
            Map.tryFind olderWrapperId st.graph.ownerParentByChild)
        Assert.Equal(
            Some olderWrapperId,
            Map.tryFind keepFileId st.graph.ownerParentByChild)
        Assert.Equal(
            Some Graph.trashId,
            Map.tryFind sectionId st.graph.ownerParentByChild)
        Assert.Equal(Filename.Ok "notes.txt", st.graph.nodes.[incomingFileId].name)
        Assert.Equal(Filename.Ok "docs", st.graph.nodes.[incomingDirId].name)
    | other -> failwith $"applyPosted: {other}"

let private workspaceWithTwoFiles (firstName: string) (secondName: string) =
    let wsId = NodeId.New()
    let firstId = NodeId.New()
    let secondId = NodeId.New()
    let previousId = NodeId.New()
    let graph =
        Graph.create ()
        |> addDetachedMany
            [ namedNode wsId Workspace "home" Graph.workspacesId Current "home"
              namedNode firstId File firstName wsId Unparsed ""
              namedNode secondId File secondName wsId Unparsed ""
              namedNode previousId File firstName Graph.trashId Unparsed "" ]
        |> placeOwned Graph.workspacesId wsId
        |> placeOwned wsId firstId
        |> placeOwned wsId secondId
        |> placeOwned Graph.trashId previousId
    graph, wsId, firstId, secondId, previousId

let private planDeleteAtIndex (graph: Graph) (parentId: NodeId) (index: int) =
    let classified =
        ViewModelDeleteOps.classifyDeleteForChildSpan graph parentId index (index + 1)
    ViewModelDeleteOps.planDeleteChildSpan graph classified

let private applyClientOps (ops: Op list) (graph: Graph) =
    match ResidentProjection.applyOps ops { graph = graph; eventId = EventId.zero } with
    | ApplyResult.Changed st -> st.graph
    | other -> failwith $"client apply: {other}"

[<Fact>]
let ``applyPosted amends second Delete when TRASH anchor is out of bounds`` () =
    let serverGraph, wsId, firstId, secondId, previousId =
        workspaceWithTwoFiles "notes.txt" "second.txt"
    let client0 = ResidentProjection.visibleClosureGraph (Some firstId) serverGraph
    Assert.False(Map.containsKey previousId client0.nodes)
    let delete1 = planDeleteAtIndex client0 wsId 0
    let client1 = applyClientOps delete1 client0
    let delete2 = planDeleteAtIndex client1 wsId 0
    let _client2 = applyClientOps delete2 client1

    let server0 = { graph = serverGraph; eventId = EventId.zero }
    let res1, amended1, _, _ = applyPosted false "Delete" delete1 server0
    Assert.True(amended1)
    let server1 =
        match res1 with
        | ApplyResult.Changed st -> st
        | other -> failwith $"delete1 applyPosted: {other}"
    Assert.Equal<ChildNode list>(
        [ ChildNode.owner firstId ],
        Graph.children server1.graph Graph.trashId)

    match ChangeValidation.applyOps delete2 server1 with
    | ApplyResult.Invalid (_, msg) -> Assert.Equal("old span out of bounds", msg)
    | other -> failwith $"expected old span out of bounds, got {other}"

    let res2, amended2, _, _ = applyPosted false "Delete" delete2 server1
    Assert.True(amended2)
    match res2 with
    | ApplyResult.Changed st ->
        Assert.False(Map.containsKey previousId st.graph.ownerParentByChild)
        Assert.Equal<ChildNode list>(
            [ ChildNode.owner firstId; ChildNode.owner secondId ],
            Graph.children st.graph Graph.trashId)
    | other -> failwith $"delete2 applyPosted: {other}"

[<Fact>]
let ``applyPosted amends out-of-bounds TRASH twin collision and non-TRASH Replace`` () =
    let wsId = NodeId.New()
    let subId = NodeId.New()
    let firstId = NodeId.New()
    let secondId = NodeId.New()
    let previousId = NodeId.New()
    let serverGraph =
        Graph.create ()
        |> addDetachedMany
            [ namedNode wsId Workspace "home" Graph.workspacesId Current "home"
              namedNode subId Directory "sub" wsId Current "sub"
              namedNode firstId File "notes.txt" wsId Unparsed ""
              namedNode secondId File "notes.txt" subId Unparsed ""
              namedNode previousId File "notes.txt" Graph.trashId Unparsed "" ]
        |> placeOwned Graph.workspacesId wsId
        |> placeOwned wsId firstId
        |> placeOwned wsId subId
        |> placeOwned subId secondId
        |> placeOwned Graph.trashId previousId
    let client0 = ResidentProjection.visibleClosureGraph (Some firstId) serverGraph
    let client0 =
        let edges, nodes = ResidentProjection.wantAnswer serverGraph [ subId ]
        match ResidentProjection.installWantAnswer edges nodes client0 with
        | Ok g -> g
        | Error msg -> failwith msg
    let delete1 = planDeleteAtIndex client0 wsId 0
    let client1 = applyClientOps delete1 client0
    let delete2 = planDeleteAtIndex client1 subId 0
    let server0 = { graph = serverGraph; eventId = EventId.zero }
    let server1 =
        match applyPosted false "Delete" delete1 server0 with
        | ApplyResult.Changed st, true, _, _ -> st
        | other -> failwith $"delete1: {other}"

    match ChangeValidation.applyOps delete2 server1 with
    | ApplyResult.Invalid (_, msg) -> Assert.Equal("old span out of bounds", msg)
    | other -> failwith $"expected old span out of bounds, got {other}"

    let res2, amended2, _, _ = applyPosted false "Delete" delete2 server1
    Assert.True(amended2)
    match res2 with
    | ApplyResult.Changed st ->
        Assert.False(Map.containsKey firstId st.graph.ownerParentByChild)
        Assert.Equal<ChildNode list>(
            [ ChildNode.owner secondId ],
            Graph.children st.graph Graph.trashId)
        Assert.Equal(Filename.Ok "notes.txt", st.graph.nodes.[secondId].name)
    | other -> failwith $"trash twin delete2: {other}"

    let pId = NodeId.New()
    let childA = NodeId.New()
    let childB = NodeId.New()
    let nonTrashGraph =
        Graph.create ()
        |> addDetachedMany
            [ Node.Create(pId, text = "p", owner = Graph.rootId)
              Node.Create(childA, text = "a", owner = pId)
              Node.Create(childB, text = "b", owner = pId) ]
        |> placeOwned Graph.rootId pId
        |> placeOwned pId childB
    let nonTrashState = { graph = nonTrashGraph; eventId = EventId.zero }
    let staleOps =
        [ Op.Replace(
              pId,
              [ ChildNode.owner childA; ChildNode.owner childB ],
              [ ChildNode.owner childA ]) ]
    match ChangeValidation.applyOps staleOps nonTrashState with
    | ApplyResult.Invalid (_, msg) -> Assert.Equal("old span out of bounds", msg)
    | other -> failwith $"expected old span out of bounds, got {other}"

    let ntRes, ntAmended, _, _ = applyPosted false "Delete" staleOps nonTrashState
    Assert.True(ntAmended)
    match ntRes with
    | ApplyResult.Changed st ->
        Assert.Equal<ChildNode list>([], Graph.children st.graph pId)
    | other -> failwith $"non-trash applyPosted: {other}"
