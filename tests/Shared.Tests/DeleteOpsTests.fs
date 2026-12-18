module DeleteOpsTests

open Gambol.Shared
open Gambol.Shared.ViewModel
open GraphChildMapHelpers
open Xunit

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------

let private owned = ChildNode.owners

let private ref_ = ChildNode.reference

/// Build graph: root -> [a(owner), b(owner)]. Returns graph, a, b.
let private buildTwoSiblings () : Graph * NodeId * NodeId =
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a"; "b" ] g0
    let a = ids.[0]
    let b = ids.[1]
    let g2 =
        Graph.replace g1.root 0 [] (owned [ a; b ]) g1
        |> ModelBuilder.requireOk "root->[a,b]"
    g2, a, b

/// Build initial GraphAtEvent from graph.
let private stateOf (graph: Graph) : GraphAtEvent =
    { graph = graph; eventId = EventId.zero }

/// SiteNodeRange for root's children [start, endd).
let private rootRange (graph: Graph) (start: int) (endd: int) : SiteNodeRange =
    let siteMap, _ = buildSiteMap graph
    { parent = siteMap.entries.[siteMap.rootId]; start = start; endd = endd }

/// SiteNodeRange for TRASH's children [start, endd).
let private trashRange (graph: Graph) (start: int) (endd: int) : SiteNodeRange =
    let siteMap, _ = buildSiteMap graph
    let trashEntry =
        siteMap.entries
        |> Map.values
        |> Seq.find (fun e -> e.nodeId = Graph.trashId)
    { parent = trashEntry; start = start; endd = endd }

/// SiteNodeRange for Workspaces' children [start, endd).
let private workspacesRange (graph: Graph) (start: int) (endd: int) : SiteNodeRange =
    let siteMap, _ = buildSiteMap graph
    let workspacesEntry =
        siteMap.entries
        |> Map.values
        |> Seq.find (fun e -> e.nodeId = Graph.workspacesId)
    { parent = workspacesEntry; start = start; endd = endd }

// ---------------------------------------------------------------------------
// Multi-sibling MoveToTrash
// ---------------------------------------------------------------------------

[<Fact>]
let ``planDeleteOps multi-sibling: change applies and both nodes land under TRASH`` () =
    let graph, a, b = buildTwoSiblings ()
    let range = rootRange graph 0 2
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    Assert.Equal(2, classified.Length)
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    let result = SpecialNodeTestHelpers.applyChange change (stateOf graph)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        let trashChildren = Graph.children s.graph Graph.trashId
        let aUnderTrash = trashChildren |> List.exists (fun c -> c.id = a)
        let bUnderTrash = trashChildren |> List.exists (fun c -> c.id = b)
        Assert.True(aUnderTrash, "a should be under TRASH")
        Assert.True(bUnderTrash, "b should be under TRASH")
        let rootChildren = Graph.children s.graph s.graph.root
        Assert.False(rootChildren |> List.exists (fun c -> c.id = a), "a should not be under root")
        Assert.False(rootChildren |> List.exists (fun c -> c.id = b), "b should not be under root")

let private rootChildNodeIds (siteMap: SiteMap) : NodeId list =
    siteMap.entries.[siteMap.rootId].children
    |> List.map (fun inst -> siteMap.entries.[inst].nodeId)

[<Fact>]
let ``reconcileSiteMapFrom after planDeleteOps drops deleted children from parent SiteEntry`` () =
    let graph, a, b = buildTwoSiblings ()
    let siteMap, nextId = buildSiteMap graph
    let range =
        { parent = siteMap.entries.[siteMap.rootId]; start = 0; endd = 2 }
    Assert.Contains(a, rootChildNodeIds siteMap)
    Assert.Contains(b, rootChildNodeIds siteMap)
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    match SpecialNodeTestHelpers.applyChange change (stateOf graph) with
    | ApplyResult.Changed s ->
        Assert.Contains(a, rootChildNodeIds siteMap)
        Assert.Contains(b, rootChildNodeIds siteMap)
        let remapped, _ =
            reconcileSiteMapFrom s.graph s.graph.root siteMap nextId
        Assert.DoesNotContain(a, rootChildNodeIds remapped)
        Assert.DoesNotContain(b, rootChildNodeIds remapped)
        let rootKids = Graph.children s.graph s.graph.root
        Assert.False(rootKids |> List.exists (fun c -> c.id = a))
        Assert.False(rootKids |> List.exists (fun c -> c.id = b))
    | r -> Assert.True(false, $"expected Changed: {r}")

