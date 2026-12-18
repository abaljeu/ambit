module Gambol.Server.Tests.AskCancelHarness

open System
open System.Threading
open System.Threading.Tasks
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.CloudAgents
open Gambol.Server.Tests.TestBackend

type SeededAsk =
    { zoomId: NodeId
      runDefinitionId: NodeId
      graphIds: NodeId list }

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err ->
        Assert.Fail($"{label}: {err}")
        Unchecked.defaultof<_>

let private eventPast host =
    async {
        let! history = CoreMailboxApi.eventsSince host EventId.zero
        return history.events
    }

let rec private waitUntil remainingMs (check: unit -> Task<bool>) =
    task {
        let! ok = check ()
        if ok then
            return true
        elif remainingMs <= 0 then
            return false
        else
            do! Task.Delay 10
            return! waitUntil (remainingMs - 10) check
    }

let private actorStops host focusId =
    task {
        let! events = eventPast host |> Async.StartAsTask
        return
            events
            |> List.choose (fun event ->
                match event.body with
                | EventBody.ActorStop(fid, result) when fid = focusId ->
                    Some result
                | _ -> None)
    }

let unusedGrokConfig =
    { GrokBotConfig.WakeUrl = "http://unused.example/"
      WakeSecret = "unused-wake-secret"
      InboundSecret = "unused-inbound-secret" }

let unusedResponseUrl =
    "https://collaborative-systems.org/ambit/actors/deliver"

let unusedGrokBinding =
    { Config = unusedGrokConfig
      ResponseUrl = unusedResponseUrl }

let private grokBinding config =
    { Config = config
      ResponseUrl = unusedResponseUrl }

let private aiPools =
    System.Runtime.CompilerServices.ConditionalWeakTable<
        MailboxHost, CoreActorPool>()

let private createHost keys repos grok =
    let dataDir = newTempDir ()
    let install =
        { keys = keys
          repos = repos
          grok = grok
          search = SearchActor.searchActorAt
          command =
            CommandActor.functionActorAt
                dataDir
                CommandActor.productionRunner }
    let pool = CoreActorPool.createWithInstall install
    pool.register (ActorName "test") TestActor.actorFn
    let host =
        CoreMailbox.host
            pool
            (FileAgent.persist (FileAgent.create dataDir))
            admittedCredentials
    aiPools.Add(host, pool)
    host, pool

let private clearFake () =
    let deadline = DateTime.UtcNow.AddSeconds 2.0
    let rec spin () =
        if AgentRunner.setFake None then
            true
        elif DateTime.UtcNow > deadline then
            false
        else
            Thread.Sleep 10
            spin ()
    Assert.True(spin ())

let private graphState host =
    task {
        let! state = CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
        return requireOk "getState" state
    }

let private sampleRequest zoomId focusId runDefinitionId graphIds : ActorStart =
    { zoomId = zoomId
      focusId = focusId
      runDefinitionId = runDefinitionId
      graphIds = graphIds
      eventId = EventId.zero }

let private replaceFocusChild focusId text =
    let childId = NodeId.New()
    { id = EventId.zero
      submissionId = Guid.NewGuid()
      authority = Authority "Actor"
      commandName = ""
      body =
        EventBody.Change
            [ Op.NewNode(childId, text)
              Op.Replace(
                  focusId,
                  [],
                  [ ChildNode.owner childId ]) ] }

let waitForActorStop host focusId timeoutMs =
    task {
        let! found =
            waitUntil timeoutMs (fun () -> task {
                let! stops = actorStops host focusId
                return not stops.IsEmpty
            })
        if found then
            let! stops = actorStops host focusId
            return List.tryHead stops
        else
            return None
    }

let private expectActorStop expected host focusId =
    task {
        let! stop = waitForActorStop host focusId 2000
        match stop with
        | Some result when result = expected -> ()
        | other ->
            Assert.Fail($"expected {expected}, got {other}")
    }

let private expectLiveGone pool focusId =
    Assert.False(Set.contains focusId (pool.liveActorNodeIds ()))

let fakeReply text =
    Finished
        { AgentResult.Text = text
          Git = [] }

