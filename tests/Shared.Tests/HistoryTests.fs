module HistoryTests

open System
open Gambol.Shared
open GraphChildMapHelpers
open Microsoft.FSharp.Reflection
open Xunit

let private expectChanged (result: ApplyResult) : GraphAtEvent =
    match result with
    | ApplyResult.Changed state -> state
    | ApplyResult.Unchanged _ -> failwith "expected Changed, got Unchanged"
    | ApplyResult.Invalid(_, msg) -> failwithf "expected Changed, got Invalid: %s" msg

let private expectInvalid (result: ApplyResult) : GraphAtEvent * string =
    match result with
    | ApplyResult.Invalid(state, msg) -> state, msg
    | ApplyResult.Changed _ -> failwith "expected Invalid, got Changed"
    | ApplyResult.Unchanged _ -> failwith "expected Invalid, got Unchanged"

let private findNodeByText (text: string) (state: GraphAtEvent) : Node =
    state.graph.nodes
    |> Map.toSeq
    |> Seq.map snd
    |> Seq.find (fun n -> n.text = text)

let private stateWithNodes (nodes: Node list) =
    let graph0 = Graph.create ()
    { graph = addDetachedMany nodes graph0
      eventId = EventId.zero }

let private specialNode kind name =
    let id = NodeId.New()
    id,
    Node.Create(
        id,
        text = name,
        name = Filename.create name,
        kind = Special kind)

[<Fact>]
let ``NewSpecialNode rejects reserved system names case-insensitively`` () =
    let state = ModelBuilder.createState12 ()
    [ Workspace, "gambol.workspace"
      Directory, "GAMBOL.Directory"
      File, "GaMbOl.file" ]
    |> List.iter (fun (kind, name) ->
        let _, message =
            Op.apply (Op.NewSpecialNode(NodeId.New(), kind, name)) state
            |> expectInvalid
        Assert.Contains("reserved", message))
    Op.apply (Op.NewSpecialNode(NodeId.New(), File, ".gitignore")) state
    |> expectChanged
    |> ignore

[<Fact>]
let ``SetName rejects a reserved system name case-insensitively`` () =
    let fileId, file = specialNode File "notes.txt"
    let state = stateWithNodes [ file ]
    let _, message =
        Op.apply (Op.SetName(fileId, "notes.txt", "GAMBOL.Metadata")) state
        |> expectInvalid
    Assert.Contains("reserved", message)

[<Fact>]
let ``NewSpecialNode rejects exact Directory File basename case-insensitively`` () =
    let state = ModelBuilder.createState12 ()
    [ File, ".amb"; Directory, ".AMB"; Workspace, ".Amb" ]
    |> List.iter (fun (kind, name) ->
        Op.apply (Op.NewSpecialNode(NodeId.New(), kind, name)) state
        |> expectInvalid
        |> ignore)

[<Fact>]
let ``SetName rejects rename to exact Directory File basename`` () =
    let fileId, file = specialNode File "notes.txt"
    let state = stateWithNodes [ file ]
    Op.apply (Op.SetName(fileId, "notes.txt", ".amb")) state
    |> expectInvalid
    |> ignore

[<Fact>]
let ``Replace rejects Special path under reserved ancestor but allows Normal child`` () =
    let directoryId, directory = specialNode Directory "Gambol.cache"
    let fileId, file = specialNode File "notes.txt"
    let normalId = NodeId.New()
    let normal = Node.Create(normalId, text = "ordinary")
    let state = stateWithNodes [ directory; file; normal ]
    let owner = ChildNode.owner
    let _, message =
        Op.apply (Op.Replace(directoryId, [], [ owner fileId ])) state
        |> expectInvalid
    Assert.Contains("reserved", message)
    Op.apply (Op.Replace(directoryId, [], [ owner normalId ])) state
    |> expectChanged
    |> ignore

