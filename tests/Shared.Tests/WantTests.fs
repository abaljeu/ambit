module WantTests

open Gambol.Shared
open Gambol.Shared.ViewModel
open GraphChildMapHelpers
open Xunit

let private owned = ChildNode.owners

let private requireOk label r =
    match r with
    | Ok v -> v
    | Error e -> failwith $"{label}: {e}"

let private specialNode
    (id: NodeId)
    (kind: SpecialKind)
    (name: string)
    (owner: NodeId)
    : Node =
    Node.Create(
        id,
        text = name,
        name = Filename.create name,
        owner = owner,
        kind = Special kind)

/// ROOT → zoom → childTexts. SiteMap Zoomed at zoom.
let private zoomWithChildren
    (childTexts: string list)
    : Graph * SiteMap * NodeId * NodeId list =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "zoom" ] g0
    let zoomId = zoomIds.[0]
    let g2, childIds = ModelBuilder.createNodes childTexts g1
    let g3 =
        Graph.replace g2.root 0 [] (owned [ zoomId ]) g2
        |> requireOk "zoomWithChildren.root"
    let graph =
        Graph.replace zoomId 0 [] (owned childIds) g3
        |> requireOk "zoomWithChildren.zoom"
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    graph, siteMap, zoomId, childIds

let private findInstanceId (nodeId: NodeId) (siteMap: SiteMap) : SiteId =
    siteMap.entries
    |> Map.tryPick (fun sid e ->
        if e.nodeId = nodeId then Some sid else None)
    |> Option.defaultWith (fun () ->
        failwith $"instanceId not found for {nodeId}")

let private graphWithWorkspaceAndRootNote
    ()
    : Graph * NodeId * NodeId * NodeId * NodeId * NodeId =
    let graph0 = Graph.create ()
    let wsId = NodeId.New()
    let dirId = NodeId.New()
    let fileId = NodeId.New()
    let buriedId = NodeId.New()
    let noteId = NodeId.New()
    let grandId = NodeId.New()
    let ws = specialNode wsId Workspace "home" Graph.workspacesId
    let dir = specialNode dirId Directory "docs" wsId
    let file = specialNode fileId File "readme.txt" dirId
    let buried = specialNode buriedId File "buried.txt" dirId
    let note = Node.Create(noteId, text = "note", owner = graph0.root)
    let grand = Node.Create(grandId, text = "grand", owner = noteId)
    let graph1 =
        graph0
        |> addDetachedMany [ ws; dir; file; buried; note; grand ]
    let graph2 =
        Graph.replace Graph.workspacesId 0 [] (owned [ wsId ]) graph1
        |> requireOk "workspaces"
    let graph3 =
        Graph.replace wsId 0 [] (owned [ dirId ]) graph2
        |> requireOk "ws"
    let graph4 =
        Graph.replace dirId 0 [] (owned [ fileId; buriedId ]) graph3
        |> requireOk "dir"
    let graph5 = appendKids graph4.root (owned [ noteId ]) graph4
    let graph =
        Graph.replace noteId 0 [] (owned [ grandId ]) graph5
        |> requireOk "note"
    graph, wsId, dirId, fileId, buriedId, grandId

[<Fact>]
let ``compose lists Included that miss Children first`` () =
    let graph0, siteMap, zoomId, childIds = zoomWithChildren [ "a"; "b" ]
    let keptHeader = unload childIds.[0] graph0
    let keptWant = Want.compose keptHeader siteMap zoomId
    Assert.Equal<NodeId list>([], keptWant)
    let graph = absentUnloaded childIds.[0] graph0
    let want = Want.compose graph siteMap zoomId
    Assert.Equal<NodeId list>([ childIds.[0] ], want)
    Assert.DoesNotContain(childIds.[1], want)
    Assert.DoesNotContain(zoomId, want)

[<Fact>]
let ``compose wants a placeholder id with no child list after parent expand`` () =
    let graph0, siteMap0, zoomId, childIds = zoomWithChildren [ "a"; "b" ]
    let placeholderId = childIds.[0]
    let graph = absentUnloaded placeholderId graph0
    let placeholderInst = findInstanceId placeholderId siteMap0
    let siteMap, _ = expandEntry placeholderInst graph siteMap0 (Sid 100)
    let want = Want.compose graph siteMap zoomId
    Assert.False(GraphChildren.isLoaded graph placeholderId)
    Assert.False(graph.nodes.ContainsKey placeholderId)
    Assert.Equal<NodeId list>([ placeholderId ], want)
    Assert.DoesNotContain(childIds.[1], want)
    Assert.DoesNotContain(zoomId, want)

