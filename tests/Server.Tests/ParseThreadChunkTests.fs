module Gambol.Server.Tests.ParseThreadChunkTests

open System
open System.IO
open System.Threading.Tasks
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.Server.Tests.TestBackend
open ParseChunkTestHelpers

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

let private writeNote (dataDir: string) (text: string) =
    let homeDir = Path.Combine(dataDir, "home")
    Directory.CreateDirectory homeDir |> ignore
    File.WriteAllText(Path.Combine(homeDir, "note.md"), text)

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
            let notice: ParseThread.ParseNotice =
                { postNotice = postNotice; nodeId = fileId }
            let pacing: ParseThread.ParsePacing =
                { paceAsync = fun () -> async.Return ()
                  isStopped = fun () -> false }
            let posted = ref 0
            let postChunk chunk =
                async {
                    posted.Value <- posted.Value + 1
                    if posted.Value = 2 then
                        return Error "change processing timed out"
                    else
                        let event = GraphOnlyChangePost.mint "Parse" chunk
                        match! CoreDoor.postGraphOnly handle event with
                        | Ok _ -> return Ok ()
                        | Error err -> return Error err
                }
            postNotice (Notice.NodeParsing fileId)
            let! failed =
                ParseThread.postChunksPaced notice postChunk pacing chunks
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
            let sameStamp =
                let currentTime = partial.nodes.[fileId].updateTime
                Op.SetUpdateTime(fileId, currentTime, currentTime)
            let warmOps =
                (ImportDocument.planParseFile partial fileId text
                 |> requireOk "warm retry")
                @ [ sameStamp ]
            let parseHandle = CoreDoor.create true host testCaller
            let! retried =
                ParseThread.postParseOpsPaced
                    notice
                    parseHandle
                    pacing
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
        let chunk1Done = TaskCompletionSource<Graph>()
        let allowResume = TaskCompletionSource<unit>()
        let postFinished = TaskCompletionSource<Result<unit, string>>()
        let notices = System.Collections.Concurrent.ConcurrentQueue<Notice>()
        try
            let fileId = seedFile host
            let text = nestedMarkdown 40
            writeNote dataDir text
            let before = (stateOf host).graph
            let expectedOps =
                DocumentColdParse.planApplyCold before fileId "note.md" text
                |> requireOk "plan"
            let pending = ref (Some fileId)
            let consumer () =
                match pending.Value with
                | Some id ->
                    pending.Value <- None
                    Some id
                | None -> None
            let postNotice notice =
                notices.Enqueue notice
                CoreMailboxApi.postNotice host notice
            let paceAsync () =
                async {
                    let! snap = CoreMailboxApi.graphAtEvent host
                    let partial = requireOk "chunk1 snapshot" snap
                    chunk1Done.TrySetResult partial.graph |> ignore
                    do! Async.AwaitTask allowResume.Task
                }
            let postOps nodeId ops =
                async {
                    let notice: ParseThread.ParseNotice =
                        { postNotice = postNotice; nodeId = nodeId }
                    let! result =
                        ParseThread.postParseOpsWithPace
                            notice
                            handle
                            paceAsync
                            ops
                    postFinished.TrySetResult result |> ignore
                    return result
                }
            ParseThread.start
                { dataDir = dataDir
                  consumer = consumer
                  push = ignore
                  getGraph = ParseThread.graphFromHost host
                  postOps = postOps
                  markUnparsed = ignore
                  finishParse =
                    fun nodeId -> postNotice (Notice.NodeParsed nodeId) }
            let! partial = chunk1Done.Task
            match ServerRunRegistry.drainBackground () with
            | Ok () -> ()
            | Error hits ->
                Assert.Fail(sprintf "drainBackground failed: %A" hits)
            allowResume.TrySetResult() |> ignore
            let! result = postFinished.Task
            match result with
            | Ok () -> Assert.Fail("expected parse stop")
            | Error err -> Assert.Equal("parse stopped", err)
            let recorded = notices |> Seq.toList
            Assert.False(
                recorded
                |> List.exists (function
                    | Notice.NodeParsed id -> id = fileId
                    | _ -> false))
            Assert.False(
                recorded
                |> List.exists (function
                    | Notice.ParseFailed(id, _) -> id = fileId
                    | _ -> false))
            Assert.Equal(
                ParseState.Unparsed,
                partial.nodes.[fileId].documentState.parseState)
            Assert.Empty(detachedCreated before partial)
            Assert.True(Graph.children partial fileId |> List.length > 0)
            let partialCount = outlineTexts partial fileId |> List.length
            let fullCount =
                outlineTexts (applyParse before expectedOps) fileId
                |> List.length
            Assert.True(partialCount < fullCount)
        finally
            allowResume.TrySetResult() |> ignore
            ServerRunRegistry.drainBackground () |> ignore
            CoreMailboxApi.dispose host
    }
    :> Task