[<Fact>]
let ``Apply change that updates f g h text`` () =
    let state0 = ModelBuilder.createState12 ()
    let nodeF = findNodeByText "f" state0
    let nodeG = findNodeByText "g" state0
    let nodeH = findNodeByText "h" state0

    let ops =
        [ Op.SetText(nodeF.id, nodeF.text, "newf")
          Op.SetText(nodeG.id, nodeG.text, "newg")
          Op.SetText(nodeH.id, nodeH.text, "newh") ]

    let state1 = ChangeValidation.applyOps ops state0 |> expectChanged

    let nodeF' = state1.graph.nodes |> Map.find nodeF.id
    let nodeG' = state1.graph.nodes |> Map.find nodeG.id
    let nodeH' = state1.graph.nodes |> Map.find nodeH.id

    Assert.Equal("newf", nodeF'.text)
    Assert.Equal("newg", nodeG'.text)
    Assert.Equal("newh", nodeH'.text)

    let state2 = ChangeValidation.applyOps (Op.invertAll ops) state1 |> expectChanged

    let nodeF'' = state2.graph.nodes |> Map.find nodeF.id
    let nodeG'' = state2.graph.nodes |> Map.find nodeG.id
    let nodeH'' = state2.graph.nodes |> Map.find nodeH.id

    Assert.Equal(nodeF.text, nodeF''.text)
    Assert.Equal(nodeG.text, nodeG''.text)
    Assert.Equal(nodeH.text, nodeH''.text)

[<Fact>]
let ``Apply NewNode adds node to graph`` () =
    let state = ModelBuilder.createState12 ()
    let nodeId = NodeId.New()
    let op = Op.NewNode(nodeId, "hello")
    let state2 = Op.apply op state |> expectChanged
    Assert.True(Graph.contains nodeId state2.graph)
    let node = state2.graph.nodes |> Map.find nodeId
    Assert.Equal("hello", node.text)

[<Fact>]
let ``Apply NewNode with canonical root id is invalid`` () =
    let state = ModelBuilder.createState12 ()
    let op = Op.NewNode(Graph.rootId, "evil")
    let _, msg = Op.apply op state |> expectInvalid
    Assert.Contains("root", msg)

[<Fact>]
let ``Apply SetText updates node text`` () =
    let state = ModelBuilder.createState12 ()
    let nodeId = (Graph.children state.graph state.graph.root).[0].id
    let oldText = state.graph.nodes.[nodeId].text
    let op = Op.SetText(nodeId, oldText, oldText + "!")
    let state2 = Op.apply op state |> expectChanged
    let node = state2.graph.nodes |> Map.find nodeId
    Assert.Equal(oldText + "!", node.text)

[<Fact>]
let ``Apply SetUpdateTime stamps without requiring old match`` () =
    let state = ModelBuilder.createState12 ()
    let nodeId = (Graph.children state.graph state.graph.root).[0].id
    let stamp = DateTime(2026, 7, 22, 12, 0, 0, DateTimeKind.Utc)
    let op =
        Op.SetUpdateTime(nodeId, NodeUpdateTime.missing, stamp)
    let state2 = Op.apply op state |> expectChanged
    Assert.Equal(
        NodeUpdateTime.toDbPrecision stamp,
        state2.graph.nodes.[nodeId].updateTime)
    let undone = Op.undo op state2 |> expectChanged
    Assert.Equal(
        NodeUpdateTime.missing,
        undone.graph.nodes.[nodeId].updateTime)

[<Fact>]
let ``PersistStamp opsBetween emits SetUpdateTime for changed stamps`` () =
    let state = ModelBuilder.createState12 ()
    let nodeId = (Graph.children state.graph state.graph.root).[0].id
    let stamp = DateTime(2026, 7, 22, 15, 30, 0, DateTimeKind.Utc)
    let before = state.graph
    let oldTime = NodeUpdateTime.toDbPrecision before.nodes.[nodeId].updateTime
    let after =
        { before with
            nodes =
                Map.add
                    nodeId
                    (NodeUpdateTime.withStamp stamp before.nodes.[nodeId])
                    before.nodes }
    match PersistStamp.opsBetween before after with
    | [ Op.SetUpdateTime(id, oldT, newT) ] ->
        Assert.Equal(nodeId, id)
        Assert.Equal(oldTime, oldT)
        Assert.Equal(NodeUpdateTime.toDbPrecision stamp, newT)
    | other ->
        failwith $"expected one SetUpdateTime, got {other}"

[<Fact>]
let ``PersistStamp opsBetween ignores a persist-axis change`` () =
    let state = ModelBuilder.createState12 ()
    let nodeId = (Graph.children state.graph state.graph.root).[0].id
    let before = state.graph
    let after =
        { before with
            nodes =
                Map.add
                    nodeId
                    { before.nodes.[nodeId] with
                        documentState =
                            { before.nodes.[nodeId].documentState with
                                persistState = PersistState.Unpersisted } }
                    before.nodes }
    Assert.Equal(PersistState.Persisted, before.nodes.[nodeId].documentState.persistState)
    Assert.Equal(PersistState.Unpersisted, after.nodes.[nodeId].documentState.persistState)
    Assert.Empty(PersistStamp.opsBetween before after)

[<Fact>]
let ``Apply SetText on canonical root is invalid`` () =
    let state = ModelBuilder.createState12 ()
    let op = Op.SetText(Graph.rootId, "ROOT", "x")
    let _, msg = Op.apply op state |> expectInvalid
    Assert.Contains("root", msg)

[<Fact>]
let ``Apply Replace updates parent children`` () =
    let state = ModelBuilder.createState12 ()
    let parentId = state.graph.root
    let originalChildren = Graph.children state.graph parentId
    let oldChild0 = originalChildren |> List.head
    let newNode = ChildNode.New()
    let state1 = Op.apply (Op.NewNode(newNode.id, "new")) state |> expectChanged
    let op =
        ChildListWire.replace
            parentId
            originalChildren
            (newNode :: List.tail originalChildren)
    let state2 = Op.apply op state1 |> expectChanged
    let updatedParent = state2.graph.nodes |> Map.find parentId
    Assert.Equal(newNode.id, (Graph.children state2.graph parentId).[0].id)

[<Fact>]
let ``Invalid move change does not modify graph`` () =
    let state0 = ModelBuilder.createState12 ()
    let parentId = state0.graph.root
    let originalChildren = Graph.children state0.graph parentId
    let first = originalChildren.[0]
    let second = originalChildren.[1]

    // Simulate a move as remove+insert, but make the remove invalid
    // by supplying a mismatched full-list anchor.
    let wrongAnchor = second :: List.tail originalChildren
    let invalidRemove = Op.Replace(parentId, wrongAnchor, List.filter ((<>) second) wrongAnchor)
    let insertAtEnd =
        ChildListWire.insertAt parentId originalChildren originalChildren.Length [ first ]
    let moveOps = [ invalidRemove; insertAtEnd ]

    let stateAfter, _ = ChangeValidation.applyOps moveOps state0 |> expectInvalid
    let parentAfter = stateAfter.graph.nodes |> Map.find parentId
    Assert.Equal<ChildNode list>(originalChildren, Graph.children stateAfter.graph parentId)

[<Fact>]
let ``Move with correct old span is rejected when target is owned-descendant`` () =
    let state0 = ModelBuilder.createState12 ()
    let rootId = state0.graph.root
    let childA = (Graph.children state0.graph rootId).[0]
    let childB = (Graph.children state0.graph childA.id).[0]
    let originalRootChildren = Graph.children state0.graph rootId
    let originalBChildren = Graph.children state0.graph childB.id

    // Valid move-shape (remove+insert) using the correct old span.
    // Illegal by ownership semantics: moving A under its owned descendant B.
    let removeAFromRoot =
        Op.Replace(rootId, originalRootChildren, List.filter (fun c -> c.id <> childA.id) originalRootChildren)
    let insertAUnderB =
        ChildListWire.insertAt childB.id originalBChildren originalBChildren.Length [ childA ]
    let moveOps = [ removeAFromRoot; insertAUnderB ]

    let stateAfter, _ = ChangeValidation.applyOps moveOps state0 |> expectInvalid
    let rootAfter = stateAfter.graph.nodes |> Map.find rootId
    let bAfter = stateAfter.graph.nodes |> Map.find childB.id

    Assert.Equal<ChildNode list>(
        originalRootChildren, Graph.children stateAfter.graph rootId)
    Assert.Equal<ChildNode list>(
        originalBChildren, Graph.children stateAfter.graph childB.id)

let private unparsedFileState () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let childId = NodeId.New()
    let otherId = NodeId.New()
    let holderId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "file.txt",
            name = Filename.create "file.txt",
            kind = Special File,
            documentState = Unparsed)
    let child = Node.Create(childId, text = "body", owner = fileId)
    let other =
        Node.Create(
            otherId,
            text = "other.txt",
            name = Filename.create "other.txt",
            kind = Special File)
    let holder = Node.Create(holderId, text = "holder")
    let additions =
        [ ChildNode.owner fileId
          ChildNode.owner otherId
          ChildNode.owner holderId ]
    let graph =
        graph0
        |> addDetachedMany [ file; child; other; holder ]
        |> setChildren fileId [ ChildNode.owner childId ]
        |> setChildren holderId [ ChildNode.reference fileId ]
        |> appendKids Graph.rootId additions
    { graph = graph; eventId = EventId.zero },
    fileId,
    childId,
    otherId,
    holderId

let private unparsedError = "operation cannot modify an unparsed document; parse it first"

let private assertInvalidMessage state op expected =
    let unchanged, error = Op.apply op state |> expectInvalid
    Assert.Equal(expected, error)
    Assert.Equal(state.graph, unchanged.graph)

let private assertUnparsedInvalid state op =
    assertInvalidMessage state op unparsedError

let private withDocumentState nodeId newState state =
    match GraphMutate.setDocumentState nodeId newState state.graph with
    | Ok graph -> { state with graph = graph }
    | Error message -> failwith message

[<Fact>]
let ``SetUpdateTime on unparsed file root succeeds`` () =
    let state, fileId, _, _, _ = unparsedFileState ()
    let oldStamp = state.graph.nodes.[fileId].updateTime
    let newStamp =
        System.DateTime(2026, 1, 2, 0, 0, 0, System.DateTimeKind.Utc)
    let changed =
        Op.apply (Op.SetUpdateTime(fileId, oldStamp, newStamp)) state
        |> expectChanged
    Assert.Equal(NodeUpdateTime.toDbPrecision newStamp, changed.graph.nodes.[fileId].updateTime)
    Assert.Equal(Unparsed, changed.graph.nodes.[fileId].documentState.AsEnum)

[<Fact>]
let ``undo of SetText inside an Unparsed File restores the text`` () =
    let state, fileId, _, _, _ = unparsedFileState ()
    let current = withDocumentState fileId Current state
    let op = Op.SetText(fileId, "file.txt", "changed")
    let edited = Op.apply op current |> expectChanged
    let blocked = withDocumentState fileId Unparsed edited
    let undone = Op.undo op blocked |> expectChanged
    Assert.Equal("file.txt", undone.graph.nodes.[fileId].text)
    Assert.Equal(Unparsed, undone.graph.nodes.[fileId].documentState.AsEnum)
    let pulling = withDocumentState fileId PullingFile edited
    let undonePulling = Op.undo op pulling |> expectChanged
    Assert.Equal("file.txt", undonePulling.graph.nodes.[fileId].text)
    Assert.Equal(
        PullingFile,
        undonePulling.graph.nodes.[fileId].documentState.AsEnum)

[<Fact>]
let ``applyLocalUndo inside an Unparsed File restores the text`` () =
    let state, fileId, _, _, _ = unparsedFileState ()
    let history =
        ClientHistory.clear ()
        |> ClientHistory.record (
            ClientHistory.mintChange
                "Edit"
                [ Op.SetText(fileId, "before", "file.txt") ])
    let client = ClientSyncState.create state.graph EventId.zero history
    match SyncLogic.applyLocalUndo (Guid.NewGuid()) client with
    | Some (Ok (next, _)) ->
        let node = next.graph.nodes.[fileId]
        Assert.Equal("before", node.text)
        Assert.Equal(Unparsed, node.documentState.AsEnum)
        Assert.Equal(ParseState.Unparsed, node.documentState.parseState)
        Assert.False(node.documentState.pullingFile)
    | other -> failwith $"expected Undo, got {other}"

let private parseAxes (node: Node) =
    let document = node.documentState
    document.parseState, document.pullingFile, Node.documentStateEnum node

let private snapshotAxes (graph: Graph) =
    graph.nodes |> Map.map (fun _ node -> parseAxes node)

let private assertAxesHeld
    (before: Map<NodeId, ParseState * bool * DocumentStateEnum>)
    (after: Graph) =
    after.nodes
    |> Map.iter (fun id node ->
        match Map.tryFind id before with
        | None -> failwith "undo added a node"
        | Some expected -> Assert.Equal(expected, parseAxes node))

let private opCaseName (op: Op) =
    let case, _ = FSharpValue.GetUnionFields(op, typeof<Op>)
    case.Name

type private UndoCase =
    { op: Op
      state: GraphAtEvent
      fileId: NodeId
      otherId: NodeId }

let private currentFilePair () =
    let state, fileId, childId, otherId, _ = unparsedFileState ()
    withDocumentState fileId Current state, fileId, childId, otherId

let private undoCases () =
    let state, fileId, childId, otherId = currentFilePair ()
    let child = state.graph.nodes.[childId]
    let file = state.graph.nodes.[fileId]
    let created = NodeId.New()
    let specialId = NodeId.New()
    let attached = NodeId.New()
    let withAttached =
        Op.apply (Op.NewNode(attached, "attached")) state |> expectChanged
    let oldChildren = Graph.children withAttached.graph fileId
    let added = ChildNode.owner attached
    let stamp = DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)
    let fileName =
        match Filename.tryValue file.name with
        | Some name -> name
        | None -> failwith "file has no name"
    let case op caseState =
        { op = op
          state = caseState
          fileId = fileId
          otherId = otherId }
    [ case (Op.NewNode(created, "created")) state
      case (Op.SetText(childId, child.text, child.text + "!")) state
      case
          (Op.SetClasses(childId, child.cssClasses, CssClass.ofList [ "note" ]))
          state
      case (Op.Replace(fileId, oldChildren, added :: oldChildren)) withAttached
      case (Op.NewSpecialNode(specialId, File, "extra.txt")) state
      case (Op.SetName(fileId, fileName, "renamed.txt")) state
      case (Op.SetUpdateTime(fileId, file.updateTime, stamp)) state ]

let private runUndoCase (case: UndoCase) =
    try
        let applied = Op.apply case.op case.state |> expectChanged
        let unparsed = withDocumentState case.fileId Unparsed applied
        let marked = withDocumentState case.otherId PullingFile unparsed
        let before = snapshotAxes marked.graph
        let undone = Op.undo case.op marked |> expectChanged
        assertAxesHeld before undone.graph
    with ex ->
        failwith $"{opCaseName case.op}: {ex.Message}"

[<Fact>]
let ``Op.undo of each Op kind on a Current graph leaves parse state`` () =
    let cases = undoCases ()
    let actual = cases |> List.map (fun case -> opCaseName case.op) |> List.sort
    let declared =
        FSharpType.GetUnionCases(typeof<Op>)
        |> Array.map (fun case -> case.Name)
        |> Array.toList
        |> List.sort
    Assert.Equal<string list>(declared, actual)
    cases |> List.iter runUndoCase

[<Fact>]
let ``edit or rename of unparsed file root is rejected`` () =
    let state, fileId, _, _, _ = unparsedFileState ()
    assertUnparsedInvalid state (Op.SetText(fileId, "file.txt", "changed"))
    assertUnparsedInvalid state (Op.SetName(fileId, "file.txt", "renamed.txt"))

[<Fact>]
let ``edit or rename of unparsed file descendant is rejected`` () =
    let state, _, childId, _, _ = unparsedFileState ()
    assertUnparsedInvalid state (Op.SetText(childId, "body", "changed"))
    assertUnparsedInvalid state (Op.SetName(childId, "", "renamed"))

[<Fact>]
let ``edit of no-server-file document is rejected`` () =
    let state, fileId, _, _, _ = unparsedFileState ()
    let absent = withDocumentState fileId PullingFile state
    assertUnparsedInvalid
        absent
        (Op.SetText(fileId, "file.txt", "changed"))

[<Fact>]
let ``structural relocate of unparsed file to start among siblings succeeds`` () =
    let state, fileId, _, _, _ = unparsedFileState ()
    let oldChildren = Graph.children state.graph Graph.rootId
    let index = oldChildren |> List.findIndex (fun child -> child.id = fileId)
    let occurrence = oldChildren.[index]
    let without =
        oldChildren
        |> List.indexed
        |> List.filter (fun (i, _) -> i <> index)
        |> List.map snd
    let newChildren = occurrence :: without
    let changed =
        Op.apply (Op.Replace(Graph.rootId, oldChildren, newChildren)) state
        |> expectChanged
    Assert.Equal(fileId, (Graph.children changed.graph Graph.rootId).Head.id)
    Assert.Equal(Unparsed, changed.graph.nodes.[fileId].documentState.AsEnum)

[<Fact>]
let ``operation in unrelated current document remains valid`` () =
    let state, _, _, otherId, _ = unparsedFileState ()
    let changed =
        Op.apply (Op.SetText(otherId, "other.txt", "changed")) state
        |> expectChanged
    Assert.Equal("changed", changed.graph.nodes.[otherId].text)

[<Fact>]
let ``ref occurrence is governed by occurrence document not target document`` () =
    let state, fileId, _, _, holderId = unparsedFileState ()
    let oldRef = (Graph.children state.graph holderId).Head
    let replacementId = NodeId.New()
    let withReplacement =
        Op.apply (Op.NewNode(replacementId, "replacement")) state
        |> expectChanged
    let replacement = ChildNode.owner replacementId
    let changed =
        Op.apply (Op.Replace(holderId, [ oldRef ], [ replacement ])) withReplacement
        |> expectChanged
    Assert.Equal(replacementId, (Graph.children changed.graph holderId).Head.id)
    assertUnparsedInvalid state (Op.SetText(fileId, "file.txt", "changed"))

[<Fact>]
let ``nested file parse under current directory replaces file tree`` () =
    let graph0 = Graph.create ()
    let workspaceId, workspaceOps =
        FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        workspaceOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged)
            { graph = graph0; eventId = EventId.zero }
    let directoryId, directoryOps =
        FileNodeOps.planCreateOwnedDirectory state0.graph workspaceId "docs"
    let state1 =
        directoryOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged) state0
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile state1.graph directoryId "note.txt"
    let state2 =
        fileOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged) state1
    let directoryCurrent =
        withDocumentState directoryId Current state2
    let ready = withDocumentState fileId Current directoryCurrent
    let parsedId = NodeId.New()
    let attach = ChildNode.owner parsedId
    let parseOps =
        [ Op.NewNode(parsedId, "parsed")
          Op.Replace(fileId, [], [ attach ]) ]
    let parsed = ChangeValidation.applyOps parseOps ready |> expectChanged
    Assert.Equal(parsedId, (Graph.children parsed.graph fileId).Head.id)