[<Fact>]
let ``compose then installWantAnswer loads wanted parents and children`` () =
    let graph0, siteMap, zoomId, childIds = zoomWithChildren [ "a" ]
    let parentId = childIds.[0]
    let parentNode = graph0.nodes.[parentId]
    let grandId = NodeId.New()
    let grand =
        Node.Create(grandId, text = "grand", owner = parentId)
    let keptHeader = unload parentId graph0
    let keptWant = Want.compose keptHeader siteMap zoomId
    Assert.DoesNotContain(parentId, keptWant)
    let graph = absentUnloaded parentId graph0
    let want = Want.compose graph siteMap zoomId
    Assert.Equal<NodeId list>([ parentId ], want)
    let edges = Map.ofList [ parentId, owned [ grandId ] ]
    let withHeader =
        ResidentProjection.installWantAnswer
            edges
            [ parentNode; grand ]
            graph
        |> requireOk "header"
    Assert.True(GraphChildren.isLoaded withHeader parentId)
    Assert.True(withHeader.nodes.ContainsKey grandId)
    Assert.False(GraphChildren.isLoaded withHeader grandId)
    let siteHeader, nextHeader =
        buildSiteMapFrom withHeader zoomId (Sid 0)
    let parentHeaderInst = findInstanceId parentId siteHeader
    let siteHeader2, _ =
        expandEntry parentHeaderInst withHeader siteHeader nextHeader
    let wantHeader = Want.compose withHeader siteHeader2 zoomId
    Assert.DoesNotContain(grandId, wantHeader)
    let installed =
        ResidentProjection.installWantAnswer edges [ parentNode ] graph
        |> requireOk "install"
    Assert.True(GraphChildren.isLoaded installed parentId)
    Assert.False(installed.nodes.ContainsKey grandId)
    Assert.False(GraphChildren.isLoaded installed grandId)
    let siteMap1, nextId = buildSiteMapFrom installed zoomId (Sid 0)
    let parentInst = findInstanceId parentId siteMap1
    let siteMap2, _ = expandEntry parentInst installed siteMap1 nextId
    let want2 = Want.compose installed siteMap2 zoomId
    Assert.Equal<NodeId list>([ grandId ], want2)
    Assert.DoesNotContain(Graph.trashId, want2)
    Assert.DoesNotContain(Graph.systemId, want2)

[<Fact>]
let ``compose wants unloaded children of folded members`` () =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "zoom" ] g0
    let zoomId = zoomIds.[0]
    let g2, midIds = ModelBuilder.createNodes [ "mid" ] g1
    let midId = midIds.[0]
    let g3, hiddenIds = ModelBuilder.createNodes [ "hidden" ] g2
    let hiddenId = hiddenIds.[0]
    let g4 =
        Graph.replace g3.root 0 [] (owned [ zoomId ]) g3
        |> requireOk "fold.root"
    let g5 =
        Graph.replace zoomId 0 [] (owned [ midId ]) g4
        |> requireOk "fold.zoom"
    let graph =
        Graph.replace midId 0 [] (owned [ hiddenId ]) g5
        |> requireOk "fold.mid"
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    let keptHeader = unload hiddenId graph
    let keptWant = Want.compose keptHeader siteMap zoomId
    Assert.Equal<NodeId list>([], keptWant)
    let want =
        Want.compose (absentUnloaded hiddenId graph) siteMap zoomId
    Assert.Equal<NodeId list>([ hiddenId ], want)
    Assert.DoesNotContain(zoomId, want)
    Assert.DoesNotContain(midId, want)

[<Fact>]
let ``compose wants one rank past a folded loaded child`` () =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "zoom" ] g0
    let zoomId = zoomIds.[0]
    let g2, midIds = ModelBuilder.createNodes [ "mid" ] g1
    let midId = midIds.[0]
    let g3, hiddenIds = ModelBuilder.createNodes [ "hidden" ] g2
    let hiddenId = hiddenIds.[0]
    let g4, grandIds = ModelBuilder.createNodes [ "grand" ] g3
    let grandId = grandIds.[0]
    let g5 =
        Graph.replace g4.root 0 [] (owned [ zoomId ]) g4
        |> requireOk "deep.root"
    let g6 =
        Graph.replace zoomId 0 [] (owned [ midId ]) g5
        |> requireOk "deep.zoom"
    let g7 =
        Graph.replace midId 0 [] (owned [ hiddenId ]) g6
        |> requireOk "deep.mid"
    let graph =
        Graph.replace hiddenId 0 [] (owned [ grandId ]) g7
        |> requireOk "deep.hidden"
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    let keptHeader = unload grandId graph
    let keptWant = Want.compose keptHeader siteMap zoomId
    Assert.Equal<NodeId list>([], keptWant)
    let want =
        Want.compose (absentUnloaded grandId graph) siteMap zoomId
    Assert.Equal<NodeId list>([ grandId ], want)
    Assert.DoesNotContain(hiddenId, want)

