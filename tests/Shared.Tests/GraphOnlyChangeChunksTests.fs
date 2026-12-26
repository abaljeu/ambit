module GraphOnlyChangeChunksTests

open System
open System.Diagnostics
open System.IO
open Gambol.Shared
open ParseChunkTestHelpers
open Xunit

let private dummyOps (count: int) : Op list =
    List.init count (fun i ->
        let id = NodeId.New()
        Op.SetText(id, string i, string (i + 1)))

let private applyOps (graph: Graph) (ops: Op list) : Graph =
    let state =
        { graph = graph
          eventId = EventId.zero }
    ops
    |> List.fold
        (fun s op ->
            match Op.apply op s with
            | ApplyResult.Changed s' -> s'
            | ApplyResult.Unchanged s' -> s'
            | ApplyResult.Invalid(_, msg) -> failwith msg)
        state
    |> fun s -> s.graph

let private stubCreateBatch (fileCount: int) : Graph * Op list =
    let graph0 = Graph.create ()
    let wsId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let graph1 = applyOps graph0 wsOps
    let _, fileOps =
        List.init fileCount id
        |> List.fold
            (fun (graph, acc) i ->
                let name = sprintf "f%03d.txt" i
                let _, ops = FileNodeOps.planCreateOwnedFile graph wsId name
                applyOps graph ops, List.append acc ops)
            (graph1, [])
    graph1, fileOps

[<Fact>]
let ``split empty ops is empty`` () =
    Assert.Empty(GraphOnlyChangeChunks.split [])

[<Fact>]
let ``split at maxOps keeps one chunk`` () =
    let ops = dummyOps GraphOnlyChangeChunks.maxOps
    let chunks = GraphOnlyChangeChunks.split ops
    Assert.Equal(1, chunks.Length)
    Assert.Equal<Op list>(ops, List.concat chunks)

[<Fact>]
let ``split above maxOps yields bounded chunks that concat to the original`` () =
    let extra = 3
    let ops = dummyOps (GraphOnlyChangeChunks.maxOps + extra)
    let chunks = GraphOnlyChangeChunks.split ops
    Assert.Equal(2, chunks.Length)
    Assert.Equal(GraphOnlyChangeChunks.maxOps, chunks.[0].Length)
    Assert.Equal(extra, chunks.[1].Length)
    Assert.Equal<Op list>(ops, List.concat chunks)

[<Fact>]
let ``maxOps stub creates apply well under DbAgent 8s bound`` () =
    let fileCount = GraphOnlyChangeChunks.maxOps / 2
    let graph, ops = stubCreateBatch fileCount
    Assert.True(
        ops.Length <= GraphOnlyChangeChunks.maxOps,
        sprintf "fixture produced %d ops; need a chunk-sized batch" ops.Length)
    Assert.True(ops.Length > 0)
    let state =
        { graph = graph
          eventId = EventId.zero }
    let sw = Stopwatch.StartNew()
    match ChangeAmendment.applyOps ops state with
    | ApplyResult.Invalid(_, msg), _, _ -> failwith msg
    | _, _, _ -> ()
    sw.Stop()
    Assert.True(
        sw.ElapsedMilliseconds < 2000L,
        sprintf
            "applying %d stub ops took %dms (DbAgent bound is 8000ms)"
            ops.Length
            sw.ElapsedMilliseconds)

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err -> failwith $"{label}: {err}"

let private stubMarkdownFile () =
    let graph0 = Graph.create ()
    let wsId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let graph1 = ParseApplyHelpers.applyGraphOnly graph0 wsOps
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile graph1 wsId "note.md"
    fileId, ParseApplyHelpers.applyGraphOnly graph1 fileOps

let private applyChunks (graph: Graph) (chunks: Op list list) =
    chunks
    |> List.fold ParseApplyHelpers.applyGraphOnly graph

let private assertPrefixesAttached
    (graph: Graph)
    (chunks: Op list list)
    =
    chunks
    |> List.scan ParseApplyHelpers.applyGraphOnly graph
    |> List.iter (fun after ->
        Assert.Empty(detachedCreated graph after))

let private assertChunkBounds (chunks: Op list list) =
    chunks
    |> List.iter (fun chunk ->
        Assert.True(
            chunk.Length <= GraphOnlyChangeChunks.maxOps,
            sprintf "chunk had %d ops (maxOps=%d)" chunk.Length GraphOnlyChangeChunks.maxOps))