[<Fact>]
let ``nested file parse still allowed when enclosing directory is unparsed`` () =
    let graph0 = Graph.create ()
    let workspaceId, workspaceOps =
        FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        workspaceOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged)
            { graph = graph0; eventId = EventId.zero }
    let directoryId, directoryOps =
        FileNodeOps.planCreateOwnedDirectory state0.graph workspaceId "docs"
    let state1 =
        directoryOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged) state0
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile state1.graph directoryId "note.txt"
    let state2 =
        fileOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged) state1
    // Create leaves Directory and File Unparsed.
    let bothUnparsed = state2
    let parsedId = NodeId.New()
    let attach = ChildNode.owner parsedId
    let ready = withDocumentState fileId Current bothUnparsed
    let parseOps =
        [ Op.NewNode(parsedId, "parsed")
          Op.Replace(fileId, [], [ attach ]) ]
    let parsed = ChangeValidation.applyOps parseOps ready |> expectChanged
    Assert.Equal(parsedId, (Graph.children parsed.graph fileId).Head.id)

[<Fact>]
let ``unparsed invariant also applies to directory and workspace documents`` () =
    let graph0 = Graph.create ()
    let workspaceId, workspaceOps =
        FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        workspaceOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged)
            { graph = graph0; eventId = EventId.zero }
    let directoryId, directoryOps =
        FileNodeOps.planCreateOwnedDirectory state0.graph workspaceId "docs"
    let created =
        directoryOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged) state0
    let state1 =
        created
        |> withDocumentState workspaceId Unparsed
        |> withDocumentState directoryId Unparsed
    assertInvalidMessage
        state1
        (Op.SetName(directoryId, "docs", "renamed"))
        "the owning directory docs is unparsed; parse it first"
    let directoryCurrent =
        withDocumentState directoryId Current state1
    assertInvalidMessage
        directoryCurrent
        (Op.SetName(directoryId, "docs", "renamed"))
        "the owning workspace home is unparsed; parse it first"

