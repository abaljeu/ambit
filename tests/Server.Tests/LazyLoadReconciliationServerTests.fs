module Gambol.Server.Tests.LazyLoadReconciliationServerTests

open System
open System.IO
open System.Net
open System.Net.Http
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.Shared
open Gambol.Server.Tests.TestBackend

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err -> failwith $"{label}: {err}"

let private gitOnPath () = DesktopGit.isAvailable()

let private writeAndCommit
    (root: string)
    (relativePath: string)
    (content: string)
    (message: string)
    =
    let path = Path.Combine(root, relativePath)
    Directory.CreateDirectory(Path.GetDirectoryName(path)) |> ignore
    File.WriteAllText(path, content)
    WorkspaceGit.commitAll root message None |> requireOk "commit" |> ignore

let private newRepo () =
    let root = Path.Combine(newTempDir (), "home")
    WorkspaceGit.ensureInit root |> requireOk "init"
    root

[<SkippableFact>]
let ``addedPathsBetween handles initial push and later additions`` () =
    Skip.IfNot(gitOnPath (), "git unavailable")
    let root = newRepo ()
    writeAndCommit root "src/main.fs" "one" "initial"
    writeAndCommit root "README.md" "readme" "initial-readme"
    let firstHead = WorkspaceGit.tryHead root |> requireOk "first head" |> Option.get
    let initial = WorkspaceGit.addedPathsBetween root None firstHead |> requireOk "initial diff"
    Assert.Equal<string list>([ "README.md"; "src/main.fs" ], initial |> List.sort)
    File.WriteAllText(Path.Combine(root, "README.md"), "changed")
    writeAndCommit root "src/lib.fs" "two" "second"
    let secondHead = WorkspaceGit.tryHead root |> requireOk "second head" |> Option.get
    let later =
        WorkspaceGit.addedPathsBetween root (Some firstHead) secondHead
        |> requireOk "later diff"
    Assert.Equal<string list>([ "src/lib.fs" ], later)

[<Fact>]
let ``latest diagnostics GET returns failures once then empty`` () =
    LazyLoadReconciliationDiagnostics.set
        "home"
        [ { path = "bad.txt"; message = "boom" } ]
    let tempDir = newTempDir ()
    use client = createClientForDir tempDir
    let first =
        client.GetAsync("/ambit/workspace/reconciliation/latest?workspace=home")
        |> Async.AwaitTask
        |> Async.RunSynchronously
    Assert.Equal(System.Net.HttpStatusCode.OK, first.StatusCode)
    let firstBody =
        first.Content.ReadAsStringAsync()
        |> Async.AwaitTask
        |> Async.RunSynchronously
    Assert.Contains("bad.txt", firstBody)
    Assert.Contains("boom", firstBody)
    let second =
        client.GetAsync("/ambit/workspace/reconciliation/latest?workspace=home")
        |> Async.AwaitTask
        |> Async.RunSynchronously
    Assert.Equal(System.Net.HttpStatusCode.OK, second.StatusCode)
    let secondBody =
        second.Content.ReadAsStringAsync()
        |> Async.AwaitTask
        |> Async.RunSynchronously
    Assert.Equal("""{"failures":[]}""", secondBody)

let private postWorkspace (fileAgent: MailboxHost) (label: string) =
    let workspaceId, ops = FileNodeOps.planCreateWorkspace (Graph.create ()) label
    let event =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    CoreDoor.postEvents (admittedChanges fileAgent) [ event ]
    |> Async.RunSynchronously
    |> requireOk "workspace"
    |> ignore
    workspaceId

let private postOps (fileAgent: MailboxHost) (_revision: int) (ops: Op list) =
    let event =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    CoreDoor.postEvents (admittedChanges fileAgent) [ event ]
    |> Async.RunSynchronously
    |> requireOk "ops"
    |> ignore

let private readGraph (fileAgent: MailboxHost) =
    CoreMailboxApi.graphAtEvent fileAgent
    |> Async.RunSynchronously
    |> requireOk "state"
    |> fun state -> state.graph

/// Current is the state Notice.NodeParsed writes.
let private markCurrent (fileAgent: MailboxHost) (nodeId: NodeId) =
    CoreMailboxApi.postNotice fileAgent (Notice.NodeParsed nodeId)
    readGraph fileAgent |> ignore