[<Fact>]
let ``compose wants two ranks past a folded loaded child`` () =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "zoom" ] g0
    let zoomId = zoomIds.[0]
    let g2, midIds = ModelBuilder.createNodes [ "mid" ] g1
    let midId = midIds.[0]
    let g3, hiddenIds = ModelBuilder.createNodes [ "hidden" ] g2
    let hiddenId = hiddenIds.[0]
    let g4, grandIds = ModelBuilder.createNodes [ "grand" ] g3
    let grandId = grandIds.[0]
    let g5, greatIds = ModelBuilder.createNodes [ "great" ] g4
    let greatId = greatIds.[0]
    let g6 =
        Graph.replace g5.root 0 [] (owned [ zoomId ]) g5
        |> requireOk "deeper.root"
    let g7 =
        Graph.replace zoomId 0 [] (owned [ midId ]) g6
        |> requireOk "deeper.zoom"
    let g8 =
        Graph.replace midId 0 [] (owned [ hiddenId ]) g7
        |> requireOk "deeper.mid"
    let g9 =
        Graph.replace hiddenId 0 [] (owned [ grandId ]) g8
        |> requireOk "deeper.hidden"
    let graph =
        Graph.replace grandId 0 [] (owned [ greatId ]) g9
        |> requireOk "deeper.grand"
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    let keptHeader = unload greatId graph
    let keptWant = Want.compose keptHeader siteMap zoomId
    Assert.Equal<NodeId list>([], keptWant)
    let want =
        Want.compose (absentUnloaded greatId graph) siteMap zoomId
    Assert.Equal<NodeId list>([ greatId ], want)
    Assert.DoesNotContain(grandId, want)

let private addChain
    (parentId: NodeId)
    (labels: string list)
    (graph: Graph)
    : Graph * NodeId list =
    let folder (g, prev, acc) label =
        let id = NodeId.New()
        let node = Node.Create(id, text = label, owner = prev)
        let g' =
            g
            |> Graph.addDetachedNode node
            |> setChildren prev [ ChildNode.owner id ]
        g', id, id :: acc
    let finalGraph, _, revIds =
        labels |> List.fold folder (graph, parentId, [])
    finalGraph, List.rev revIds

[<Fact>]
let ``compose walks zoomRoot owner chain transitively toward ROOT`` () =
    let grandId, parentId, zoomId, childId =
        NodeId.New(), NodeId.New(), NodeId.New(), NodeId.New()
    let grand = Node.Create(grandId, text = "grand", owner = Graph.rootId)
    let parent = Node.Create(parentId, text = "parent", owner = grandId)
    let zoom = Node.Create(zoomId, text = "zoom", owner = parentId)
    let child = Node.Create(childId, text = "child", owner = zoomId)
    let baseGraph =
        Graph.create ()
        |> setChildren Graph.rootId [ ChildNode.owner grandId ]
        |> ResidentProjection.installWantAnswer
            (Map.ofList
                [ zoomId, [ ChildNode.owner childId ]
                  childId, [] ])
            [ zoom; child ]
        |> requireOk "baseGraph"
    let siteMap, _ = buildSiteMapFrom baseGraph zoomId (Sid 0)
    Assert.Equal<NodeId list>([ parentId ], Want.compose baseGraph siteMap zoomId)
    let withParent =
        ResidentProjection.installWantAnswer
            (Map.ofList [ parentId, owned [ zoomId ] ])
            [ parent ]
            baseGraph
        |> requireOk "install parent"
    Assert.Equal<NodeId list>([ grandId ], Want.compose withParent siteMap zoomId)
    let withGrand =
        ResidentProjection.installWantAnswer
            (Map.ofList [ grandId, owned [ parentId ] ])
            [ grand ]
            withParent
        |> requireOk "install grand"
    Assert.Equal<NodeId list>([], Want.compose withGrand siteMap zoomId)
    let selfId = NodeId.New()
    let selfNode = Node.Create(selfId, text = "self", owner = selfId)
    let selfGraph =
        ResidentProjection.installWantAnswer
            (Map.ofList [ selfId, [] ])
            [ selfNode ]
            (Graph.create ())
        |> requireOk "selfGraph"
    let selfSite, _ = buildSiteMapFrom selfGraph selfId (Sid 0)
    Assert.Equal<NodeId list>([], Want.compose selfGraph selfSite selfId)
    let cycA, cycB = NodeId.New(), NodeId.New()
    let cycGraph =
        ResidentProjection.installWantAnswer
            (Map.ofList [ cycA, []; cycB, [] ])
            [ Node.Create(cycA, text = "a", owner = cycB)
              Node.Create(cycB, text = "b", owner = cycA) ]
            (Graph.create ())
        |> requireOk "cycGraph"
    let cycSite, _ = buildSiteMapFrom cycGraph cycA (Sid 0)
    Assert.Equal<NodeId list>([], Want.compose cycGraph cycSite cycA)

