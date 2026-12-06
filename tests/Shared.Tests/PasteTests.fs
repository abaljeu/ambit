module Gambol.Shared.Tests.PasteTests

open System
open Xunit
open Gambol.Shared
open Gambol.Shared.Paste
open Gambol.Shared.ViewModel
open GraphChildMapHelpers

let private nl = Environment.NewLine
let private owned = ChildNode.owners

let private requireOk label = function
    | Ok v -> v
    | Error (e: string) -> failwith $"{label}: {e}"

/// Build graph: root → ids in order.
let private buildFlat (texts: string list) : Graph * NodeId list =
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes texts g0
    let g2 = Graph.replace g1.root 0 [] (owned ids) g1 |> requireOk "buildFlat"
    g2, ids

/// Build graph: root → [parentText → childTexts].
let private buildNested (parentText: string) (childTexts: string list) : Graph * NodeId * NodeId list =
    let g0 = Graph.create ()
    let g1, parentIds = ModelBuilder.createNodes [parentText] g0
    let parentId = parentIds.[0]
    let g2, childIds = ModelBuilder.createNodes childTexts g1
    let g3 = Graph.replace g2.root 0 [] (owned [parentId]) g2 |> requireOk "buildNested.root"
    let g4 = Graph.replace parentId 0 [] (owned childIds) g3 |> requireOk "buildNested.parent"
    g4, parentId, childIds

/// Find the instanceId of the first SiteEntry whose nodeId matches.
let private findInstanceId (nodeId: NodeId) (siteMap: SiteMap) : SiteId =
    siteMap.entries
    |> Map.tryPick (fun instId e -> if e.nodeId = nodeId then Some instId else None)
    |> Option.defaultWith (fun () -> failwith $"instanceId not found for {nodeId}")

// ---------------------------------------------------------------------------
// serializeSubtree
// ---------------------------------------------------------------------------

[<Fact>]
let ``serializeSubtree single node no children`` () =
    let graph, ids = buildFlat ["hello"]
    let id = ids.[0]
    let siteMap, _ = buildSiteMap graph
    let result = serializeSubtree graph siteMap [id]
    Assert.Equal("hello" + nl, result)

[<Fact>]
let ``serializeSubtree two sibling nodes`` () =
    let graph, ids = buildFlat ["alpha"; "beta"]
    let siteMap, _ = buildSiteMap graph
    let result = serializeSubtree graph siteMap ids
    Assert.Equal("alpha" + nl + "beta" + nl, result)

[<Fact>]
let ``serializeSubtree node with collapsed children omits children`` () =
    let graph, parentId, _childIds = buildNested "parent" ["child1"; "child2"]
    let siteMap, _ = buildSiteMap graph
    // parent is collapsed by default
    let result = serializeSubtree graph siteMap [parentId]
    Assert.Equal("parent" + nl, result)

[<Fact>]
let ``serializeSubtree node with expanded children includes children`` () =
    let graph, parentId, _childIds = buildNested "parent" ["child1"; "child2"]
    let siteMap, nextId = buildSiteMap graph
    let parentInstanceId = findInstanceId parentId siteMap
    let siteMap', _ = expandEntry parentInstanceId graph siteMap nextId
    let result = serializeSubtree graph siteMap' [parentId]
    Assert.Equal("parent" + nl + "\tchild1" + nl + "\tchild2" + nl, result)

[<Fact>]
let ``serializeSubtree multi-level expanded`` () =
    // root → a → b → c
    let g0 = Graph.create ()
    let g1, abcIds = ModelBuilder.createNodes ["a"; "b"; "c"] g0
    let aId, bId, cId = abcIds.[0], abcIds.[1], abcIds.[2]
    let g2 = Graph.replace g1.root 0 [] (owned [aId]) g1 |> requireOk "root"
    let g3 = Graph.replace aId 0 [] (owned [bId]) g2 |> requireOk "a"
    let g4 = Graph.replace bId 0 [] (owned [cId]) g3 |> requireOk "b"
    let siteMap, nextId = buildSiteMap g4
    // Expand a, then b (b becomes visible as a child of a after expanding a)
    let aInst = findInstanceId aId siteMap
    let siteMap', nextId' = expandEntry aInst g4 siteMap nextId
    let bInst = findInstanceId bId siteMap'
    let siteMap'', _ = expandEntry bInst g4 siteMap' nextId'
    let result = serializeSubtree g4 siteMap'' [aId]
    Assert.Equal("a" + nl + "\tb" + nl + "\t\tc" + nl, result)