[<Fact>]
let ``git pull marks received files at any depth and does not discover`` () =
    let tempDir = newTempDir ()
    let fileAgent, handle = createAdmittedFile tempDir
    let workspaceId = postWorkspace fileAgent "home"
    let graph1 = readGraph fileAgent
    let topId, topOps =
        FileNodeOps.planCreateOwnedFile graph1 workspaceId "top.txt"
    postOps fileAgent 1 topOps
    markCurrent fileAgent topId
    let graph2 = readGraph fileAgent
    let docsId, docsOps =
        FileNodeOps.planCreateOwnedDirectory graph2 workspaceId "docs"
    postOps fileAgent 2 docsOps
    markCurrent fileAgent docsId
    let graph3 = readGraph fileAgent
    let nestedId, nestedOps =
        FileNodeOps.planCreateOwnedFile graph3 docsId "nested.txt"
    postOps fileAgent 3 nestedOps
    markCurrent fileAgent nestedId
    let home = Path.Combine(tempDir, "home")
    let docs = Path.Combine(home, "docs")
    Directory.CreateDirectory(docs) |> ignore
    File.WriteAllText(Path.Combine(home, "top.txt"), "top")
    File.WriteAllText(Path.Combine(home, "other.txt"), "not on the list")
    File.WriteAllText(Path.Combine(docs, "nested.txt"), "nested")
    File.WriteAllText(Path.Combine(docs, ".amb"), "outline")
    LazyLoadReconciliationServer.reconcileReceivedFiles
        { handle = handle
          dataDir = tempDir
          workspaceLabel = "home" }
        [ LazyLoadReconciliation.Modified "top.txt"
          LazyLoadReconciliation.Modified "docs/nested.txt"
          LazyLoadReconciliation.Modified "docs/.amb" ]
    |> Async.RunSynchronously
    |> requireOk "pull"
    |> ignore
    let graph = readGraph fileAgent
    Assert.Equal(Unparsed, graph.nodes.[topId].documentState.AsEnum)
    Assert.Equal(Unparsed, graph.nodes.[nestedId].documentState.AsEnum)
    Assert.Equal(Current, graph.nodes.[docsId].documentState.AsEnum)
    let names =
        Graph.children graph workspaceId
        |> List.choose (fun child -> Filename.tryValue graph.nodes.[child.id].name)
        |> List.sort
    Assert.Equal<string list>([ "docs"; "top.txt" ], names)
    let members =
        DocumentPersistPath.discoverImmediateMembers home
        |> requireOk "one-level walk"
    Assert.DoesNotContain("docs/nested.txt", members)
    Assert.Contains("docs", members)
    CoreMailboxApi.dispose fileAgent

[<Fact>]
let ``git pull add marks the containing directory Unparsed`` () =
    let tempDir = newTempDir ()
    let fileAgent, handle = createAdmittedFile tempDir
    let workspaceId = postWorkspace fileAgent "home"
    let graph1 = readGraph fileAgent
    let docsId, docsOps =
        FileNodeOps.planCreateOwnedDirectory graph1 workspaceId "docs"
    postOps fileAgent 1 docsOps
    markCurrent fileAgent docsId
    let graph2 = readGraph fileAgent
    let keepId, keepOps =
        FileNodeOps.planCreateOwnedFile graph2 docsId "keep.txt"
    postOps fileAgent 2 keepOps
    markCurrent fileAgent keepId
    let home = Path.Combine(tempDir, "home")
    let docs = Path.Combine(home, "docs")
    Directory.CreateDirectory(docs) |> ignore
    File.WriteAllText(Path.Combine(docs, "keep.txt"), "keep")
    File.WriteAllText(Path.Combine(docs, "extra.txt"), "extra")
    File.WriteAllText(Path.Combine(home, "other.txt"), "not on the list")
    LazyLoadReconciliationServer.reconcileReceivedFiles
        { handle = handle
          dataDir = tempDir
          workspaceLabel = "home" }
        [ LazyLoadReconciliation.Added "docs/extra.txt" ]
    |> Async.RunSynchronously
    |> requireOk "pull"
    |> ignore
    let graph = readGraph fileAgent
    let names =
        Graph.children graph workspaceId
        |> List.choose (fun child -> Filename.tryValue graph.nodes.[child.id].name)
        |> List.sort
    Assert.Equal<string list>([ "docs" ], names)
    CoreMailboxApi.dispose fileAgent

let private applyAll (graph: Graph) (ops: Op list) =
    ops
    |> List.fold (fun state op ->
        match Op.apply op state with
        | ApplyResult.Changed next
        | ApplyResult.Unchanged next -> next
        | ApplyResult.Invalid(_, message) -> failwith message)
        { graph = graph; eventId = EventId.zero }
    |> fun state -> state.graph

