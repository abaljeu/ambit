module GraphOnlyChangeChunksTests

open System
open System.Diagnostics
open System.IO
open Gambol.Shared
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

let private nestedMarkdown (itemCount: int) =
    let items =
        [ 1..itemCount ]
        |> List.map (fun i -> sprintf "- item %d\n  - nested %d" i i)
        |> String.concat "\n"
    "# Title\n\n## Section\n\n" + items + "\n"

let private createdIds (before: Graph) (after: Graph) =
    after.nodes
    |> Map.toList
    |> List.choose (fun (nodeId, _) ->
        if Map.containsKey nodeId before.nodes then None
        else Some nodeId)

let private detachedCreated (before: Graph) (after: Graph) =
    createdIds before after
    |> List.filter (fun nodeId ->
        not (Map.containsKey nodeId after.parentByChild))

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

let private outlineTexts (graph: Graph) (rootId: NodeId) =
    let rec walk nodeId =
        graph.nodes.[nodeId].text
        :: (Graph.children graph nodeId
            |> List.collect (fun child -> walk child.id))
    walk rootId

let private stampOp (graph: Graph) (fileId: NodeId) =
    let node = graph.nodes.[fileId]
    Op.SetUpdateTime(
        fileId,
        node.updateTime,
        node.updateTime.AddSeconds 1.0)

let private hasStamp = function
    | Op.SetUpdateTime _ -> true
    | _ -> false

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
    Assert.Equal<Op list>(ops |> List.filter hasStamp, List.last chunks |> List.filter hasStamp)
    chunks
    |> List.take (chunks.Length - 1)
    |> List.iter (fun chunk -> Assert.False(List.exists hasStamp chunk))
    assertPrefixesAttached graph chunks
    let chunked = applyChunks graph chunks
    let whole = ParseApplyHelpers.applyGraphOnly graph ops
    Assert.Equal<string list>(outlineTexts whole fileId, outlineTexts chunked fileId)
    Assert.Empty(detachedCreated graph chunked)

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
        DocumentParseOps.planApplyArtifact
            current
            fileId
            "note.md"
            rewritten
            (Some first)
        |> requireOk "warm"
    Assert.True(
        warmOps.Length > GraphOnlyChangeChunks.maxOps,
        sprintf "warm fixture produced %d ops" warmOps.Length)
    let chunks =
        GraphOnlyChangeChunks.splitOwnershipComplete current warmOps
    Assert.True(chunks.Length > 1)
    assertPrefixesAttached current chunks
    let chunked = applyChunks current chunks
    let whole = ParseApplyHelpers.applyGraphOnly current warmOps
    Assert.Equal<string list>(
        outlineTexts whole fileId,
        outlineTexts chunked fileId)

[<Fact>]
let ``single-parent sibling list splits into ownership-complete chunks`` () =
    let fileId, graph = stubMarkdownFile ()
    let text =
        [ 1..90 ]
        |> List.map (fun i -> sprintf "- sibling %d" i)
        |> String.concat "\n"
        |> fun body -> body + "\n"
    let ops =
        DocumentColdParse.planApplyCold graph fileId "note.md" text
        |> requireOk "siblings"
    Assert.True(ops.Length > GraphOnlyChangeChunks.maxOps)
    let chunks = GraphOnlyChangeChunks.splitOwnershipComplete graph ops
    Assert.True(chunks.Length > 1)
    assertPrefixesAttached graph chunks
    let chunked = applyChunks graph chunks
    Assert.Equal(90, Graph.children chunked fileId |> List.length)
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
        assertPrefixesAttached graph1 dirChunks
        let dirAfter = applyChunks graph1 dirChunks
        Assert.Equal(90, Graph.children dirAfter wsId |> List.length)
        Assert.Empty(detachedCreated graph1 dirAfter)
    finally
        Directory.Delete(dataDir, true)