[<Fact>]
let ``reconcileSiteMapFrom after partial planDeleteOps keeps leftover children`` () =
    let graph, a, b = buildTwoSiblings ()
    let siteMap, nextId = buildSiteMap graph
    let range =
        { parent = siteMap.entries.[siteMap.rootId]; start = 0; endd = 1 }
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    match SpecialNodeTestHelpers.applyChange change (stateOf graph) with
    | ApplyResult.Changed s ->
        Assert.Contains(a, rootChildNodeIds siteMap)
        Assert.Contains(b, rootChildNodeIds siteMap)
        let remapped, _ =
            reconcileSiteMapFrom s.graph s.graph.root siteMap nextId
        Assert.DoesNotContain(a, rootChildNodeIds remapped)
        Assert.Contains(b, rootChildNodeIds remapped)
        let rootKids = Graph.children s.graph s.graph.root
        Assert.False(rootKids |> List.exists (fun c -> c.id = a))
        Assert.True(rootKids |> List.exists (fun c -> c.id = b))
    | r -> Assert.True(false, $"expected Changed: {r}")

[<Fact>]
let ``classifyDeleteForChildSpan plans delete without a SiteEntry`` () =
    let graph, a, b = buildTwoSiblings ()
    let classified =
        ViewModelDeleteOps.classifyDeleteForChildSpan graph graph.root 0 2
    Assert.Equal(2, classified.Length)
    let ops = ViewModelDeleteOps.planDeleteChildSpan graph classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    match SpecialNodeTestHelpers.applyChange change (stateOf graph) with
    | ApplyResult.Changed s ->
        let rootKids = Graph.children s.graph s.graph.root
        Assert.False(rootKids |> List.exists (fun c -> c.id = a))
        Assert.False(rootKids |> List.exists (fun c -> c.id = b))
    | r -> Assert.True(false, $"expected Changed: {r}")

[<Fact>]
let ``classifyDeleteForChildSpan is empty when parent Node is missing`` () =
    let graph, _, _ = buildTwoSiblings ()
    Assert.Empty(
        ViewModelDeleteOps.classifyDeleteForChildSpan graph (NodeId.New()) 0 2)

[<Fact>]
let ``classifyDeleteForChildSpan is empty when the span has no Children`` () =
    let graph, _, _ = buildTwoSiblings ()
    Assert.Empty(
        ViewModelDeleteOps.classifyDeleteForChildSpan graph graph.root 0 0)

[<Fact>]
let ``classifyDeleteForChildSpan moves a placeholder child with no Header to TRASH`` () =
    let id = NodeId.New()
    let node = Node.Create(id, text = "gone")
    let g0 = Graph.create ()
    let g1 = Graph.addDetachedNode node g0
    let g2 =
        Graph.replace g1.root 0 [] (owned [ id ]) g1
        |> ModelBuilder.requireOk "root->[placeholder]"
    let graph = absentUnloaded id g2
    Assert.False(graph.nodes.ContainsKey id)
    let classified =
        ViewModelDeleteOps.classifyDeleteForChildSpan graph graph.root 0 1
    Assert.Equal(ViewModelDeleteOps.DeleteAction.MoveToTrash, classified.[0].action)
    let ops = ViewModelDeleteOps.planDeleteChildSpan graph classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    match SpecialNodeTestHelpers.applyChange change (stateOf graph) with
    | ApplyResult.Changed s ->
        Assert.False(s.graph.nodes.ContainsKey id)
        let rootKids = Graph.children s.graph s.graph.root
        Assert.False(rootKids |> List.exists (fun c -> c.id = id))
        let trashKids = Graph.children s.graph Graph.trashId
        Assert.True(trashKids |> List.exists (fun c -> c.id = id))
    | r -> Assert.True(false, $"expected Changed: {r}")