let private stampOp (graph: Graph) (fileId: NodeId) =
    let node = graph.nodes.[fileId]
    Op.SetUpdateTime(
        fileId,
        node.updateTime,
        node.updateTime.AddSeconds 1.0)

let private hasStamp = function
    | Op.SetUpdateTime _ -> true
    | _ -> false

let private assertFinalStampNonStandalone (ops: Op list) (chunks: Op list list) =
    let expectedStamps = ops |> List.filter hasStamp
    let lastChunk = List.last chunks
    Assert.Equal<Op list>(expectedStamps, lastChunk |> List.filter hasStamp)
    Assert.True(
        lastChunk |> List.exists (fun op -> not (hasStamp op)),
        "final chunk must not contain only SetUpdateTime")
    chunks
    |> List.take (chunks.Length - 1)
    |> List.iter (fun chunk -> Assert.False(List.exists hasStamp chunk))

let private assertSurvivingExistingOwned
    (before: Graph)
    (whole: Graph)
    (chunks: Op list list)
    =
    let surviving =
        before.ownerParentByChild
        |> Map.toList
        |> List.choose (fun (id, _) ->
            if Map.containsKey id whole.ownerParentByChild then Some id else None)
    chunks
    |> List.scan ParseApplyHelpers.applyGraphOnly before
    |> List.iter (fun after ->
        surviving
        |> List.iter (fun id ->
            Assert.True(
                Map.containsKey id after.ownerParentByChild,
                sprintf "existing node %A detached mid-post" id)))

let private padSetTextOps (count: int) (nodeId: NodeId) (startText: string) =
    [ 1..count ]
    |> List.fold
        (fun (prev, accRev) i ->
            let next = sprintf "%s-%d" startText i
            next, Op.SetText(nodeId, prev, next) :: accRev)
        (startText, [])
    |> snd
    |> List.rev

let private assertWarmReparents () =
    let fileId, graph0 = stubMarkdownFile ()
    let pA, pB, pMid, pDesc, moved1, moved2, movedToNew =
        NodeId.New(), NodeId.New(), NodeId.New(), NodeId.New(),
        NodeId.New(), NodeId.New(), NodeId.New()
    let seedOps =
        [ Op.NewNode(pA, "A")
          Op.NewNode(pB, "B")
          Op.NewNode(pMid, "Mid")
          Op.NewNode(pDesc, "Desc")
          Op.NewNode(moved1, "m1")
          Op.NewNode(moved2, "m2")
          Op.NewNode(movedToNew, "mNew")
          Op.Replace(fileId, [], [ ChildNode.owner pA; ChildNode.owner pB ])
          Op.Replace(
              pA,
              [],
              [ ChildNode.owner moved1
                ChildNode.owner pMid
                ChildNode.owner movedToNew ])
          Op.Replace(pMid, [], [ ChildNode.owner pDesc ])
          Op.Replace(pB, [], [ ChildNode.owner moved2 ]) ]
    let graph = ParseApplyHelpers.applyGraphOnly graph0 seedOps
    let brandNewParent = NodeId.New()
    let brandNewLeaf = NodeId.New()
    let pad = padSetTextOps (GraphOnlyChangeChunks.maxOps + 5) pMid "Mid"
    let ops =
        [ Op.NewNode(brandNewParent, "newParent")
          Op.NewNode(brandNewLeaf, "newLeaf") ]
        @ pad
        @ [ Op.Replace(
                pB,
                [ ChildNode.owner moved2 ],
                [ ChildNode.owner moved1; ChildNode.owner brandNewParent ])
            Op.Replace(
                pA,
                [ ChildNode.owner moved1
                  ChildNode.owner pMid
                  ChildNode.owner movedToNew ],
                [ ChildNode.owner pMid; ChildNode.owner moved2 ])
            Op.Replace(pDesc, [], [ ChildNode.owner brandNewLeaf ])
            Op.Replace(brandNewParent, [], [ ChildNode.owner movedToNew ]) ]
    let chunks = GraphOnlyChangeChunks.splitOwnershipComplete graph ops
    Assert.True(chunks.Length > 1)
    assertChunkBounds chunks
    let whole = ParseApplyHelpers.applyGraphOnly graph ops
    assertPrefixesAttached graph chunks
    assertSurvivingExistingOwned graph whole chunks
    let chunked = applyChunks graph chunks
    Assert.Equal<string list>(outlineTexts whole fileId, outlineTexts chunked fileId)