let fakeFailed message = Failed message

let withHostKeysReposGrok keys repos grok body =
    task {
        let host, pool = createHost keys repos grok
        try
            do! body host pool
        finally
            CoreMailboxApi.dispose host
    }

let withHostKeysRepos keys repos body =
    withHostKeysReposGrok keys repos unusedGrokBinding body

let withHostGrok grok body =
    withHostKeysReposGrok AiKeys.empty [] (grokBinding grok) body

let withHostKeys keys body = withHostKeysRepos keys [] body

let withHost body = withHostKeys AiKeys.empty body

let withFake handler body =
    task {
        Assert.True(AgentRunner.setFake (Some handler))
        try
            do! body ()
        finally
            clearFake ()
    }

let withFakeStream statusHandler streamHandler body =
    withFake statusHandler (fun () ->
        Assert.True(AgentRunner.setFakeStream (Some streamHandler))
        body ())

let actorChangeOps host =
    task {
        let! events = eventPast host |> Async.StartAsTask
        return
            events
            |> List.collect (fun event ->
                match event.authority, event.body with
                | Authority "Actor", EventBody.Change ops ->
                    ops
                | _ -> [])
    }

let hangUntilCancel () =
    let started = TaskCompletionSource<unit>()
    let handler (_: StartArgs) =
        started.TrySetResult() |> ignore
        AgentRunner.waitForCancel 8000 |> ignore
        fakeReply "late-complete"
    started, handler

let awaitHang (started: TaskCompletionSource<unit>) =
    started.Task.WaitAsync(TimeSpan.FromSeconds 2.0)

let askRequest (seeded: SeededAsk) =
    sampleRequest
        seeded.zoomId
        seeded.zoomId
        seeded.runDefinitionId
        seeded.graphIds

let ownedTexts (graph: Graph) focusId =
    Graph.children graph focusId
    |> List.filter (fun child -> child.ref = Ownership.Owner)
    |> List.map (fun child -> graph.nodes.[child.id].text)

let waitOwnedText host focusId expected timeoutMs =
    waitUntil timeoutMs (fun () -> task {
        let! state = graphState host
        return
            List.contains
                expected
                (ownedTexts state.graph focusId)
    })

let ownedChildren host focusId =
    task {
        let! state = graphState host
        return
            Graph.children state.graph focusId
            |> List.filter (fun child -> child.ref = Ownership.Owner)
            |> List.map (fun child ->
                let text =
                    match Map.tryFind child.id state.graph.nodes with
                    | Some node -> node.text
                    | None -> ""
                child.id, text)
    }

let private postBrowserChange host label ops =
    task {
        let event =
            { id = EventId.zero
              submissionId = Guid.NewGuid()
              authority = Authority "Browser"
              commandName = ""
              body = EventBody.Change ops }
        let! posted =
            CoreMailboxApi.postGraphOnly host testCaller event
            |> Async.StartAsTask
        requireOk label posted |> ignore
    }

let seedAskTree host commandText =
    task {
        let zoomId = NodeId.New()
        let runDefinitionId = NodeId.New()
        let noteId = NodeId.New()
        let ops =
            [ Op.NewNode(zoomId, "zoom")
              Op.NewNode(runDefinitionId, commandText)
              Op.NewNode(noteId, "visible-context")
              Op.Replace(
                  Graph.rootId,
                  [],
                  [ ChildNode.owner zoomId ])
              Op.Replace(
                  zoomId,
                  [],
                  [ ChildNode.owner runDefinitionId
                    ChildNode.owner noteId ]) ]
        do! postBrowserChange host "seed" ops
        return
            { zoomId = zoomId
              runDefinitionId = runDefinitionId
              graphIds = [ zoomId; runDefinitionId; noteId ] }
    }

/// Ask start for `?ai`. Posts `Order.StartActor` for this host's binding.
let startAiRun (host: MailboxHost) (request: ActorStart) =
    match aiPools.TryGetValue host with
    | false, _ -> Task.FromResult(Error "ai host binding missing")
    | true, pool ->
        match pool.bootActors with
        | None -> Task.FromResult(Error "ai host binding missing")
        | Some install ->
            let order =
                RunAgentActor.aiActorOrder
                    install
                    pool.sessionIdFor
                    request
            async {
                let! placed =
                    MailboxHost.postActorOrder host testCaller order
                return Result.map (fun _ -> ()) placed
            }
            |> Async.StartAsTask