// ---------------------------------------------------------------------------
// LocalDeleteWithPromotion
// ---------------------------------------------------------------------------

[<Fact>]
let ``planDeleteOps promotion: ref promoted to owner, original owner row removed`` () =
    // graph: root -> [a(owner), x(owner)], x -> [a(ref)]
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a"; "x" ] g0
    let a = ids.[0]
    let x = ids.[1]
    let g2 =
        Graph.replace g1.root 0 [] (owned [ a; x ]) g1
        |> ModelBuilder.requireOk "root->[a,x]"
    let g3 =
        Graph.replace x 0 [] [ ref_ a ] g2
        |> ModelBuilder.requireOk "x->[a(ref)]"
    // select only a under root (index 0)
    let range = rootRange g3 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection g3 range
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.LocalDeleteWithPromotion, classified.[0].action)
    let ops = ViewModelDeleteOps.planDeleteOps g3 range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    let result = SpecialNodeTestHelpers.applyChange change (stateOf g3)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        // a no longer under root
        let rootChildren = Graph.children s.graph s.graph.root
        Assert.False(rootChildren |> List.exists (fun c -> c.id = a), "a should not be under root")
        // x's a-child is now Owner
        let xChildren = Graph.children s.graph x
        let aInX = xChildren |> List.tryFind (fun c -> c.id = a)
        match aInX with
        | None -> Assert.True(false, "a should still exist under x")
        | Some c -> Assert.Equal(Ownership.Owner, c.ref)

// ---------------------------------------------------------------------------
// TRASH node in range → all-or-nothing cancel
// ---------------------------------------------------------------------------

[<Fact>]
let ``classifyDeleteForSelection returns empty when TRASH is in range`` () =
    // TRASH is always a child of root; insert 'a' before it so range [0,2) covers [a, TRASH].
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a" ] g0
    let a = ids.[0]
    let g2 =
        Graph.replace g1.root 0 [] (owned [ a ]) g1
        |> ModelBuilder.requireOk "root->[a, ...TRASH]"
    // root.children = [a(Owner), WORKSPACES, SYSTEM, TRASH]; range covers all
    let range = rootRange g2 0 3
    let classified = ViewModelDeleteOps.classifyDeleteForSelection g2 range
    // TRASH in range must cancel entire classification (all-or-nothing)
    Assert.Empty(classified)

[<Fact>]
let ``classifyDeleteForSelection returns empty for workspace delete`` () =
    let ws = NodeId.New()
    let g0 = Graph.create ()
    let g1 =
        SpecialNodeTestHelpers.applyChange
            { id = EventId.zero
              submissionId = System.Guid.NewGuid()
              authority = Authority "Browser"
              commandName = ""
              body = EventBody.Change
                [ Op.NewSpecialNode(ws, Workspace, "home")
                  Op.Replace(Graph.workspacesId, [], owned [ ws ]) ] }
            (stateOf g0)
    match g1 with
    | ApplyResult.Changed s ->
        let range = workspacesRange s.graph 0 1
        let classified = ViewModelDeleteOps.classifyDeleteForSelection s.graph range
        Assert.Empty(classified)
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")

[<Fact>]
let ``classifyDeleteForSelection cancels whole selection when workspace is in range`` () =
    let ws = NodeId.New()
    let other = NodeId.New()
    let g0 = Graph.create ()
    let g1 =
        SpecialNodeTestHelpers.applyChange
            { id = EventId.zero
              submissionId = System.Guid.NewGuid()
              authority = Authority "Browser"
              commandName = ""
              body = EventBody.Change
                [ Op.NewSpecialNode(ws, Workspace, "home")
                  Op.NewNode(other, "docs")
                  Op.Replace(Graph.workspacesId, [], owned [ ws; other ]) ] }
            (stateOf g0)
    match g1 with
    | ApplyResult.Changed s ->
        let range = workspacesRange s.graph 0 2
        let classified = ViewModelDeleteOps.classifyDeleteForSelection s.graph range
        Assert.Empty(classified)
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")

// ---------------------------------------------------------------------------
// Single-node regression
// ---------------------------------------------------------------------------