let private graphWithDistantFileUnderFileViolation () =
    let graph0 = Graph.create ()
    let fileAId, fileA = specialNode File "outer.txt"
    let fileBId, fileB = specialNode File "inner.txt"
    let owner = ChildNode.owner
    let graph =
        graph0
        |> addDetachedMany [ fileA; fileB ]
        |> setChildren fileAId [ owner fileBId ]
        |> appendKids Graph.rootId [ owner fileAId ]
    graph, fileAId, fileBId

[<Fact>]
let ``SetClasses via applyChange succeeds despite distant ownership violation`` () =
    let graph, fileAId, fileBId = graphWithDistantFileUnderFileViolation ()
    match ChangeValidation.validateOwnership graph with
    | Ok () -> failwith "expected global ownership validation to fail"
    | Error _ -> ()
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> failwith "expected located ownership validation to fail"
    | Error (msg, nodeId) ->
        Assert.Contains("File and Directory", msg)
        Assert.Equal(fileBId, nodeId)
    let state =
        { graph = graph; eventId = EventId.zero }
    let fileB = state.graph.nodes.[fileBId]
    let ops =
        [ Op.SetClasses(fileBId, fileB.cssClasses, CssClass.ofList [ "edited" ]) ]
    let result = ChangeValidation.applyOps ops state |> expectChanged
    Assert.Equal(CssClass.ofList [ "edited" ], result.graph.nodes.[fileBId].cssClasses)
    Assert.Equal(fileAId, result.graph.nodes.[fileAId].id)