[<Fact>]
let ``compose wants three ranks past a folded loaded child in breadth-first order`` () =
    let g0 = Graph.create ()
    let zoomId = NodeId.New()
    let aId, bId, cId = NodeId.New(), NodeId.New(), NodeId.New()
    let g1 =
        g0
        |> addDetachedMany
            [ Node.Create(zoomId, text = "zoom", owner = g0.root)
              Node.Create(aId, text = "a", owner = zoomId)
              Node.Create(bId, text = "b", owner = zoomId)
              Node.Create(cId, text = "c", owner = zoomId) ]
        |> setChildren g0.root [ ChildNode.owner zoomId ]
        |> setChildren zoomId (owned [ aId; bId; cId ])
    let g2, aChain = addChain aId [ "a1"; "a2"; "a3"; "a4" ] g1
    let g3, bChain = addChain bId [ "b1"; "b2" ] g2
    let g4, cChain = addChain cId [ "c1"; "c2"; "c3"; "c4"; "c5" ] g3
    let a4Id = List.last aChain
    let b2Id = List.last bChain
    let c5Id = List.last cChain
    let graph =
        g4
        |> absentUnloaded a4Id
        |> absentUnloaded b2Id
        |> absentUnloaded c5Id
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    let want = Want.compose graph siteMap zoomId
    Assert.Equal<NodeId list>([ b2Id; a4Id ], want)
    Assert.DoesNotContain(c5Id, want)

[<Fact>]
let ``compose returns the first 100 Absent ids in walk order`` () =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "zoom" ] g0
    let zoomId = zoomIds.[0]
    let labels = [ for i in 0 .. 100 -> sprintf "n%d" i ]
    let g2, childIds = ModelBuilder.createNodes labels g1
    let g3 =
        Graph.replace g2.root 0 [] (owned [ zoomId ]) g2
        |> requireOk "cap.root"
    let graph0 =
        Graph.replace zoomId 0 [] (owned childIds) g3
        |> requireOk "cap.zoom"
    let siteMap, _ = buildSiteMapFrom graph0 zoomId (Sid 0)
    let graph =
        childIds
        |> List.fold (fun g id -> absentUnloaded id g) graph0
    let want = Want.compose graph siteMap zoomId
    let expected = List.truncate 100 childIds
    Assert.Equal<NodeId list>(expected, want)
    Assert.Equal(100, List.length want)
    Assert.DoesNotContain(childIds.[100], want)

[<Fact>]
let ``composeExcluding skips unanswered ids and returns the next 100 Absent ids`` () =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "zoom" ] g0
    let zoomId = zoomIds.[0]
    let labels = [ for i in 0 .. 204 -> sprintf "c%d" i ]
    let g2, childIds = ModelBuilder.createNodes labels g1
    let g3 =
        Graph.replace g2.root 0 [] (owned [ zoomId ]) g2
        |> requireOk "page.root"
    let graph0 =
        Graph.replace zoomId 0 [] (owned childIds) g3
        |> requireOk "page.zoom"
    let siteMap, _ = buildSiteMapFrom graph0 zoomId (Sid 0)
    let graph =
        childIds |> List.fold (fun g id -> absentUnloaded id g) graph0
    let first100 = Want.compose graph siteMap zoomId
    Assert.Equal<NodeId list>(List.take 100 childIds, first100)
    let second100 =
        Want.composeExcluding (Set.ofList first100) graph siteMap zoomId
    Assert.Equal<NodeId list>(
        childIds |> List.skip 100 |> List.take 100,
        second100)
    let excludedAll200 = Set.ofList (first100 @ second100)
    let rest =
        Want.composeExcluding excludedAll200 graph siteMap zoomId
    Assert.Equal<NodeId list>(childIds |> List.skip 200, rest)