[<Fact>]
let ``planDeleteOps single node MoveToTrash still works`` () =
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a" ] g0
    let a = ids.[0]
    let g2 =
        Graph.replace g1.root 0 [] (owned [ a ]) g1
        |> ModelBuilder.requireOk "root->[a]"
    let range = rootRange g2 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection g2 range
    Assert.Equal(1, classified.Length)
    let ops = ViewModelDeleteOps.planDeleteOps g2 range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    let result = SpecialNodeTestHelpers.applyChange change (stateOf g2)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        let trashChildren = Graph.children s.graph Graph.trashId
        Assert.True(trashChildren |> List.exists (fun c -> c.id = a), "a should be under TRASH")
        let rootChildren = Graph.children s.graph s.graph.root
        Assert.False(rootChildren |> List.exists (fun c -> c.id = a), "a should not be under root")

// ---------------------------------------------------------------------------
// Hard-delete from TRASH (permanent deletion)
// ---------------------------------------------------------------------------

[<Fact>]
let ``planDeleteOps single item hard-delete from TRASH: item removed permanently`` () =
    // Put a single node under TRASH directly, then hard-delete it.
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a" ] g0
    let a = ids.[0]
    let g2 =
        let trashLen = (Graph.children g1 Graph.trashId).Length
        Graph.replace Graph.trashId trashLen [] [ ChildNode.owner a ] g1
        |> ModelBuilder.requireOk "trash->[a]"
    let range = trashRange g2 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection g2 range
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.HardDeleteSubtreeInTrash, classified.[0].action)
    let ops = ViewModelDeleteOps.planDeleteOps g2 range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    let result = SpecialNodeTestHelpers.applyChange change (stateOf g2)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed, not Unchanged")
    | ApplyResult.Changed s ->
        let trashChildren = Graph.children s.graph Graph.trashId
        Assert.False(trashChildren |> List.exists (fun c -> c.id = a), "a should be gone from TRASH")

[<Fact>]
let ``planDeleteOps multi-item hard-delete from TRASH: both items removed permanently`` () =
    // Put two nodes under TRASH, then hard-delete both via multi-selection.
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a"; "b" ] g0
    let a = ids.[0]
    let b = ids.[1]
    let g2 =
        let trashLen = (Graph.children g1 Graph.trashId).Length
        Graph.replace Graph.trashId trashLen []
            [ ChildNode.owner a; ChildNode.owner b ] g1
        |> ModelBuilder.requireOk "trash->[a,b]"
    let range = trashRange g2 0 2
    let classified = ViewModelDeleteOps.classifyDeleteForSelection g2 range
    Assert.Equal(2, classified.Length)
    Assert.True(
        classified |> List.forall (fun c -> c.action = ViewModelDeleteOps.HardDeleteSubtreeInTrash),
        "all items should be HardDeleteSubtreeInTrash")
    let ops = ViewModelDeleteOps.planDeleteOps g2 range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    let result = SpecialNodeTestHelpers.applyChange change (stateOf g2)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed, not Unchanged")
    | ApplyResult.Changed s ->
        let trashChildren = Graph.children s.graph Graph.trashId
        Assert.False(trashChildren |> List.exists (fun c -> c.id = a), "a should be gone from TRASH")
        Assert.False(trashChildren |> List.exists (fun c -> c.id = b), "b should be gone from TRASH")

// ---------------------------------------------------------------------------
// Special Directory MoveToTrash
// ---------------------------------------------------------------------------

let private specialNode (id: NodeId) (kind: SpecialKind) (name: string) (owner: NodeId) : Node =
    Node.Create(
        id,
        text = name,
        name = Filename.create name,
        owner = owner,
        kind = Special kind)

let private workspaceDirectoryGraph () : Graph * NodeId * NodeId =
    let graph0 = Graph.create ()
    let wsId = NodeId.New()
    let dirId = NodeId.New()
    let graph1 =
        graph0
        |> addDetachedMany
            [ specialNode wsId Workspace "home" Graph.workspacesId
              specialNode dirId Directory "docs" wsId ]
    let graph2 =
        Graph.replace Graph.workspacesId 0 [] (owned [ wsId ]) graph1
        |> ModelBuilder.requireOk "workspaces->ws"
    let graph3 =
        Graph.replace wsId 0 [] (owned [ dirId ]) graph2
        |> ModelBuilder.requireOk "ws->dir"
    graph3, wsId, dirId