[<Fact>]
let ``validateOwnershipLocated Ok when Ref owner defaults to ROOT`` () =
    // Selective-load shape: Ref under Loaded parent, real Owner Unloaded, but
    // Node.owner was defaulted/rewritten to ROOT (Guid.Empty) — incomplete, not proven.
    let graph0 = Graph.create ()
    let childId = NodeId.New()
    let child = Node.Create(childId, text = "orphan-ref")
    let graph =
        Graph.addDetachedNode child graph0
        |> appendKids Graph.rootId [ ChildNode.reference childId ]
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> ()
    | Error (msg, _) -> Assert.True(false, $"expected Ok, got Error: {msg}")

[<Fact>]
let ``validateOwnershipLocated Ok when Ref owner parent is Unloaded`` () =
    let graph0 = Graph.create ()
    let owner = ChildNode.owner
    let refOf = ChildNode.reference
    let ownerParentId = NodeId.New()
    let loadedParentId = NodeId.New()
    let headerId = NodeId.New()
    let ownerParent =
        Node.Create(ownerParentId, text = "owner-unloaded", owner = Graph.rootId)
    let loadedParent =
        Node.Create(loadedParentId, text = "loaded-parent", owner = Graph.rootId)
    let header =
        Node.Create(headerId, text = "ref-header", owner = ownerParentId)
    let graph =
        graph0
        |> addDetachedMany [ ownerParent; loadedParent; header ]
        |> unload ownerParentId
        |> unload headerId
        |> setChildren loadedParentId [ refOf headerId ]
        |> appendKids Graph.rootId [ owner ownerParentId; owner loadedParentId ]
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> ()
    | Error (msg, _) -> Assert.True(false, $"expected Ok, got Error: {msg}")

[<Fact>]
let ``validateOwnershipLocated Ok when Ref owner defaulted to ROOT with Unloaded real owner`` () =
    let graph0 = Graph.create ()
    let owner = ChildNode.owner
    let refOf = ChildNode.reference
    let ownerParentId = NodeId.New()
    let loadedParentId = NodeId.New()
    let headerId = NodeId.New()
    let ownerParent =
        Node.Create(ownerParentId, text = "owner-unloaded", owner = Graph.rootId)
    let loadedParent =
        Node.Create(loadedParentId, text = "loaded-parent", owner = Graph.rootId)
    // Claim defaulted to ROOT despite Unloaded real owner existing (appendChildren path).
    let header =
        Node.Create(headerId, text = "LAPS-log", owner = Graph.rootId)
    let graph =
        graph0
        |> addDetachedMany [ ownerParent; loadedParent; header ]
        |> unload ownerParentId
        |> unload headerId
        |> setChildren loadedParentId [ refOf headerId ]
        |> appendKids Graph.rootId [ owner ownerParentId; owner loadedParentId ]
    Assert.Equal(Graph.rootId, graph.nodes.[headerId].owner)
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> ()
    | Error (msg, _) -> Assert.True(false, $"expected Ok, got Error: {msg}")

[<Fact>]
let ``validateOwnershipLocated Error when Ref owner parent is Loaded without Owner`` () =
    let graph0 = Graph.create ()
    let owner = ChildNode.owner
    let refOf = ChildNode.reference
    let claimedOwnerId = NodeId.New()
    let loadedParentId = NodeId.New()
    let headerId = NodeId.New()
    let claimedOwner =
        Node.Create(claimedOwnerId, text = "claimed-owner", owner = Graph.rootId)
    let loadedParent =
        Node.Create(loadedParentId, text = "loaded-parent", owner = Graph.rootId)
    let header =
        Node.Create(headerId, text = "orphan-ref-header", owner = claimedOwnerId)
    let nodes =
        graph0.nodes
        |> Map.add claimedOwnerId claimedOwner
        |> Map.add loadedParentId loadedParent
        |> Map.add headerId header
    let childMap =
        graph0.childMap
        |> Map.add claimedOwnerId []
        |> Map.add loadedParentId [ refOf headerId ]
        |> Map.add headerId []
        |> Map.add
            Graph.rootId
            (Graph.children graph0 Graph.rootId
             @ [ owner claimedOwnerId; owner loadedParentId ])
    let graph = Graph.fromNodes graph0.root nodes childMap
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> Assert.True(false, "expected Error")
    | Error (msg, nodeId) ->
        Assert.Contains("missing owner", msg)
        Assert.Equal(headerId, nodeId)

[<Fact>]
let ``validateOwnershipLocated reports multiple owner occurrences with ids`` () =
    let graph0 = Graph.create ()
    let childId = NodeId.New()
    let parentAId = NodeId.New()
    let parentBId = NodeId.New()
    let owner = ChildNode.owner
    let child = Node.Create(childId, text = "child")
    let parentA = Node.Create(parentAId, text = "a")
    let parentB = Node.Create(parentBId, text = "b")
    let graph =
        graph0
        |> addDetachedMany [ parentA; parentB; child ]
        |> setChildren parentAId [ owner childId ]
        |> setChildren parentBId [ owner childId ]
        |> appendKids Graph.rootId [ owner parentAId; owner parentBId ]
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> Assert.True(false, "expected Error")
    | Error (msg, nodeId) ->
        Assert.Contains("expected exactly one owner occurrence", msg)
        Assert.Contains("text='child'", msg)
        Assert.Contains($"id={NodeId.GuidTail8 childId.Value}", msg)
        Assert.Contains(NodeId.GuidTail8 parentAId.Value, msg)
        Assert.Contains(NodeId.GuidTail8 parentBId.Value, msg)
        Assert.Equal(childId, nodeId)