let private assertPromoteDeleteAndRefBeforeOwner () =
    let fileId, graph0 = stubMarkdownFile ()
    let otherId, promotedId = NodeId.New(), NodeId.New()
    let seedOps =
        [ Op.NewNode(otherId, "other")
          Op.NewNode(promotedId, "promoted")
          Op.Replace(fileId, [], [ ChildNode.owner otherId; ChildNode.owner promotedId ])
          Op.Replace(otherId, [], [ ChildNode.reference promotedId ]) ]
    let graph = ParseApplyHelpers.applyGraphOnly graph0 seedOps
    let pad = padSetTextOps GraphOnlyChangeChunks.maxOps otherId "other"
    let deleteOps =
        ViewModelDeleteOps.planDeleteDroppedOwnedMany
            graph
            (Map.ofList [ fileId, Set.ofList [ promotedId ] ])
    let newOwned = NodeId.New()
    let ops =
        pad
        @ deleteOps
        @ [ Op.NewNode(newOwned, "ownedLater")
            Op.Replace(
                otherId,
                [ ChildNode.owner promotedId ],
                [ ChildNode.owner promotedId; ChildNode.reference newOwned ])
            Op.Replace(
                fileId,
                [ ChildNode.owner otherId ],
                [ ChildNode.owner otherId; ChildNode.owner newOwned ]) ]
    let chunks = GraphOnlyChangeChunks.splitOwnershipComplete graph ops
    Assert.True(chunks.Length > 1)
    assertChunkBounds chunks
    let whole = ParseApplyHelpers.applyGraphOnly graph ops
    assertPrefixesAttached graph chunks
    assertSurvivingExistingOwned graph whole chunks
    let chunked = applyChunks graph chunks
    Assert.Equal<string list>(outlineTexts whole fileId, outlineTexts chunked fileId)

[<Fact>]
let ``ownership-complete parse chunks attach every new node before maxOps`` () =
    let fileId, graph = stubMarkdownFile ()
    let text = nestedMarkdown 40
    let parseOps =
        DocumentColdParse.planApplyCold graph fileId "note.md" text
        |> requireOk "cold parse"
    let ops = parseOps @ [ stampOp graph fileId ]
    Assert.True(
        ops.Length > GraphOnlyChangeChunks.maxOps,
        sprintf "fixture produced %d ops" ops.Length)
    let chunks = GraphOnlyChangeChunks.splitOwnershipComplete graph ops
    Assert.True(chunks.Length > 1)
    assertChunkBounds chunks
    assertFinalStampNonStandalone ops chunks
    assertPrefixesAttached graph chunks
    let chunked = applyChunks graph chunks
    let whole = ParseApplyHelpers.applyGraphOnly graph ops
    Assert.Equal<string list>(outlineTexts whole fileId, outlineTexts chunked fileId)
    Assert.Empty(detachedCreated graph chunked)
    let exactBoundaryOps =
        padSetTextOps GraphOnlyChangeChunks.maxOps fileId graph.nodes.[fileId].text
        @ [ stampOp graph fileId ]
    let boundaryChunks = GraphOnlyChangeChunks.splitOwnershipComplete graph exactBoundaryOps
    Assert.True(boundaryChunks.Length > 1)
    assertChunkBounds boundaryChunks
    assertFinalStampNonStandalone exactBoundaryOps boundaryChunks