let private parentRange (parentId: NodeId) (start: int) (endd: int) : SiteNodeRange =
    { parent =
        { instanceId = Sid 0
          nodeId = parentId
          parentInstanceId = None
          childIndex = 0
          expanded = true
          childrenStale = false
          children = [] }
      start = start
      endd = endd }

[<Fact>]
let ``classifyDeleteForSelection unlinks a Ref to Workspaces`` () =
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a" ] g0
    let a = ids.[0]
    let g2 =
        Graph.replace g1.root 0 [] (owned [ a ]) g1
        |> ModelBuilder.requireOk "root->[a]"
    let g3 =
        Graph.replace a 0 [] [ ref_ Graph.workspacesId ] g2
        |> ModelBuilder.requireOk "a->[Workspaces(ref)]"
    let range = parentRange a 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection g3 range
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.LocalDeleteRefOnly, classified.[0].action)
    let ops = ViewModelDeleteOps.planDeleteOps g3 range classified
    let result =
        SpecialNodeTestHelpers.applyChange
            (SpecialNodeTestHelpers.changeEventZero "" ops)
            (stateOf g3)
    match result with
    | ApplyResult.Changed s ->
        Assert.Empty(Graph.children s.graph a)
        let wsOwned =
            Graph.children s.graph s.graph.root
            |> List.exists (fun c ->
                c.id = Graph.workspacesId && c.ref = Ownership.Owner)
        Assert.True(wsOwned, "Workspaces stays Owned under ROOT")
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")

[<Fact>]
let ``classifyDeleteForSelection unlinks a Ref to a Workspace Node`` () =
    let ws = NodeId.New()
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "a" ] g0
    let a = ids.[0]
    let g2 =
        Graph.replace g1.root 0 [] (owned [ a ]) g1
        |> ModelBuilder.requireOk "root->[a]"
    let g3 =
        SpecialNodeTestHelpers.applyChange
            { id = EventId.zero
              submissionId = System.Guid.NewGuid()
              authority = Authority "Browser"
              commandName = ""
              body = EventBody.Change
                [ Op.NewSpecialNode(ws, Workspace, "home")
                  Op.Replace(Graph.workspacesId, [], owned [ ws ]) ] }
            (stateOf g2)
    match g3 with
    | ApplyResult.Changed s0 ->
        let g4 =
            Graph.replace a 0 [] [ ref_ ws ] s0.graph
            |> ModelBuilder.requireOk "a->[home(ref)]"
        let range = parentRange a 0 1
        let classified = ViewModelDeleteOps.classifyDeleteForSelection g4 range
        Assert.Equal(1, classified.Length)
        Assert.Equal(ViewModelDeleteOps.LocalDeleteRefOnly, classified.[0].action)
        let ops = ViewModelDeleteOps.planDeleteOps g4 range classified
        let result =
            SpecialNodeTestHelpers.applyChange
                (SpecialNodeTestHelpers.changeEventZero "" ops)
                (stateOf g4)
        match result with
        | ApplyResult.Changed s ->
            Assert.Empty(Graph.children s.graph a)
            let stillOwned =
                Graph.children s.graph Graph.workspacesId
                |> List.exists (fun c -> c.id = ws && c.ref = Ownership.Owner)
            Assert.True(stillOwned, "Workspace Node stays Owned under Workspaces")
        | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
        | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")

[<Fact>]
let ``planDeleteOps Directory under workspace moves to TRASH`` () =
    let graph, wsId, dirId = workspaceDirectoryGraph ()
    let range = parentRange wsId 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.MoveToTrash, classified.[0].action)
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    let result = SpecialNodeTestHelpers.applyChange change (stateOf graph)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        let trashChildren = Graph.children s.graph Graph.trashId
        Assert.True(
            trashChildren |> List.exists (fun c -> c.id = dirId && c.ref = Ownership.Owner),
            "directory should be under TRASH")
        Assert.False(
            Graph.children s.graph wsId |> List.exists (fun c -> c.id = dirId),
            "directory should leave workspace")