[<Fact>]
let ``validateOwnershipLocated reports owner chain that does not reach root`` () =
    let graph0 = Graph.create ()
    let aId = NodeId.New()
    let bId = NodeId.New()
    let owner = ChildNode.owner
    let a = Node.Create(aId, text = "a")
    let b = Node.Create(bId, text = "b")
    let graph =
        graph0
        |> addDetachedMany [ a; b ]
        |> setChildren aId [ owner bId ]
        |> setChildren bId [ owner aId ]
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> Assert.True(false, "expected Error")
    | Error (msg, nodeId) ->
        Assert.Contains("owner chain does not reach root", msg)
        Assert.True(
            msg.Contains("text='a'") || msg.Contains("text='b'"),
            $"expected located node text in msg: {msg}")
        Assert.Contains($"id={NodeId.GuidTail8 nodeId.Value}", msg)
        Assert.Contains(NodeId.GuidTail8 aId.Value, msg)
        Assert.Contains(NodeId.GuidTail8 bId.Value, msg)
        Assert.True(nodeId = aId || nodeId = bId)

[<Fact>]
let ``validateOwnershipLocated reports duplicate artifact name`` () =
    let graph0 = Graph.create ()
    let d1Id, d1 = specialNode Directory "dup"
    let d2Id, d2 = specialNode Directory "dup"
    let owner = ChildNode.owner
    let graph =
        graph0
        |> addDetachedMany [ d1; d2 ]
        |> appendKids Graph.rootId [ owner d1Id; owner d2Id ]
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> Assert.True(false, "expected Error")
    | Error (msg, nodeId) ->
        Assert.Contains("duplicate name", msg)
        Assert.Contains("dup", msg)
        Assert.True(nodeId = d1Id || nodeId = d2Id)

[<Fact>]
let ``local shape op succeeds despite distant ownership violation`` () =
    let graph, _, _ = graphWithDistantFileUnderFileViolation ()
    let state =
        { graph = graph; eventId = EventId.zero }
    let newId = NodeId.New()
    let ops =
        [ Op.NewNode(newId, "sibling")
          ChildListWire.append
              Graph.rootId
              (Graph.children state.graph Graph.rootId)
              [ ChildNode.owner newId ] ]
    ChangeValidation.applyOps ops state |> expectChanged |> ignore

[<Fact>]
let ``childOwnership follows edge.ref even when Node.owner matches parent`` () =
    let state0 = ModelBuilder.createState12 ()
    let parentId = state0.graph.root
    let owned = (Graph.children state0.graph parentId).Head
    Assert.Equal(Ownership.Owner, owned.ref)
    Assert.Equal(parentId, state0.graph.nodes.[owned.id].owner)
    let asRef = ChildNode.reference owned.id
    Assert.Equal(Ownership.Ref, Node.childOwnership state0.graph parentId asRef)

[<Fact>]
let ``applyChange accepts same-parent Owner then Ref (Duplicate link)`` () =
    let state0 = ModelBuilder.createState12 ()
    let parentKids = Graph.children state0.graph state0.graph.root
    let ownedChild = parentKids.Head
    let insertAt = parentKids.Length
    let ops =
        [ ChildListWire.insertAt
              state0.graph.root
              parentKids
              insertAt
              [ ChildNode.reference ownedChild.id ] ]
    let state1 = ChangeValidation.applyOps ops state0 |> expectChanged
    let kids = Graph.children state1.graph state0.graph.root
    Assert.Equal(insertAt + 1, kids.Length)
    Assert.Equal(ChildNode.reference ownedChild.id, kids.[insertAt])
    Assert.Equal(Ownership.Ref, Node.childOwnership state1.graph state0.graph.root kids.[insertAt])

/// Live Duplicate inserts at selection endd (often mid-list) → fromNodes, not appendChildren.
[<Fact>]
let ``applyChange accepts mid-list same-parent Ref (Duplicate link)`` () =
    let state0 = ModelBuilder.createState12 ()
    let parentId = state0.graph.root
    let kids0 = Graph.children state0.graph parentId
    Assert.True(kids0.Length >= 2, "need a mid-list insert slot")
    let ownedChild = kids0.Head
    let insertAt = 1
    let ops =
        [ ChildListWire.insertAt parentId kids0 insertAt [ ChildNode.reference ownedChild.id ] ]
    let state1 = ChangeValidation.applyOps ops state0 |> expectChanged
    let kids = Graph.children state1.graph parentId
    Assert.Equal(kids0.Length + 1, kids.Length)
    Assert.Equal(ChildNode.reference ownedChild.id, kids.[insertAt])
    Assert.Equal(Ownership.Ref, Node.childOwnership state1.graph parentId kids.[insertAt])

/// Replace parent is always in Op.involvedNodeIds historically; ownership scope must not
/// re-validate the parent's own dual-Owner merely because a Ref was inserted under it.
let private graphWithDualOwnedParentAndChild () =
    let graph0 = Graph.create ()
    let parentId = NodeId.New()
    let altParentId = NodeId.New()
    let childId = NodeId.New()
    let owner = ChildNode.owner
    let parent = Node.Create(parentId, text = "parent")
    let altParent = Node.Create(altParentId, text = "alt")
    let child = Node.Create(childId, text = "child")
    let graph =
        graph0
        |> addDetachedMany [ parent; altParent; child ]
        |> setChildren parentId [ owner childId ]
        // Second Owner edge to parent (pre-existing graph dirt).
        |> setChildren altParentId [ owner parentId ]
        |> appendKids Graph.rootId [ owner parentId; owner altParentId ]
    graph, parentId, childId

[<Fact>]
let ``Duplicate Ref succeeds despite dual-Owned Replace parent`` () =
    let graph, parentId, childId = graphWithDualOwnedParentAndChild ()
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> failwith "expected dual-Owner parent seed"
    | Error (msg, _) -> Assert.Contains("expected exactly one owner occurrence", msg)
    let state =
        { graph = graph; eventId = EventId.zero }
    let insertAt = (Graph.children state.graph parentId).Length
    let ops =
        [ ChildListWire.insertAt
              parentId
              (Graph.children state.graph parentId)
              insertAt
              [ ChildNode.reference childId ] ]
    let state1 = ChangeValidation.applyOps ops state |> expectChanged
    let kids = Graph.children state1.graph parentId
    Assert.Equal(ChildNode.reference childId, kids.[insertAt])

