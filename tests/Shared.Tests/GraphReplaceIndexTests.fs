module GraphReplaceIndexTests

open System.Diagnostics
open Gambol.Shared
open Xunit

let private requireReplaced (result: Result<Graph, string>) : Graph =
    match result with
    | Ok graph -> graph
    | Error msg -> failwith msg

let private addDetached (text: string) (graph: Graph) : Graph * NodeId =
    let id = NodeId.New()
    Graph.addDetachedNode (Node.Create(id, text = text)) graph, id

let private attach (parentId: NodeId) (child: ChildNode) (graph: Graph) : Graph =
    let kids = Graph.children graph parentId
    Graph.replace parentId kids.Length [] [ child ] graph |> requireReplaced

let private replaceAll
    (parentId: NodeId)
    (newChildren: ChildNode list)
    (graph: Graph)
    : Graph =
    let oldChildren = Graph.children graph parentId
    Graph.replace parentId 0 oldChildren newChildren graph |> requireReplaced

let private reindex (graph: Graph) : Graph =
    Graph.fromNodes graph.root graph.nodes graph.childMap

let private assertMatchesFromNodes (graph: Graph) =
    let rebuilt = Graph.fromNodes graph.root graph.nodes graph.childMap
    Assert.Equal<Map<NodeId, Node>>(rebuilt.nodes, graph.nodes)
    Assert.Equal<Map<NodeId, ChildNode list>>(rebuilt.childMap, graph.childMap)
    Assert.Equal<Map<NodeId, NodeId * int>>(rebuilt.parentByChild, graph.parentByChild)
    Assert.Equal<Map<NodeId, Map<NodeId, int>>>(rebuilt.parentsByChild, graph.parentsByChild)
    Assert.Equal<Map<NodeId, NodeId>>(rebuilt.ownerParentByChild, graph.ownerParentByChild)
    Assert.Equal<Map<NodeId, NodeId list>>(
        rebuilt.ownerParentsByChild,
        graph.ownerParentsByChild)
    Assert.Equal(rebuilt.root, graph.root)
    Assert.Equal(rebuilt.focus, graph.focus)

let private seedParents () : Graph * NodeId * NodeId * NodeId * NodeId * NodeId =
    let graph0 = Graph.create ()
    let graph1, parentA = addDetached "parent-a" graph0
    let graph2, parentB = addDetached "parent-b" graph1
    let graph3, childC = addDetached "child-c" graph2
    let graph4, childD = addDetached "child-d" graph3
    let graph5, childE = addDetached "child-e" graph4
    let graph6 =
        graph5
        |> attach Graph.rootId (ChildNode.owner parentA)
        |> attach Graph.rootId (ChildNode.owner parentB)
        |> attach parentA (ChildNode.owner childC)
        |> attach parentA (ChildNode.owner childD)
        |> attach parentA (ChildNode.owner childE)
    graph6, parentA, parentB, childC, childD, childE