[<Fact>]
let ``planDeleteOps second Directory with same name as one already in TRASH applies`` () =
    let graph0, wsId, dir1 = workspaceDirectoryGraph ()
    let range1 = parentRange wsId 0 1
    let ops1 =
        ViewModelDeleteOps.planDeleteOps
            graph0
            range1
            (ViewModelDeleteOps.classifyDeleteForSelection graph0 range1)
    let graph1 =
        match
            SpecialNodeTestHelpers.applyChange
                { id = EventId.zero
                  submissionId = System.Guid.NewGuid()
                  authority = Authority "Browser"
                  commandName = ""
                  body = EventBody.Change ops1 }
                (stateOf graph0)
        with
        | ApplyResult.Changed s -> s.graph
        | r -> failwithf "first delete failed: %A" r
    let dir2 = NodeId.New()
    let graph2 =
        graph1
        |> Graph.addDetachedNode (specialNode dir2 Directory "docs" wsId)
        |> fun g -> Graph.replace wsId 0 [] (owned [ dir2 ]) g
        |> ModelBuilder.requireOk "ws->dir2"
    let range2 = parentRange wsId 0 1
    let ops2 =
        ViewModelDeleteOps.planDeleteOps
            graph2
            range2
            (ViewModelDeleteOps.classifyDeleteForSelection graph2 range2)
    let result =
        SpecialNodeTestHelpers.applyChange
            { id = EventIdFixtures.storedId 1
              submissionId = System.Guid.NewGuid()
              authority = Authority "Browser"
              commandName = ""
              body = EventBody.Change ops2 }
            (stateOf graph2)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        let trashChildren = Graph.children s.graph Graph.trashId
        Assert.False(
            trashChildren |> List.exists (fun c -> c.id = dir1),
            "older Directory leaves TRASH")
        Assert.False(
            Map.containsKey dir1 s.graph.ownerParentByChild,
            "older Directory is omitted from ownership")
        Assert.True(trashChildren |> List.exists (fun c -> c.id = dir2), "dir2 should join TRASH")
        Assert.Equal(Filename.Ok "docs", s.graph.nodes.[dir2].name)

let private fileNode
    (id: NodeId)
    (name: string)
    (owner: NodeId)
    (state: DocumentStateEnum)
    : Node =
    Node.Create(
        id,
        text = name,
        name = Filename.create name,
        owner = owner,
        kind = Special File,
        documentState = state)

/// Workspace `home` owns `notes.txt`. TRASH already owns another `notes.txt`.
let private workspaceFileWithTrashTwin
    (state: DocumentStateEnum)
    : Graph * NodeId * NodeId * NodeId =
    let wsId = NodeId.New()
    let incomingId = NodeId.New()
    let previousId = NodeId.New()
    let graph1 =
        Graph.create ()
        |> addDetachedMany
            [ specialNode wsId Workspace "home" Graph.workspacesId
              fileNode incomingId "notes.txt" wsId state
              fileNode previousId "notes.txt" Graph.trashId state ]
    let graph2 =
        Graph.replace Graph.workspacesId 0 [] (owned [ wsId ]) graph1
        |> ModelBuilder.requireOk "workspaces->ws"
    let graph3 =
        Graph.replace wsId 0 [] (owned [ incomingId ]) graph2
        |> ModelBuilder.requireOk "ws->file"
    let trashLen = (Graph.children graph3 Graph.trashId).Length
    let graph4 =
        Graph.replace Graph.trashId trashLen [] (owned [ previousId ]) graph3
        |> ModelBuilder.requireOk "trash->file"
    graph4, wsId, incomingId, previousId