[<Fact>]
let ``Duplicate Ref succeeds despite distant dual-Owner`` () =
    let graph0 = Graph.create ()
    let parentId = NodeId.New()
    let childId = NodeId.New()
    let u1 = NodeId.New()
    let u2 = NodeId.New()
    let victim = NodeId.New()
    let owner = ChildNode.owner
    let parent = Node.Create(parentId, text = "parent")
    let child = Node.Create(childId, text = "child")
    let graph =
        graph0
        |> addDetachedMany
            [ parent
              child
              Node.Create(u1, text = "u1")
              Node.Create(u2, text = "u2")
              Node.Create(victim, text = "victim") ]
        |> setChildren parentId [ owner childId ]
        |> setChildren u1 [ owner victim ]
        |> setChildren u2 [ owner victim ]
        |> appendKids Graph.rootId [ owner parentId; owner u1; owner u2 ]
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> failwith "expected distant dual-Owner seed"
    | Error _ -> ()
    let state =
        { graph = graph; eventId = EventId.zero }
    let insertAt = (Graph.children state.graph parentId).Length
    let ops =
        [ ChildListWire.insertAt
              parentId
              (Graph.children state.graph parentId)
              insertAt
              [ ChildNode.reference childId ] ]
    ChangeValidation.applyOps ops state |> expectChanged |> ignore

[<Fact>]
let ``applyChange rejects Replace that introduces a second Owner edge`` () =
    let state0 = ModelBuilder.createState12 ()
    let rootKids = Graph.children state0.graph state0.graph.root
    let parentA = rootKids.[0].id
    let parentB = rootKids.[1].id
    let ownedUnderA = (Graph.children state0.graph parentA).Head.id
    let insertAt = (Graph.children state0.graph parentB).Length
    let ops =
        [ ChildListWire.insertAt
              parentB
              (Graph.children state0.graph parentB)
              insertAt
              [ ChildNode.owner ownedUnderA ] ]
    let _, msg = ChangeValidation.applyOps ops state0 |> expectInvalid
    Assert.Contains("expected exactly one owner occurrence", msg)

let private requireReplaced (result: Result<Graph, string>) : Graph =
    match result with
    | Ok graph -> graph
    | Error msg -> failwith msg

/// Append one Owner edge. An empty old span at the end is the append path.
let private appendOwnerEdge (parentId: NodeId) (childId: NodeId) (graph: Graph) : Graph =
    let kids = Graph.children graph parentId
    Graph.replace parentId kids.Length [] [ ChildNode.owner childId ] graph
    |> requireReplaced

[<Fact>]
let ``ownerParentsByChild records an added Owner edge and validateOwnership rejects a second Owner and a missing Owner`` () =
    let parentId = NodeId.New()
    let childId = NodeId.New()
    let otherId = NodeId.New()
    let graph0 =
        Graph.create ()
        |> Graph.addDetachedNode (Node.Create(parentId, text = "parent"))
        |> Graph.addDetachedNode (Node.Create(childId, text = "child"))
        |> Graph.addDetachedNode (Node.Create(otherId, text = "other"))
    let graph1 =
        graph0
        |> appendOwnerEdge Graph.rootId parentId
        |> appendOwnerEdge parentId childId
    Assert.Equal(Some [ parentId ], Map.tryFind childId graph1.ownerParentsByChild)
    Assert.Equal(Some parentId, Map.tryFind childId graph1.ownerParentByChild)
    match ChangeValidation.validateOwnership graph1 with
    | Ok () -> ()
    | Error msg -> failwith msg

    let graph2 =
        graph1
        |> appendOwnerEdge Graph.rootId otherId
        |> appendOwnerEdge otherId childId
    let owners = graph2.ownerParentsByChild.[childId]
    Assert.Equal(2, owners.Length)
    Assert.Contains(parentId, owners)
    Assert.Contains(otherId, owners)
    match ChangeValidation.validateOwnershipLocated graph2 with
    | Ok () -> failwith "expected a second Owner edge"
    | Error (msg, nodeId) ->
        Assert.Contains("expected exactly one owner occurrence", msg)
        Assert.Equal(childId, nodeId)

    let dropped =
        Graph.replace parentId 0 [ ChildNode.owner childId ] [] graph1
        |> requireReplaced
    Assert.Equal(None, Map.tryFind childId dropped.ownerParentsByChild)

    let claimedOwnerId = NodeId.New()
    let loadedParentId = NodeId.New()
    let headerId = NodeId.New()
    let claimedOwner =
        Node.Create(claimedOwnerId, text = "claimed-owner", owner = Graph.rootId)
    let loadedParent =
        Node.Create(loadedParentId, text = "loaded-parent", owner = Graph.rootId)
    let header =
        Node.Create(headerId, text = "orphan-ref-header", owner = claimedOwnerId)
    let nodes =
        graph0.nodes
        |> Map.add claimedOwnerId claimedOwner
        |> Map.add loadedParentId loadedParent
        |> Map.add headerId header
    let childMap =
        graph0.childMap
        |> Map.add claimedOwnerId []
        |> Map.add loadedParentId [ ChildNode.reference headerId ]
        |> Map.add headerId []
        |> Map.add
            Graph.rootId
            (Graph.children graph0 Graph.rootId
             @ [ ChildNode.owner claimedOwnerId; ChildNode.owner loadedParentId ])
    let missing = Graph.fromNodes graph0.root nodes childMap
    Assert.Equal(None, Map.tryFind headerId missing.ownerParentsByChild)
    match ChangeValidation.validateOwnership missing with
    | Ok () -> failwith "expected a missing Owner"
    | Error msg -> Assert.Contains("missing owner", msg)

let private reachableStructure (graph: Graph) =
    let rec walk nodeId (visited, nodes) =
        if Set.contains nodeId visited then
            visited, nodes
        else
            let node = graph.nodes.[nodeId]
            let kids = Graph.children graph nodeId
            let shape =
                node.text, node.name, node.cssClasses, node.owner,
                node.kind, DocumentState.toLegacy node.documentState,
                Graph.childrenStatus graph nodeId, kids
            kids
            |> List.fold
                (fun state child -> walk child.id state)
                (Set.add nodeId visited, Map.add nodeId shape nodes)

    walk graph.root (Set.empty, Map.empty) |> snd