[<Fact>]
let ``Graph.replace matches fromNodes for non-append child-list edits`` () =
    let graph0, parentA, parentB, childC, childD, childE = seedParents ()
    assertMatchesFromNodes graph0

    let removed = replaceAll parentA [ ChildNode.owner childC; ChildNode.owner childE ] graph0
    Assert.Equal(None, Map.tryFind childD removed.parentByChild)
    assertMatchesFromNodes removed

    let emptied = replaceAll parentA [] removed
    Assert.Equal<ChildNode list>([], Graph.children emptied parentA)
    assertMatchesFromNodes emptied

    let restored =
        emptied
        |> attach parentA (ChildNode.owner childC)
        |> attach parentA (ChildNode.owner childD)
        |> attach parentA (ChildNode.owner childE)
    let reordered =
        replaceAll
            parentA
            [ ChildNode.owner childE; ChildNode.owner childC; ChildNode.owner childD ]
            restored
    Assert.Equal(Some(parentA, 0), Map.tryFind childE reordered.parentByChild)
    Assert.Equal(Some(parentA, 1), Map.tryFind childC reordered.parentByChild)
    assertMatchesFromNodes reordered

    let inserted =
        Graph.replace
            parentA
            1
            []
            [ ChildNode.owner childD ]
            (replaceAll parentA [ ChildNode.owner childC; ChildNode.owner childE ] restored)
        |> requireReplaced
    Assert.Equal<NodeId list>(
        [ childC; childD; childE ],
        Graph.children inserted parentA |> List.map (fun c -> c.id))
    assertMatchesFromNodes inserted

    let asRef =
        replaceAll
            parentA
            [ ChildNode.reference childC; ChildNode.owner childD; ChildNode.owner childE ]
            restored
    Assert.Equal(None, Map.tryFind childC asRef.ownerParentByChild)
    Assert.Equal(restored.nodes.[childC].owner, asRef.nodes.[childC].owner)
    assertMatchesFromNodes asRef

    let backToOwner =
        replaceAll
            parentA
            [ ChildNode.owner childC; ChildNode.owner childD; ChildNode.owner childE ]
            asRef
    Assert.Equal(Some parentA, Map.tryFind childC backToOwner.ownerParentByChild)
    assertMatchesFromNodes backToOwner

    let sharedRef =
        attach parentB (ChildNode.reference childC) restored |> reindex
    let droppedOwner =
        replaceAll parentA [ ChildNode.owner childD; ChildNode.owner childE ] sharedRef
    Assert.Equal(Some(parentB, 0), Map.tryFind childC droppedOwner.parentByChild)
    Assert.Equal(None, Map.tryFind childC droppedOwner.ownerParentsByChild)
    assertMatchesFromNodes droppedOwner

    let twoOwners = attach parentB (ChildNode.owner childC) restored
    let owners = twoOwners.ownerParentsByChild.[childC]
    Assert.Equal(2, owners.Length)

    let oneOwnerLeft =
        replaceAll parentA [ ChildNode.owner childD; ChildNode.owner childE ] twoOwners
    Assert.Equal(Some [ parentB ], Map.tryFind childC oneOwnerLeft.ownerParentsByChild)
    Assert.Equal(Some parentB, Map.tryFind childC oneOwnerLeft.ownerParentByChild)
    Assert.Equal(parentB, oneOwnerLeft.nodes.[childC].owner)
    assertMatchesFromNodes oneOwnerLeft

    let lastOwnerGone =
        replaceAll parentB [] oneOwnerLeft
    Assert.Equal(None, Map.tryFind childC lastOwnerGone.ownerParentsByChild)
    Assert.Equal(parentB, lastOwnerGone.nodes.[childC].owner)
    assertMatchesFromNodes lastOwnerGone

    let selfRef =
        replaceAll
            parentA
            [ ChildNode.owner childC
              ChildNode.reference parentA
              ChildNode.owner childD
              ChildNode.owner childE ]
            restored
    assertMatchesFromNodes selfRef

    let duplicated =
        replaceAll
            parentA
            [ ChildNode.owner childC
              ChildNode.owner childD
              ChildNode.owner childC
              ChildNode.owner childE ]
            restored
    Assert.Equal(Some(parentA, 0), Map.tryFind childC duplicated.parentByChild)
    Assert.Equal(Some [ parentA; parentA ], Map.tryFind childC duplicated.ownerParentsByChild)
    assertMatchesFromNodes duplicated

    let keptDuplicate =
        replaceAll
            parentA
            [ ChildNode.owner childD; ChildNode.owner childC; ChildNode.owner childE ]
            duplicated
    Assert.Equal(Some(parentA, 1), Map.tryFind childC keptDuplicate.parentByChild)
    Assert.Equal(Some [ parentA ], Map.tryFind childC keptDuplicate.ownerParentsByChild)
    assertMatchesFromNodes keptDuplicate

    let twoParents =
        attach parentB (ChildNode.reference childC) restored
    let lowParent, highParent =
        if parentA < parentB then parentA, parentB else parentB, parentA
    let droppedLow =
        if lowParent = parentA then
            replaceAll parentA [ ChildNode.owner childD; ChildNode.owner childE ] twoParents
        else
            replaceAll parentB [] twoParents
    Assert.Equal(Some(highParent, 0), Map.tryFind childC droppedLow.parentByChild)
    assertMatchesFromNodes droppedLow

    let loaded =
        List.fold
            (fun graph i ->
                Graph.addDetachedNode
                    (Node.Create(NodeId.New(), text = "loaded " + string i))
                    graph)
            restored
            [ 1..2000 ]
    Assert.Equal(2000, loaded.childMap.Count - restored.childMap.Count)
    let loadedRemoved =
        replaceAll parentA [ ChildNode.owner childC; ChildNode.owner childE ] loaded
    Assert.Equal(None, Map.tryFind childD loadedRemoved.parentByChild)
    assertMatchesFromNodes loadedRemoved