[<Fact>]
let ``serializeSubtree partial expand: only expanded level included`` () =
    // root → a → b → c; expand a but not b
    let g0 = Graph.create ()
    let g1, abcIds = ModelBuilder.createNodes ["a"; "b"; "c"] g0
    let aId, bId, cId = abcIds.[0], abcIds.[1], abcIds.[2]
    let g2 = Graph.replace g1.root 0 [] (owned [aId]) g1 |> requireOk "root"
    let g3 = Graph.replace aId 0 [] (owned [bId]) g2 |> requireOk "a"
    let g4 = Graph.replace bId 0 [] (owned [cId]) g3 |> requireOk "b"
    let siteMap, nextId = buildSiteMap g4
    let aInst = findInstanceId aId siteMap
    let siteMap', _ = expandEntry aInst g4 siteMap nextId  // expand a only
    let result = serializeSubtree g4 siteMap' [aId]
    // b is collapsed → c not included
    Assert.Equal("a" + nl + "\tb" + nl, result)

// ---------------------------------------------------------------------------
// collectSubtree
// ---------------------------------------------------------------------------

[<Fact>]
let ``collectSubtree single node no children`` () =
    let graph, ids = buildFlat ["x"]
    let id = ids.[0]
    let siteMap, _ = buildSiteMap graph
    let cb = collectSubtree graph siteMap (owned [id])
    Assert.Equal<NodeId list>([id], cb.topLevelIds)
    Assert.Equal(1, cb.nodes.Count)
    Assert.Equal("x", cb.nodes.[id].text)
    Assert.Empty(cb.childMap.[id])

[<Fact>]
let ``collectSubtree collapsed node excludes children`` () =
    let graph, parentId, _childIds = buildNested "p" ["c1"; "c2"]
    let siteMap, _ = buildSiteMap graph
    // parent collapsed (default)
    let cb = collectSubtree graph siteMap (owned [parentId])
    Assert.Equal<NodeId list>([parentId], cb.topLevelIds)
    Assert.Equal(1, cb.nodes.Count)
    Assert.Empty(cb.childMap.[parentId])

[<Fact>]
let ``collectSubtree expanded node includes children`` () =
    let graph, parentId, childIds = buildNested "p" ["c1"; "c2"]
    let siteMap, nextId = buildSiteMap graph
    let parentInst = findInstanceId parentId siteMap
    let siteMap', _ = expandEntry parentInst graph siteMap nextId
    let cb = collectSubtree graph siteMap' (owned [parentId])
    Assert.Equal<NodeId list>([parentId], cb.topLevelIds)
    Assert.Equal(3, cb.nodes.Count)  // parent + 2 children
    Assert.Equal<NodeId list>(
        childIds,
        cb.childMap.[parentId] |> List.map (fun child -> child.id))
    for cid in childIds do
        Assert.True(cb.nodes.ContainsKey cid)

[<Fact>]
let ``collectSubtree multiple top-level nodes`` () =
    let graph, ids = buildFlat ["a"; "b"; "c"]
    let siteMap, _ = buildSiteMap graph
    let cb = collectSubtree graph siteMap (owned ids)
    Assert.Equal<NodeId list>(ids, cb.topLevelIds |> List.ofSeq)
    Assert.Equal(3, cb.nodes.Count)

// ---------------------------------------------------------------------------
// buildPasteOpsFromClipboard
// ---------------------------------------------------------------------------

let private applyOps (ops: Op list) (graph: Graph) : Graph =
    ops |> List.fold (fun g op ->
        let state = { graph = g; eventId = EventId.zero }
        match Op.apply op state with
        | ApplyResult.Changed s -> s.graph
        | _ -> failwith "op failed") graph

[<Fact>]
let ``buildPasteOpsFromClipboard single node gets fresh id and same text`` () =
    let oldId = NodeId.New()
    let cb =
        { topLevelIds = [oldId]
          nodes =
            Map.ofList
                [ oldId,
                  Node.Create(oldId, text = "hello") ]
          childMap = Map.ofList [ oldId, [] ] }
    let newTopIds, ops = buildPasteOpsFromClipboard cb
    Assert.Equal(1, newTopIds.Length)
    Assert.NotEqual(oldId, newTopIds.[0])
    let graph = applyOps ops (Graph.create ())
    let newNode = graph.nodes.[newTopIds.[0]]
    Assert.Equal("hello", newNode.text)
    Assert.Empty(Graph.children graph newTopIds.[0])

[<Fact>]
let ``buildPasteOpsFromClipboard remaps parent-child relationship`` () =
    let aId = NodeId.New()
    let bId = NodeId.New()
    let cb =
        { topLevelIds = [aId]
          nodes =
            (Map.ofList
                [ aId, Node.Create(aId, text = "a")
                  bId, Node.Create(bId, text = "b") ])
          childMap = Map.ofList [ aId, owned [ bId ]; bId, [] ] }
    let newTopIds, ops = buildPasteOpsFromClipboard cb
    let graph = applyOps ops (Graph.create ())
    let newAId = newTopIds.[0]
    Assert.NotEqual(aId, newAId)
    let newANode = graph.nodes.[newAId]
    Assert.Equal("a", newANode.text)
    Assert.Equal(1, (Graph.children graph newAId).Length)
    let newBId = (Graph.children graph newAId).[0].id
    Assert.NotEqual(bId, newBId)
    let newBNode = graph.nodes.[newBId]
    Assert.Equal("b", newBNode.text)