let private assertIncomingKeepsTrashName
    (state: DocumentStateEnum)
    (result: ApplyResult)
    (incomingId: NodeId)
    (previousId: NodeId)
    =
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        Assert.False(
            Map.containsKey previousId s.graph.ownerParentByChild,
            "previous File is omitted from ownership")
        Assert.False(
            Graph.children s.graph Graph.trashId
            |> List.exists (fun c -> c.id = previousId),
            "previous File is absent from TRASH")
        Assert.Equal(state, Node.documentStateEnum s.graph.nodes.[incomingId])
        Assert.Equal(Filename.Ok "notes.txt", s.graph.nodes.[incomingId].name)
        Assert.Equal(
            Some Graph.trashId,
            Map.tryFind incomingId s.graph.ownerParentByChild)
        Assert.True(
            Graph.children s.graph Graph.trashId
            |> List.exists (fun c ->
                c.id = incomingId && c.ref = Ownership.Owner),
            "incoming File is Owned under TRASH")

[<Fact>]
let ``Delete of an Unparsed File succeeds when TRASH has that File name`` () =
    let graph, wsId, incomingId, previousId =
        workspaceFileWithTrashTwin Unparsed
    let range = parentRange wsId 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let result =
        SpecialNodeTestHelpers.applyChange
            (SpecialNodeTestHelpers.changeEventZero "" ops)
            (stateOf graph)
    assertIncomingKeepsTrashName Unparsed result incomingId previousId

[<Fact>]
let ``Delete of a File keeps its name when TRASH has that File name`` () =
    let graph, wsId, incomingId, previousId =
        workspaceFileWithTrashTwin Current
    let range = parentRange wsId 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let result =
        SpecialNodeTestHelpers.applyChange
            (SpecialNodeTestHelpers.changeEventZero "" ops)
            (stateOf graph)
    assertIncomingKeepsTrashName Current result incomingId previousId

// ---------------------------------------------------------------------------
// Self-Ref: Delete of the Owned appearance
// ---------------------------------------------------------------------------

/// ROOT first child is Owned x; x has one Child: a Ref to x.
let private ownedWithSelfRef () : Graph * NodeId =
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes [ "x" ] g0
    let x = ids.[0]
    let g2 =
        Graph.replace g1.root 0 [] (owned [ x ]) g1
        |> ModelBuilder.requireOk "root->[x]"
    let g3 =
        Graph.replace x 0 [] [ ref_ x ] g2
        |> ModelBuilder.requireOk "x->[x(ref)]"
    g3, x

[<Fact>]
let ``classifyDeleteForChildSpan does not promote a self-Ref`` () =
    let graph, _ = ownedWithSelfRef ()
    let classified =
        ViewModelDeleteOps.classifyDeleteForChildSpan graph graph.root 0 1
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.MoveToTrash, classified.[0].action)

[<Fact>]
let ``classifyDeleteForSelection does not promote a self-Ref`` () =
    let graph, x = ownedWithSelfRef ()
    let range = rootRange graph 0 1
    Assert.Equal(x, (Graph.children graph graph.root).[0].id)
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.MoveToTrash, classified.[0].action)

[<Fact>]
let ``owned Delete with self-Ref moves to TRASH and History applies`` () =
    let graph, x = ownedWithSelfRef ()
    let range = rootRange graph 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    match SpecialNodeTestHelpers.applyChange change (stateOf graph) with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        let trashChildren = Graph.children s.graph Graph.trashId
        Assert.True(
            trashChildren |> List.exists (fun c -> c.id = x),
            "x should be under TRASH")
        let rootChildren = Graph.children s.graph s.graph.root
        Assert.False(
            rootChildren |> List.exists (fun c -> c.id = x),
            "x should not be under root")
        Assert.Equal(Some Graph.trashId, Map.tryFind x s.graph.ownerParentByChild)
    match ResidentProjection.applyOps (SpecialNodeTestHelpers.eventOps change) (stateOf graph) with
    | ApplyResult.Invalid(_, msg) ->
        Assert.True(false, $"client apply should succeed: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected client Changed")
    | ApplyResult.Changed s ->
        Assert.Equal(Some Graph.trashId, Map.tryFind x s.graph.ownerParentByChild)