let private fillerCount = 20000
let private branchCount = 40
let private leafCount = 8

let private graphWithLoadedFiller () : Graph =
    List.fold
        (fun graph i ->
            Graph.addDetachedNode
                (Node.Create(NodeId.New(), text = "filler " + string i))
                graph)
        (Graph.create ())
        [ 1..fillerCount ]

let private nestedWarmChange (documentRootId: NodeId) (graph: Graph) : Ev =
    let branches =
        Graph.children graph documentRootId
        |> List.map (fun branch ->
            branch.id, Graph.children graph branch.id)
    let reminted =
        branches
        |> List.map (fun (branchId, leaves) ->
            let fresh = ChildNode.owner (NodeId.New())
            let kept = leaves |> List.skip 1
            branchId, leaves, kept @ [ fresh ], fresh)
    let roots = Graph.children graph documentRootId
    let freshBranch = ChildNode.owner (NodeId.New())
    let keptRoots = roots |> List.skip 1
    { id = EventId.zero
      submissionId = System.Guid.NewGuid()
      authority = Authority "Browser"
      commandName = ""
      body =
        EventBody.Change
            [ for _, _, _, fresh in reminted do
                yield Op.NewNode(fresh.id, "leaf")
              yield Op.NewNode(freshBranch.id, "branch")
              for branchId, leaves, nextLeaves, _ in reminted do
                yield Op.Replace(branchId, leaves, nextLeaves)
              yield Op.Replace(documentRootId, roots, keptRoots @ [ freshBranch ]) ] }

let private applied (state: GraphAtEvent) (event: Ev) : GraphAtEvent =
    match Ev.apply event state with
    | ApplyResult.Changed s -> s
    | ApplyResult.Unchanged s -> s
    | ApplyResult.Invalid(_, msg) -> failwithf "apply failed: %s" msg