[<Fact>]
let ``buildPasteOpsFromClipboard multiple top-level nodes`` () =
    let id1 = NodeId.New()
    let id2 = NodeId.New()
    let cb =
        { topLevelIds = [id1; id2]
          nodes =
            (Map.ofList
                [ id1, Node.Create(id1, text = "x")
                  id2, Node.Create(id2, text = "y") ])
          childMap = Map.ofList [ (id1, []); (id2, []) ] }
    let newTopIds, ops = buildPasteOpsFromClipboard cb
    Assert.Equal(2, newTopIds.Length)
    Assert.NotEqual(id1, newTopIds.[0])
    Assert.NotEqual(id2, newTopIds.[1])
    let graph = applyOps ops (Graph.create ())
    Assert.Equal("x", graph.nodes.[newTopIds.[0]].text)
    Assert.Equal("y", graph.nodes.[newTopIds.[1]].text)

[<Fact>]
let ``buildPasteOpsFromClipboard all old ids absent from new graph keys`` () =
    let oldId = NodeId.New()
    let cb =
        { topLevelIds = [oldId]
          nodes =
            Map.ofList
                [ oldId,
                  Node.Create(oldId, text = "z") ]
          childMap = Map.ofList [ oldId, [] ] }
    let _, ops = buildPasteOpsFromClipboard cb
    let graph = applyOps ops (Graph.create ())
    Assert.False(graph.nodes.ContainsKey oldId)

[<Fact>]
let ``Copy does nothing when the selected row Header is absent`` () =
    let id = NodeId.New()
    let graph =
        Graph.create ()
        |> addUnder Graph.rootId (Node.Create(id, text = "gone"))
        |> absentUnloaded id
    Assert.False(graph.nodes.ContainsKey id)
    Assert.True(CommandRequest.anyNodeHeaderIsAbsent graph [id])
    let siteMap, _ = buildSiteMap (Graph.create ())
    Assert.Equal("", serializeSubtree graph siteMap [id])

[<Fact>]
let ``plain one-line paste leaves the caret at the end of the pasted text`` () =
    let node = "hello world"
    let caret = 6
    let pasted = "there"
    let merged = node.Substring(0, caret) + pasted + node.Substring(caret)
    let place =
        placeAfterPaste (
            PasteAfterRequest.OneLine(caret, pasted.Length, merged.Length))
    match place with
    | PasteAfter.EditFocus (EditCaret.Utf16Index index) ->
        Assert.Equal(caret + pasted.Length, index)
        Assert.True(index < merged.Length, "suffix after the paste stays after the caret")
    | _ -> failwith "expected a caret on the edited node"

[<Fact>]
let ``paste that creates several nodes leaves the caret at the end of the last node`` () =
    let texts = [ "alpha"; "beta"; "gamma" ]
    match placeAfterPaste (PasteAfterRequest.CreatedTexts texts) with
    | PasteAfter.EditLastCreated (index, EditCaret.Utf16Index caret) ->
        Assert.Equal(texts.Length - 1, index)
        Assert.Equal("gamma".Length, caret)
    | _ -> failwith "expected the caret on the last created node"

[<Fact>]
let ``select-mode paste focuses the node after the pasted nodes`` () =
    match placeAfterPaste (PasteAfterRequest.Select(1, 2, 5)) with
    | PasteAfter.SelectNode (start, endd, focus) ->
        Assert.Equal(3, start)
        Assert.Equal(4, endd)
        Assert.Equal(3, focus)
    | _ -> failwith "expected the node after the pasted nodes"
    match placeAfterPaste (PasteAfterRequest.Select(1, 2, 3)) with
    | PasteAfter.SelectNode (start, endd, focus) ->
        Assert.Equal(2, start)
        Assert.Equal(3, endd)
        Assert.Equal(2, focus)
    | _ -> failwith "expected the last pasted node when the paste ends the parent"

[<Fact>]
let ``Cut does nothing when the selected row Header is absent`` () =
    let id = NodeId.New()
    let graph =
        Graph.create ()
        |> addUnder Graph.rootId (Node.Create(id, text = "gone"))
        |> absentUnloaded id
    Assert.False(graph.nodes.ContainsKey id)
    Assert.True(CommandRequest.anyNodeHeaderIsAbsent graph [id])
    let siteMap, _ = buildSiteMap graph
    let clip = collectSubtree graph siteMap [ ChildNode.owner id ]
    Assert.Empty(clip.topLevelIds)
    Assert.Empty(clip.nodes)
    Assert.Empty(clip.childMap)