[<Fact>]
let ``compose is empty when Included is Loaded`` () =
    let graph, siteMap, zoomId, _ = zoomWithChildren [ "leaf" ]
    let want = Want.compose graph siteMap zoomId
    Assert.Equal<NodeId list>([], want)

[<Fact>]
let ``compose leaves a held Parsed leaf off the Want list`` () =
    let graph, siteMap, zoomId, childIds = zoomWithChildren [ "leaf" ]
    let leafId = childIds.[0]
    let plain = Want.compose graph siteMap zoomId
    Assert.Equal<NodeId list>([], plain)
    let twoGraph, twoSite, twoZoom, twoIds =
        zoomWithChildren [ "kept"; "gone" ]
    let loadedEmpty = twoIds.[0]
    let absentId = twoIds.[1]
    let mixed = absentUnloaded absentId twoGraph
    let mixedWant = Want.compose mixed twoSite twoZoom
    Assert.Equal<NodeId list>([ absentId ], mixedWant)
    Assert.DoesNotContain(loadedEmpty, mixedWant)
    let unparsedNode =
        graph.nodes.[leafId] |> Node.withDocumentState Unparsed
    let unparsed =
        Graph.fromNodes
            graph.root
            (Map.add leafId unparsedNode graph.nodes)
            graph.childMap
    let unparsedWant = Want.compose unparsed siteMap zoomId
    Assert.Equal<NodeId list>([], unparsedWant)

[<Fact>]
let ``installWantAnswer returns Ok and keeps the held child list`` () =
    let graph, _, _, childIds = zoomWithChildren [ "a" ]
    let missing = NodeId.New()
    let parentId = childIds.[0]
    let held = Graph.children graph parentId
    let edges = Map.ofList [ parentId, owned [ missing ] ]
    match ResidentProjection.installWantAnswer edges [] graph with
    | Error msg -> Assert.Fail(msg)
    | Ok installed ->
        Assert.False(Map.containsKey missing installed.nodes)
        Assert.Equal<ChildNode list>(held, Graph.children installed parentId)

[<Fact>]
let ``installWantAnswer keeps absent key Unloaded and [] Loaded`` () =
    let graph0, _, _, childIds = zoomWithChildren [ "a"; "b" ]
    let leaf = childIds.[0]
    let other = childIds.[1]
    let graph = unload leaf graph0 |> unload other
    let edges = Map.ofList [ leaf, [] ]
    let installed =
        ResidentProjection.installWantAnswer edges [] graph
        |> requireOk "leaf"
    Assert.True(GraphChildren.isLoaded installed leaf)
    Assert.Empty(GraphChildren.get installed leaf)
    Assert.False(GraphChildren.isLoaded installed other)
    let again =
        ResidentProjection.installWantAnswer edges [] installed
        |> requireOk "again"
    Assert.True(GraphChildren.isLoaded again leaf)
    Assert.False(GraphChildren.isLoaded again other)

[<Fact>]
let ``installWantAnswer accepts a Child already Resident`` () =
    let graph, _, _, childIds = zoomWithChildren [ "a"; "b" ]
    let parent = childIds.[0]
    let residentChild = childIds.[1]
    let edges = Map.ofList [ parent, owned [ residentChild ] ]
    let installed =
        ResidentProjection.installWantAnswer edges [] graph
        |> requireOk "resident-child"
    Assert.True(GraphChildren.isLoaded installed parent)
    Assert.True(installed.nodes.ContainsKey residentChild)

[<Fact>]
let ``installWantAnswer adds Header for Absent child already on parent list`` () =
    let graph0, _, _, childIds = zoomWithChildren [ "a" ]
    let parentId = childIds.[0]
    let absentId = NodeId.New()
    let graph =
        Graph.fromNodes
            graph0.root
            graph0.nodes
            (Map.add parentId (owned [ absentId ]) graph0.childMap)
    Assert.False(graph.nodes.ContainsKey absentId)
    let header =
        Node.Create(absentId, text = "arrived", owner = parentId)
    match ResidentProjection.installWantAnswer Map.empty [ header ] graph with
    | Error msg -> Assert.Fail(msg)
    | Ok installed ->
        match Map.tryFind absentId installed.nodes with
        | None -> Assert.Fail("expected Header")
        | Some node -> Assert.Equal("arrived", node.text)
        Assert.Equal<ChildNode list>(
            owned [ absentId ],
            Graph.children installed parentId)