let startAsk host (seeded: SeededAsk) =
    task {
        let request = askRequest seeded
        let! result = startAiRun host request
        requireOk "startAiRun" result
        return request
    }

let waitLive pool focusId timeoutMs =
    waitUntil timeoutMs (fun () -> task {
        return Set.contains focusId (pool.liveActorNodeIds ())
    })

let startLiveAsk host pool commandText =
    task {
        let! seeded = seedAskTree host commandText
        let! request = startAsk host seeded
        let! live = waitLive pool request.focusId 2000
        Assert.True(live)
        return request
    }

let seedCommand host text =
    task {
        let runDefinitionId = NodeId.New()
        let ops =
            [ Op.NewNode(runDefinitionId, text)
              Op.Replace(
                  Graph.rootId,
                  [],
                  [ ChildNode.owner runDefinitionId ]) ]
        do! postBrowserChange host "seed command" ops
        return runDefinitionId
    }

/// Function start on the command node. Places Order.StartActor.
let startFromFunction
    host
    (actor: ActorFunction)
    runDefinitionId
    =
    task {
        let request =
            sampleRequest
                runDefinitionId
                runDefinitionId
                runDefinitionId
                [ runDefinitionId ]
        let placement : ActorOrderFromStart.FunctionActorPlacement =
            { request = request
              actor = actor
              actorName = "probe"
              actorNodeIdOf = ActorOrderFromStart.focusIdOf }
        let! result =
            CoreMailboxApi.coreMailboxStartActorFromFunction
                host
                testCaller
                placement
            |> Async.StartAsTask
        requireOk "start command" result |> ignore
        return request
    }

/// Posts one owned child under the launch focus, then stays live.
let postChildThenWait focusId childText =
    let posted = TaskCompletionSource<unit>()
    let actor: ActorFunction =
        fun _ changes ->
            async {
                let event = replaceFocusChild focusId childText
                let! accepted = changes.postChanges [ event ]
                match accepted with
                | Ok _ -> posted.TrySetResult() |> ignore
                | Error err ->
                    posted.TrySetException(Exception err) |> ignore
                return! waitCancelled ()
            }
    posted, actor

let cancelFocus host focusId =
    task {
        let cancel =
            { id = EventId.zero
              submissionId = System.Guid.NewGuid()
              authority = Authority "Browser"
              commandName = "Cancel"
              body = EventBody.Cancel focusId }
        let! result =
            CoreMailboxApi.postEvents host testCaller [ cancel ]
            |> Async.StartAsTask
        requireOk "cancel" result |> ignore
    }

let expectActorCancelled host pool focusId =
    task {
        do! expectActorStop ActorCancelled host focusId
        expectLiveGone pool focusId
    }

let expectActorSucceeded host pool focusId =
    task {
        do! expectActorStop ActorSucceeded host focusId
        expectLiveGone pool focusId
    }

let expectActorFailed host pool focusId =
    task {
        let! stop = waitForActorStop host focusId 2000
        match stop with
        | Some (ActorFailed _) -> ()
        | other -> Assert.Fail($"expected ActorFailed, got {other}")
        expectLiveGone pool focusId
    }

let expectOwnedTexts host focusId expected =
    task {
        let! state = graphState host
        Assert.Equal<string list>(
            expected,
            ownedTexts state.graph focusId)
    }

let expectNoNodeText host fragment =
    task {
        let! state = graphState host
        let texts =
            state.graph.nodes
            |> Map.toList
            |> List.map (fun (_, node) -> node.text)
        Assert.DoesNotContain(fragment, texts)
    }

let waitFakeCancelled timeoutMs =
    waitUntil timeoutMs (fun () -> task {
        return AgentRunner.fakeCancelCount() >= 1
    })

