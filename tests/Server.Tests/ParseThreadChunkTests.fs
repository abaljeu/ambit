module Gambol.Server.Tests.ParseThreadChunkTests

open System
open System.Threading.Tasks
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.Server.Tests.TestBackend

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err ->
        Assert.Fail($"{label}: {err}")
        Unchecked.defaultof<_>

let private stateOf host =
    CoreMailboxApi.graphAtEvent host
    |> Async.RunSynchronously
    |> requireOk "state"

let private postGraph (host: MailboxHost) (ops: Op list) =
    let event = GraphOnlyChangePost.mint "seed" ops
    CoreMailboxApi.postGraphOnly host testCaller event
    |> Async.RunSynchronously
    |> requireOk "seed"
    |> ignore

let private nestedMarkdown (itemCount: int) =
    let items =
        [ 1..itemCount ]
        |> List.map (fun i -> sprintf "- item %d\n  - nested %d" i i)
        |> String.concat "\n"
    "# Title\n\n## Section\n\n" + items + "\n"

let private seedFile host =
    let wsId, wsOps =
        FileNodeOps.planCreateWorkspace (stateOf host).graph "home"
    postGraph host wsOps
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile
            (stateOf host).graph
            wsId
            "note.md"
    postGraph host fileOps
    CoreMailboxApi.postNotice host (Notice.NodeUnparsed fileId)
    fileId

let private outlineTexts (graph: Graph) (rootId: NodeId) =
    let rec walk nodeId =
        graph.nodes.[nodeId].text
        :: (Graph.children graph nodeId
            |> List.collect (fun child -> walk child.id))
    walk rootId

let private detachedCreated (before: Graph) (after: Graph) =
    after.nodes
    |> Map.toList
    |> List.choose (fun (nodeId, _) ->
        if Map.containsKey nodeId before.nodes then None
        else Some nodeId)
    |> List.filter (fun nodeId ->
        not (Map.containsKey nodeId after.parentByChild))

let private hasNotice host pred =
    CoreMailboxApi.eventsSince host EventId.zero
    |> Async.RunSynchronously
    |> fun log ->
        log.events
        |> List.exists (fun event ->
            match event.body with
            | EventBody.Notice notice -> pred notice
            | _ -> false)

let private parseState host fileId =
    (stateOf host).graph.nodes.[fileId].documentState.parseState

let private applyParse (graph: Graph) (ops: Op list) =
    let state: GraphAtEvent =
        { graph = graph; eventId = EventId.zero }
    match
        ChangeAmendment.applyForGraphOnly EventId.zero "Parse" ops state
    with
    | ApplyResult.Changed next, _, _
    | ApplyResult.Unchanged next, _, _ -> next.graph
    | ApplyResult.Invalid(_, msg), _, _ -> failwith msg

[<Fact>]
let ``parse chunk post failure keeps committed ops and converges on retry`` () =
    task {
        let dataDir = newTempDir ()
        let host, handle = createAdmittedFile dataDir
        try
            let fileId = seedFile host
            let text = nestedMarkdown 40
            let before = (stateOf host).graph
            let ops =
                DocumentColdParse.planApplyCold before fileId "note.md" text
                |> requireOk "plan"
            let chunks =
                GraphOnlyChangeChunks.splitOwnershipComplete before ops
            Assert.True(chunks.Length > 1)
            let postNotice = CoreMailboxApi.postNotice host
            let mutable posted = 0
            let postChunk chunk =
                async {
                    posted <- posted + 1
                    if posted = 2 then
                        return Error "change processing timed out"
                    else
                        let event = GraphOnlyChangePost.mint "Parse" chunk
                        match! CoreDoor.postGraphOnly handle event with
                        | Ok _ -> return Ok ()
                        | Error err -> return Error err
                }
            postNotice (Notice.NodeParsing fileId)
            let! failed =
                ParseThread.postChunksPaced
                    postNotice
                    postChunk
                    ignore
                    (fun () -> false)
                    fileId
                    chunks
                |> Async.StartAsTask
            match failed with
            | Ok () -> Assert.Fail("expected chunk timeout")
            | Error err ->
                Assert.Equal("change processing timed out", err)
            Assert.True(
                hasNotice host (function
                    | Notice.ParseFailed(id, msg) ->
                        id = fileId
                        && msg = "change processing timed out"
                    | _ -> false))
            Assert.False(
                hasNotice host (function
                    | Notice.NodeParsed id -> id = fileId
                    | _ -> false))
            Assert.Equal(ParseState.Unparsed, parseState host fileId)
            let partial = (stateOf host).graph
            Assert.Empty(detachedCreated before partial)
            Assert.True(Graph.children partial fileId |> List.length > 0)
            let warmOps =
                ImportDocument.planParseFile partial fileId text
                |> requireOk "warm retry"
            let parseHandle = CoreDoor.create true host testCaller
            let! retried =
                ParseThread.postParseOpsPaced
                    postNotice
                    parseHandle
                    ignore
                    (fun () -> false)
                    fileId
                    warmOps
                |> Async.StartAsTask
            requireOk "retry post" retried
            postNotice (Notice.NodeParsed fileId)
            let after = (stateOf host).graph
            let target = applyParse before ops
            Assert.Equal<string list>(
                outlineTexts target fileId,
                outlineTexts after fileId)
            Assert.Empty(detachedCreated before after)
            let childIds =
                Graph.children after fileId |> List.map (fun c -> c.id)
            Assert.Equal(childIds.Length, childIds |> List.distinct |> List.length)
        finally
            CoreMailboxApi.dispose host
    }
    :> Task

[<Fact>]
let ``parse stop between chunk posts leaves committed chunks and Unparsed file`` () =
    task {
        let dataDir = newTempDir ()
        let host, handle = createAdmittedFile dataDir
        try
            let fileId = seedFile host
            let text = nestedMarkdown 40
            let before = (stateOf host).graph
            let ops =
                DocumentColdParse.planApplyCold before fileId "note.md" text
                |> requireOk "plan"
            let chunks =
                GraphOnlyChangeChunks.splitOwnershipComplete before ops
            Assert.True(chunks.Length > 1)
            let postNotice = CoreMailboxApi.postNotice host
            let stopped = ref false
            let postChunk chunk =
                async {
                    let event = GraphOnlyChangePost.mint "Parse" chunk
                    match! CoreDoor.postGraphOnly handle event with
                    | Ok _ -> return Ok ()
                    | Error err -> return Error err
                }
            let pace () = stopped.Value <- true
            postNotice (Notice.NodeParsing fileId)
            let! result =
                ParseThread.postChunksPaced
                    postNotice
                    postChunk
                    pace
                    (fun () -> stopped.Value)
                    fileId
                    chunks
                |> Async.StartAsTask
            match result with
            | Ok () -> Assert.Fail("expected parse stop")
            | Error err -> Assert.Equal("parse stopped", err)
            Assert.False(
                hasNotice host (function
                    | Notice.NodeParsed id -> id = fileId
                    | _ -> false))
            Assert.Equal(ParseState.Unparsed, parseState host fileId)
            let partial = (stateOf host).graph
            Assert.Empty(detachedCreated before partial)
            Assert.True(Graph.children partial fileId |> List.length > 0)
            let partialCount = outlineTexts partial fileId |> List.length
            let fullCount =
                outlineTexts (applyParse before ops) fileId |> List.length
            Assert.True(partialCount < fullCount)
        finally
            CoreMailboxApi.dispose host
    }
    :> Task