[<Fact>]
let ``wantAnswer returns the requested Header and its child list`` () =
    let graph, _, zoomId, childIds = zoomWithChildren [ "a"; "b" ]
    let edges, nodes =
        ResidentProjection.wantAnswer graph [ zoomId ]
    Assert.Equal<ChildNode list>(owned childIds, edges.[zoomId])
    Assert.Equal<NodeId list>([ zoomId ], nodes |> List.map (_.id))
    Assert.DoesNotContain(nodes, fun node -> List.contains node.id childIds)
    let emptyEdges, emptyNodes =
        ResidentProjection.wantAnswer graph []
    Assert.Empty(emptyEdges)
    Assert.Empty(emptyNodes)

[<Fact>]
let ``wantAnswer keeps a child id when that Header is absent`` () =
    let graph0, _, zoomId, _ = zoomWithChildren [ "resident" ]
    let missingId = NodeId.New()
    let graph =
        Graph.fromNodes
            graph0.root
            graph0.nodes
            (Map.add zoomId (owned [ missingId ]) graph0.childMap)
    let edges, nodes =
        ResidentProjection.wantAnswer graph [ zoomId ]
    Assert.Equal<ChildNode list>(owned [ missingId ], edges.[zoomId])
    Assert.Equal<NodeId list>([ zoomId ], nodes |> List.map (_.id))
    Assert.False(nodes |> List.exists (fun node -> node.id = missingId))

[<Fact>]
let ``visibleClosureGraph loads reserved Children and Zoom ancestors`` () =
    let graph, wsId, dirId, fileId, buriedId, grandId =
        graphWithWorkspaceAndRootNote ()
    let scoped =
        ResidentProjection.visibleClosureGraph (Some fileId) graph
    Assert.True(GraphChildren.isLoaded scoped Graph.rootId)
    Assert.True(GraphChildren.isLoaded scoped Graph.trashId)
    Assert.True(GraphChildren.isLoaded scoped Graph.workspacesId)
    Assert.True(GraphChildren.isLoaded scoped Graph.systemId)
    Assert.True(GraphChildren.isLoaded scoped wsId)
    Assert.True(GraphChildren.isLoaded scoped dirId)
    Assert.True(scoped.nodes.ContainsKey fileId)
    Assert.Equal(Loaded, Graph.childrenStatus scoped fileId)
    Assert.False(scoped.nodes.ContainsKey buriedId)
    Assert.Contains(
        buriedId,
        Graph.children scoped dirId |> List.map (fun child -> child.id))
    Assert.False(scoped.nodes.ContainsKey grandId)
    Assert.Equal(Loaded, Graph.childrenStatus scoped dirId)
    Assert.Equal(Unloaded, Graph.childrenStatus scoped buriedId)

[<Fact>]
let ``visibleClosureGraph bad Zoom stays inside reserved set`` () =
    let graph, wsId, dirId, fileId, buriedId, grandId =
        graphWithWorkspaceAndRootNote ()
    let missing = NodeId.New()
    let scoped =
        ResidentProjection.visibleClosureGraph (Some missing) graph
    Assert.False(scoped.nodes.ContainsKey wsId)
    Assert.False(GraphChildren.isLoaded scoped wsId)
    Assert.Contains(
        wsId,
        Graph.children scoped Graph.workspacesId
        |> List.map (fun child -> child.id))
    Assert.False(scoped.nodes.ContainsKey dirId)
    Assert.False(scoped.nodes.ContainsKey fileId)
    Assert.False(scoped.nodes.ContainsKey buriedId)
    Assert.False(scoped.nodes.ContainsKey grandId)
    let rootScoped = ResidentProjection.rootBootstrapGraph graph
    Assert.True(rootScoped.nodes.ContainsKey grandId)

[<Fact>]
let ``visibleClosureWantAnswer installs through installWantAnswer`` () =
    let graph, _, dirId, fileId, _, _ =
        graphWithWorkspaceAndRootNote ()
    let edges, nodes =
        ResidentProjection.visibleClosureWantAnswer (Some fileId) graph
    let installed =
        ResidentProjection.installWantAnswer edges nodes (Graph.create ())
        |> requireOk "bootstrap-package"
    Assert.True(GraphChildren.isLoaded installed dirId)
    Assert.True(installed.nodes.ContainsKey fileId)