let private clearGrokFake () =
    let deadline = DateTime.UtcNow.AddSeconds 2.0
    let rec spin () =
        if GrokBotRunner.setFake None then
            true
        elif DateTime.UtcNow > deadline then
            false
        else
            Thread.Sleep 10
            spin ()
    Assert.True(spin ())

let withGrokFake handler body =
    task {
        Assert.True(GrokBotRunner.setFake (Some handler))
        try
            do! body ()
        finally
            clearGrokFake ()
    }

let withGrokFakeStream statusHandler streamHandler body =
    withGrokFake statusHandler (fun () ->
        Assert.True(GrokBotRunner.setFakeStream (Some streamHandler))
        body ())

let hangUntilGrokCancel () =
    let started = TaskCompletionSource<unit>()
    let handler (_: GrokBotWakeArgs) =
        started.TrySetResult() |> ignore
        GrokBotRunner.waitForCancel 8000 |> ignore
        fakeReply "late-complete"
    started, handler

let waitGrokFakeCancelled timeoutMs =
    waitUntil timeoutMs (fun () -> task {
        return GrokBotRunner.fakeCancelCount() >= 1
    })

let expectChangeCount host expected =
    task {
        let! events = eventPast host |> Async.StartAsTask
        let changes =
            events
            |> List.filter (fun event ->
                match event.body with
                | EventBody.Change _ -> true
                | _ -> false)
        Assert.Equal(expected, changes.Length)
    }

let hasActorStart host focusId =
    task {
        let! events = eventPast host |> Async.StartAsTask
        return
            events
            |> List.exists (fun event ->
                match event.body with
                | EventBody.Order (Order.StartActor order) ->
                    order.actorNodeId = focusId
                    && order.actorName = "ai"
                | _ -> false)
    }

let actorStopCount host focusId =
    task {
        let! stops = actorStops host focusId
        return stops.Length
    }

let postOwnedChild host focusId text =
    task {
        let childId = NodeId.New()
        let event =
            { id = EventId.zero
              submissionId = Guid.NewGuid()
              authority = Authority "Browser"
              commandName = ""
              body =
                EventBody.Change
                    [ Op.NewNode(childId, text)
                      Op.Replace(
                          focusId,
                          [],
                          [ ChildNode.owner childId ]) ] }
        let! posted =
            CoreMailboxApi.postEvents host testCaller [ event ]
            |> Async.StartAsTask
        requireOk "postOwnedChild" posted |> ignore
    }

let private seedBrowserCommand host commandText =
    task {
        let runDefinitionId = NodeId.New()
        let noteId = NodeId.New()
        let ops =
            [ Op.NewNode(runDefinitionId, commandText)
              Op.NewNode(noteId, "visible-context")
              Op.Replace(
                  Graph.rootId,
                  [],
                  [ ChildNode.owner runDefinitionId ])
              Op.Replace(
                  runDefinitionId,
                  [],
                  [ ChildNode.owner noteId ]) ]
        do! postBrowserChange host "seed Browser Command" ops
        return runDefinitionId
    }

let private startBrowserAsk host runDefinitionId =
    task {
        let! state = graphState host
        let siteMap, _ =
            ViewModel.buildSiteMapFrom
                state.graph
                runDefinitionId
                (Sid 0)
        let request =
            CommandRequest.oneNodeStart
                state.graph
                siteMap
                runDefinitionId
                state.eventId
        let! result = startAiRun host request
        requireOk "startAiRun" result
        return request
    }

type BrowserAskLaunch =
    { request: ActorStart
      pollAfter: EventId
      graphAfterSeed: Graph }

let launchBrowserAsk host commandText =
    task {
        let! runDefinitionId = seedBrowserCommand host commandText
        let! state = graphState host
        let! request = startBrowserAsk host runDefinitionId
        return
            { request = request
              pollAfter = state.eventId
              graphAfterSeed = state.graph }
    }

let pollEventsSince host afterId =
    CoreMailboxApi.getEventsSince host afterId
    |> Async.StartAsTask

let expectOneNodeStart (request: ActorStart) =
    Assert.Equal(request.runDefinitionId, request.zoomId)
    Assert.Equal(request.runDefinitionId, request.focusId)
    Assert.Contains(request.runDefinitionId, request.graphIds)