let private applyUndoRedo (ops: Op list) (state: GraphAtEvent) =
    let before = reachableStructure state.graph
    let changed = ChangeValidation.applyOps ops state |> expectChanged
    let after = reachableStructure changed.graph
    let undoOps = Op.invertAll ops
    let undone = ChangeValidation.applyOps undoOps changed |> expectChanged
    Assert.True((before = reachableStructure undone.graph))
    let redoOps = Op.invertAll undoOps
    let redone = ChangeValidation.applyOps redoOps undone |> expectChanged
    Assert.True((after = reachableStructure redone.graph))
    changed

[<Fact>]
let ``nested paste and NewSpecialNode Undo and Redo preserve reachable structure`` () =
    let state =
        { graph = Graph.create ()
          eventId = EventId.zero }
    let topIds, pasteOps =
        Paste.buildPasteOps [ "parent", 0; "child", 1; "leaf", 2; "sibling", 0 ]
    let workspaceId = NodeId.New()
    let ops =
        pasteOps
        @ [ ChildListWire.append
                state.graph.root
                (Graph.children state.graph state.graph.root)
                (ChildNode.owners topIds)
            Op.NewSpecialNode(workspaceId, Workspace, "undo-workspace")
            Op.Replace(
                Graph.workspacesId,
                [],
                [ ChildNode.owner workspaceId ]) ]
    let changed = applyUndoRedo ops state
    let parentId = topIds.Head
    let childId = (Graph.children changed.graph parentId).Head.id
    let child = changed.graph.nodes.[childId]
    Assert.Equal("child", child.text)
    Assert.Equal(
        "leaf",
        changed.graph.nodes.[(Graph.children changed.graph childId).Head.id].text)
    let workspace = changed.graph.nodes.[workspaceId]
    Assert.Equal(Special Workspace, workspace.kind)
    Assert.Equal(Filename.Ok "undo-workspace", workspace.name)
    Assert.Equal("undo-workspace", workspace.text)

[<Fact>]
let ``split-shaped Change Undo and Redo preserve sibling semantics`` () =
    let state = ModelBuilder.createState12 ()
    let parentId = state.graph.root
    let original = (Graph.children state.graph parentId).Head
    let splitId = NodeId.New()
    let parentChildren = Graph.children state.graph parentId
    let ops =
        [ Op.NewNode(splitId, "right")
          ChildListWire.insertAt parentId parentChildren 1 [ ChildNode.owner splitId ]
          Op.SetText(original.id, "a", "left") ]
    let changed = applyUndoRedo ops state
    Assert.Equal<NodeId list>(
        [ original.id; splitId ],
        Graph.children changed.graph parentId
        |> List.take 2
        |> List.map _.id)
    Assert.Equal("left", changed.graph.nodes.[original.id].text)
    Assert.Equal("right", changed.graph.nodes.[splitId].text)

let private homeDocsNote () =
    let graph0 = Graph.create ()
    let workspaceId, workspaceOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        workspaceOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged)
            { graph = graph0; eventId = EventId.zero }
    let directoryId, directoryOps =
        FileNodeOps.planCreateOwnedDirectory state0.graph workspaceId "docs"
    let state1 =
        directoryOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged) state0
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile state1.graph directoryId "note.txt"
    let state2 =
        fileOps
        |> List.fold (fun state op -> Op.apply op state |> expectChanged) state1
    state2, directoryId, fileId

let private addOwnedNormal (parentId: NodeId) (text: string) (state: GraphAtEvent) =
    let childId = NodeId.New()
    let created = Op.apply (Op.NewNode(childId, text)) state |> expectChanged
    let kids = Graph.children created.graph parentId
    let attached =
        Op.apply
            (Op.Replace(parentId, kids, kids @ [ ChildNode.owner childId ]))
            created
        |> expectChanged
    attached, childId

let private deleteFileOps (state: GraphAtEvent) (parentId: NodeId) (targetId: NodeId) =
    let index =
        Graph.children state.graph parentId
        |> List.findIndex (fun child -> child.id = targetId)
    let classified =
        ViewModelDeleteOps.classifyDeleteForChildSpan
            state.graph
            parentId
            index
            (index + 1)
    Assert.Equal(
        ViewModelDeleteOps.DeleteAction.MoveToTrash,
        classified.Head.action)
    ViewModelDeleteOps.planDeleteChildSpan state.graph classified

[<Fact>]
let ``delete of a File Node under an unparsed Directory Node is allowed when every owned child is an Artifact Node`` () =
    let baseState, directoryId, fileId = homeDocsNote ()
    let state = withDocumentState directoryId Unparsed baseState
    let ops = deleteFileOps state directoryId fileId
    match ResidentProjection.applyOps ops state with
    | ApplyResult.Changed next ->
        let underDirectory =
            Graph.children next.graph directoryId
            |> List.exists (fun child -> child.id = fileId)
        let underTrash =
            Graph.children next.graph Graph.trashId
            |> List.exists (fun child -> child.id = fileId)
        Assert.False(underDirectory)
        Assert.True(underTrash)
    | other -> failwith $"expected Changed, got {other}"

[<Fact>]
let ``delete of a File Node is refused when its unparsed Directory Node also owns a Normal Node`` () =
    // The refusing op is the child-list Replace on the Directory Node.
    // replaceIsBlocked: stub is false, and parentBlocked and touched are both true.
    let baseState, directoryId, fileId = homeDocsNote ()
    let withLine, _ = addOwnedNormal directoryId "line" baseState
    let state = withDocumentState directoryId Unparsed withLine
    let ops = deleteFileOps state directoryId fileId
    match ops with
    | Op.Replace(parentId, _, _) :: _ -> Assert.Equal(directoryId, parentId)
    | _ -> failwith "the first Delete op is a Replace on the Directory Node"
    let commandName = CommandEntry.displayName CommandEntry.Delete
    match ResidentProjection.applyOps ops state with
    | ApplyResult.Invalid(unchanged, msg) ->
        Assert.Equal(state.graph, unchanged.graph)
        let expected =
            "the owning directory docs is unparsed; parse it first"
        Assert.Equal(expected, msg)
        Assert.Equal(
            $"Delete: {expected}",
            CmdLastResult.toDisplay (CmdLastResult.Error(Some commandName, msg)))
    | other -> failwith $"expected Invalid, got {other}"