[<Fact>]
let ``owned Delete with self-Ref and another Ref promotes the other Ref`` () =
    let graph0, x = ownedWithSelfRef ()
    let graph1, ids = ModelBuilder.createNodes [ "y" ] graph0
    let y = ids.[0]
    let graph2 =
        Graph.replace graph1.root 1 [] (owned [ y ]) graph1
        |> ModelBuilder.requireOk "root->[x,y]"
    let graph3 =
        Graph.replace y 0 [] [ ref_ x ] graph2
        |> ModelBuilder.requireOk "y->[x(ref)]"
    let range = rootRange graph3 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph3 range
    Assert.Equal(1, classified.Length)
    Assert.Equal(ViewModelDeleteOps.LocalDeleteWithPromotion, classified.[0].action)
    let ops = ViewModelDeleteOps.planDeleteOps graph3 range classified
    let change = SpecialNodeTestHelpers.changeEventZero "" ops
    match SpecialNodeTestHelpers.applyChange change (stateOf graph3) with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        Assert.Equal(Some y, Map.tryFind x s.graph.ownerParentByChild)
        let yChild = Graph.children s.graph y |> List.find (fun c -> c.id = x)
        Assert.Equal(Ownership.Owner, yChild.ref)
        let rootChildren = Graph.children s.graph s.graph.root
        Assert.False(rootChildren |> List.exists (fun c -> c.id = x))

[<Fact>]
let ``planDeleteOps Normal Node with named artifacts releases TRASH twins`` () =
    let wsId = NodeId.New()
    let wrapperId = NodeId.New()
    let incomingFileId = NodeId.New()
    let incomingDirId = NodeId.New()
    let olderWrapperId = NodeId.New()
    let olderNestedFileId = NodeId.New()
    let keepFileId = NodeId.New()
    let olderDirId = NodeId.New()
    let place parentId childId g =
        let len = (Graph.children g parentId).Length
        Graph.replace parentId len [] (owned [ childId ]) g
        |> ModelBuilder.requireOk "place"
    let graph =
        Graph.create ()
        |> addDetachedMany
            [ specialNode wsId Workspace "home" Graph.workspacesId
              Node.Create(wrapperId, text = "wrapper", owner = wsId)
              fileNode incomingFileId "notes.txt" wrapperId Unparsed
              specialNode incomingDirId Directory "docs" wrapperId
              Node.Create(olderWrapperId, text = "old", owner = Graph.trashId)
              fileNode olderNestedFileId "Notes.TXT" olderWrapperId Unparsed
              fileNode keepFileId "keep.txt" olderWrapperId Unparsed
              specialNode olderDirId Directory "docs" Graph.trashId ]
        |> place Graph.workspacesId wsId
        |> place wsId wrapperId
        |> place wrapperId incomingFileId
        |> place wrapperId incomingDirId
        |> place Graph.trashId olderWrapperId
        |> place olderWrapperId olderNestedFileId
        |> place olderWrapperId keepFileId
        |> place Graph.trashId olderDirId
    let range = parentRange wsId 0 1
    let classified = ViewModelDeleteOps.classifyDeleteForSelection graph range
    let ops = ViewModelDeleteOps.planDeleteOps graph range classified
    let result =
        SpecialNodeTestHelpers.applyChange
            (SpecialNodeTestHelpers.changeEventZero "" ops)
            (stateOf graph)
    match result with
    | ApplyResult.Invalid(_, msg) -> Assert.True(false, $"Invalid: {msg}")
    | ApplyResult.Unchanged _ -> Assert.True(false, "Expected Changed")
    | ApplyResult.Changed s ->
        Assert.False(Map.containsKey olderNestedFileId s.graph.ownerParentByChild)
        Assert.False(Map.containsKey olderDirId s.graph.ownerParentByChild)
        Assert.Equal(Some Graph.trashId, Map.tryFind olderWrapperId s.graph.ownerParentByChild)
        Assert.Equal(Some olderWrapperId, Map.tryFind keepFileId s.graph.ownerParentByChild)
        Assert.Equal(Some Graph.trashId, Map.tryFind wrapperId s.graph.ownerParentByChild)
        Assert.Equal(Filename.Ok "notes.txt", s.graph.nodes.[incomingFileId].name)
        Assert.Equal(Filename.Ok "docs", s.graph.nodes.[incomingDirId].name)