[<Fact>]
let ``warm parse ops chunk prefixes stay valid and match unchunked graph`` () =
    let fileId, graph0 = stubMarkdownFile ()
    let first = nestedMarkdown 50
    let coldOps =
        DocumentColdParse.planApplyCold graph0 fileId "note.md" first
        |> requireOk "cold"
    let parsed = ParseApplyHelpers.applyGraphOnly graph0 coldOps
    let current = ParseApplyHelpers.applyNodeParsed parsed fileId
    let rewritten =
        "# Title changed\n\n## Section\n\n"
        + ([ 1..50 ]
           |> List.map (fun i ->
               if i % 4 = 0 then sprintf "- kept %d" i
               elif i % 4 = 1 then sprintf "- rewritten %d" i
               else sprintf "- item %d\n  - nested changed %d" i i)
           |> String.concat "\n")
        + "\n- brand new\n  - child\n- another new\n"
    let warmOps =
        (DocumentParseOps.planApplyArtifact
            current
            fileId
            "note.md"
            rewritten
            (Some first)
         |> requireOk "warm")
        @ [ stampOp current fileId ]
    Assert.True(
        warmOps.Length > GraphOnlyChangeChunks.maxOps,
        sprintf "warm fixture produced %d ops" warmOps.Length)
    let chunks =
        GraphOnlyChangeChunks.splitOwnershipComplete current warmOps
    Assert.True(chunks.Length > 1)
    assertChunkBounds chunks
    assertFinalStampNonStandalone warmOps chunks
    let whole = ParseApplyHelpers.applyGraphOnly current warmOps
    assertPrefixesAttached current chunks
    assertSurvivingExistingOwned current whole chunks
    let chunked = applyChunks current chunks
    Assert.Equal<string list>(
        outlineTexts whole fileId,
        outlineTexts chunked fileId)
    assertWarmReparents ()
    assertPromoteDeleteAndRefBeforeOwner ()

[<Fact>]
let ``single-parent sibling list splits into ownership-complete chunks`` () =
    let fileId, graph = stubMarkdownFile ()
    let text =
        [ 1..500 ]
        |> List.map (fun i -> sprintf "- sibling %d" i)
        |> String.concat "\n"
        |> fun body -> body + "\n"
    let ops =
        DocumentColdParse.planApplyCold graph fileId "note.md" text
        |> requireOk "siblings"
    Assert.True(ops.Length > GraphOnlyChangeChunks.maxOps)
    let chunks = GraphOnlyChangeChunks.splitOwnershipComplete graph ops
    Assert.True(chunks.Length > 1)
    assertChunkBounds chunks
    Assert.True(
        replaceCount chunks <= chunks.Length,
        sprintf
            "expected batched Replaces <= %d chunks, got %d"
            chunks.Length
            (replaceCount chunks))
    assertPrefixesAttached graph chunks
    let chunked = applyChunks graph chunks
    Assert.Equal(500, Graph.children chunked fileId |> List.length)
    Assert.Empty(detachedCreated graph chunked)
    let whole = ParseApplyHelpers.applyGraphOnly graph ops
    Assert.Equal<string list>(
        outlineTexts whole fileId,
        outlineTexts chunked fileId)
    let dataDir =
        Path.Combine(
            Path.GetTempPath(),
            "gambol-chunk-dir-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory dataDir |> ignore
    try
        let homeDir = Path.Combine(dataDir, "home")
        Directory.CreateDirectory homeDir |> ignore
        [ 1..90 ]
        |> List.iter (fun i ->
            File.WriteAllText(
                Path.Combine(homeDir, sprintf "f%03d.txt" i),
                "x"))
        [ 1..15 ]
        |> List.iter (fun i ->
            Directory.CreateDirectory(
                Path.Combine(homeDir, sprintf "d%02d" i))
            |> ignore)
        let graph0 = Graph.create ()
        let wsId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
        let graph1 = ParseApplyHelpers.applyGraphOnly graph0 wsOps
        let planned =
            DirectoryReconcile.planDirectoryReconcile
                { dataDir = dataDir
                  graph = graph1
                  directoryId = wsId
                  discover =
                    fun full ->
                        Directory.EnumerateFileSystemEntries full
                        |> Seq.map Path.GetFileName
                        |> Seq.toList
                        |> Ok }
            |> requireOk "directory"
        Assert.True(planned.ops.Length > GraphOnlyChangeChunks.maxOps)
        let dirChunks =
            GraphOnlyChangeChunks.splitOwnershipComplete graph1 planned.ops
        Assert.True(dirChunks.Length > 1)
        assertChunkBounds dirChunks
        Assert.True(
            replaceCount dirChunks <= dirChunks.Length,
            sprintf
                "expected batched dir Replaces <= %d chunks, got %d"
                dirChunks.Length
                (replaceCount dirChunks))
        assertPrefixesAttached graph1 dirChunks
        let dirAfter = applyChunks graph1 dirChunks
        Assert.Equal(105, Graph.children dirAfter wsId |> List.length)
        Assert.Empty(detachedCreated graph1 dirAfter)
    finally
        Directory.Delete(dataDir, true)