[<Fact>]
let ``warm nested parse Replace Change stays responsive`` () =
    let graph0 = graphWithLoadedFiller ()
    Assert.True(graph0.childMap.Count >= fillerCount)
    let graph1, documentRootId = addDetached "warm-file" graph0
    let graph2 = attach Graph.workspacesId (ChildNode.owner documentRootId) graph1
    let branches =
        List.init branchCount (fun _ ->
            ChildNode.owner (NodeId.New()),
            List.init leafCount (fun _ -> ChildNode.owner (NodeId.New())))
    let graph3 =
        branches
        |> List.fold
            (fun graph (branch, leaves) ->
                let graph' =
                    Graph.addDetachedNode
                        (Node.Create(branch.id, text = "branch"))
                        graph
                leaves
                |> List.fold
                    (fun acc leaf ->
                        Graph.addDetachedNode
                            (Node.Create(leaf.id, text = "leaf"))
                            acc)
                    graph')
            graph2
    let graph4 =
        graph3
        |> replaceAll documentRootId (branches |> List.map fst)
    let graph5 =
        branches
        |> List.fold
            (fun graph (branch, leaves) -> replaceAll branch.id leaves graph)
            graph4
    let droppedLeaf = (snd branches.[0]).[0].id
    let droppedBranch = (fst branches.[0]).id
    let state = { graph = graph5; eventId = EventId.zero }
    let warmup = nestedWarmChange documentRootId graph5
    applied state warmup |> ignore
    let change = nestedWarmChange documentRootId graph5
    let sw = Stopwatch.StartNew()
    let result = applied state change
    sw.Stop()
    Assert.Equal(None, Map.tryFind droppedLeaf result.graph.parentByChild)
    Assert.Equal(None, Map.tryFind droppedBranch result.graph.parentByChild)
    Assert.True(result.graph.childMap.Count >= fillerCount)
    assertMatchesFromNodes result.graph
    Assert.True(
        sw.ElapsedMilliseconds < 300L,
        sprintf "applying a warm nested parse Replace Change took %dms" sw.ElapsedMilliseconds)

let private wideChildCount = 5000

type private WideFixture =
    { baseGraph: Graph
      wsId: NodeId
      fileId: NodeId
      oldChildren: ChildNode list
      freshDirectId: NodeId
      freshParseId: NodeId }

let private buildWideFixture () : WideFixture =
    let wsId = NodeId.New()
    let fileId = NodeId.New()
    let ws =
        Node.Create(wsId, text = "ws", name = Filename.Ok "ws",
            owner = Graph.workspacesId, kind = Special Workspace)
    let file =
        Node.Create(fileId, text = "wide.md", name = Filename.Ok "wide.md",
            owner = wsId, kind = Special File)
    let oldChildren =
        List.init wideChildCount (fun _ -> ChildNode.owner (NodeId.New()))
    let graph1 =
        Graph.create ()
        |> Graph.addDetachedNode ws
        |> Graph.addDetachedNode file
        |> attach Graph.workspacesId (ChildNode.owner wsId)
        |> attach wsId (ChildNode.owner fileId)
    let graph2 =
        oldChildren
        |> List.indexed
        |> List.fold
            (fun acc (i, c) ->
                Graph.addDetachedNode
                    (Node.Create(c.id, text = "item " + string i))
                    acc)
            graph1
    let graph3 =
        Graph.replace fileId 0 [] oldChildren graph2 |> requireReplaced
    let baseGraph, freshDirectId = addDetached "fresh-direct" graph3
    { baseGraph = baseGraph
      wsId = wsId
      fileId = fileId
      oldChildren = oldChildren
      freshDirectId = freshDirectId
      freshParseId = NodeId.New() }

let private runWideNonAppendReplace
    (fixture: WideFixture)
    : Graph * Graph * Set<NodeId> =
    let directNext =
        (fixture.oldChildren |> List.tail |> List.rev)
        @ [ ChildNode.owner fixture.freshDirectId ]
    let directGraph =
        Graph.replace
            fixture.fileId 0 fixture.oldChildren directNext fixture.baseGraph
        |> requireReplaced
    let parseNext =
        (fixture.oldChildren |> List.skip 2)
        @ [ ChildNode.owner fixture.freshParseId ]
    let parseOps =
        [ Op.NewNode(fixture.freshParseId, "fresh-parse")
          Op.Replace(fixture.fileId, fixture.oldChildren, parseNext) ]
    let state0 = { graph = fixture.baseGraph; eventId = EventId.zero }
    let nextState, appliedOps =
        match
            ChangeAmendment.applyForGraphOnly
                (EventIdFixtures.storedId 1) "Parse" parseOps state0
        with
        | ApplyResult.Changed next, false, applied -> next, applied
        | result, amended, _ ->
            failwithf "unexpected apply result: %A (amended=%b)" result amended
    let impacted =
        DocumentOpImpact.documentRootsAffectedByOps
            fixture.baseGraph nextState.graph appliedOps []
    directGraph, nextState.graph, impacted

[<Fact>]
let ``large single-parent non-append Replace matches fromNodes and stays responsive`` () =
    let fixture = buildWideFixture ()
    runWideNonAppendReplace fixture |> ignore
    let sw = Stopwatch.StartNew()
    let directGraph, parsedGraph, impacted = runWideNonAppendReplace fixture
    sw.Stop()
    let droppedFirst = fixture.oldChildren.[0].id
    let droppedSecond = fixture.oldChildren.[1].id
    Assert.Equal(None, Map.tryFind droppedFirst directGraph.parentByChild)
    Assert.Equal(None, Map.tryFind droppedFirst directGraph.ownerParentByChild)
    Assert.Equal(
        Some fixture.fileId,
        Map.tryFind fixture.freshDirectId directGraph.ownerParentByChild)
    assertMatchesFromNodes directGraph
    Assert.Equal(None, Map.tryFind droppedSecond parsedGraph.parentByChild)
    Assert.Equal(
        Some fixture.fileId,
        Map.tryFind fixture.freshParseId parsedGraph.ownerParentByChild)
    assertMatchesFromNodes parsedGraph
    Assert.Equal<Set<NodeId>>(
        Set.ofList [ fixture.wsId; fixture.fileId ],
        impacted)
    Assert.True(
        sw.ElapsedMilliseconds < 1500L,
        sprintf "large single-parent non-append Replace took %dms" sw.ElapsedMilliseconds)