[<Fact>]
let ``post-pull paces between two Change orders`` () =
    let _, ops = FileNodeOps.planCreateWorkspace (Graph.create ()) "home"
    let graph = applyAll (Graph.create ()) ops
    let paths =
        [ 0 .. 89 ]
        |> List.map (fun index ->
            LazyLoadReconciliation.Added $"f{index}.txt")
    let steps = ResizeArray<string>()
    let changes =
        { postChanges = fun _ -> async.Return (Ok ())
          graphAtEvent =
            fun () ->
                async.Return (Ok { graph = graph; eventId = EventId.zero })
          loadNode = fun _ -> async.Return (Ok EventId.zero)
          postNotice = ignore
          eventsSince = fun _ -> async.Return []
          postGraphOnly =
            fun _ ->
                steps.Add "change"
                async.Return (Ok ()) }
    let recordPace () = steps.Add "pace"
    LazyLoadReconciliationServer.reconcileFromChangesWithPace
        changes
        (newTempDir ())
        "home"
        paths
        recordPace
    |> Async.RunSynchronously
    |> requireOk "pull"
    |> ignore
    let marks = steps |> Seq.toList
    let changeAt =
        marks
        |> List.mapi (fun index mark -> index, mark)
        |> List.choose (fun (index, mark) ->
            if mark = "change" then Some index else None)
    Assert.True(changeAt.Length >= 2, "two Change orders")
    let between =
        marks.[changeAt.[0] + 1 .. changeAt.[1] - 1]
    Assert.Contains("pace", between)

let private applyGraphOnlyChunk (graph: Graph) (event: Ev) =
    match Ev.ops event with
    | None -> failwith "chunk event missing ops"
    | Some ops ->
        Assert.True(
            ops.Length <= GraphOnlyChangeChunks.maxOps,
            sprintf
                "chunk had %d ops (maxOps=%d)"
                ops.Length
                GraphOnlyChangeChunks.maxOps)
        let state = { graph = graph; eventId = EventId.zero }
        match
            ChangeAmendment.applyForGraphOnly
                EventId.zero
                event.commandName
                ops
                state
        with
        | ApplyResult.Changed next, _, _
        | ApplyResult.Unchanged next, _, _ -> next.graph
        | ApplyResult.Invalid(_, msg), _, _ -> failwith msg

[<Fact>]
let ``post-pull reconcile chunks keep every created node owned across prefixes`` () =
    let wsId, wsOps = FileNodeOps.planCreateWorkspace (Graph.create ()) "home"
    let withWs = applyAll (Graph.create ()) wsOps
    let oldId, fileOps = FileNodeOps.planCreateOwnedFile withWs wsId "old.txt"
    let graph0 = applyAll withWs fileOps
    let paths =
        LazyLoadReconciliation.Renamed("old.txt", "renamed.txt")
        :: ([ 0 .. 89 ]
            |> List.map (fun index ->
                LazyLoadReconciliation.Added $"f{index}.txt"))
    let runningGraph = ref graph0
    let chunkCount = ref 0
    let steps = ResizeArray<string>()
    let changes =
        { postChanges = fun _ -> async.Return (Ok ())
          graphAtEvent =
            fun () ->
                async.Return
                    (Ok { graph = runningGraph.Value; eventId = EventId.zero })
          loadNode = fun _ -> async.Return (Ok EventId.zero)
          postNotice = ignore
          eventsSince = fun _ -> async.Return []
          postGraphOnly =
            fun event ->
                let nextGraph = applyGraphOnlyChunk runningGraph.Value event
                runningGraph.Value <- nextGraph
                Assert.Empty(
                    ParseChunkTestHelpers.detachedCreated graph0 nextGraph)
                chunkCount.Value <- chunkCount.Value + 1
                steps.Add "change"
                async.Return (Ok ()) }
    let recordPace () = steps.Add "pace"
    LazyLoadReconciliationServer.reconcileFromChangesWithPace
        changes
        (newTempDir ())
        "home"
        paths
        recordPace
    |> Async.RunSynchronously
    |> requireOk "pull"
    |> ignore
    Assert.True(chunkCount.Value >= 2, "expected multiple reconcile chunks")
    let marks = steps |> Seq.toList
    let changeAt =
        marks
        |> List.mapi (fun index mark -> index, mark)
        |> List.choose (fun (index, mark) ->
            if mark = "change" then Some index else None)
    Assert.Contains("pace", marks.[changeAt.[0] + 1 .. changeAt.[1] - 1])
    let finalGraph = runningGraph.Value
    Assert.Equal(91, Graph.children finalGraph wsId |> List.length)
    Assert.Equal(
        Some "renamed.txt",
        Filename.tryValue finalGraph.nodes.[oldId].name)
    Assert.Empty(ParseChunkTestHelpers.detachedCreated graph0 finalGraph)

