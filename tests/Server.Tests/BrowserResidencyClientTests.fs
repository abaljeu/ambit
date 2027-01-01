module Gambol.Server.Tests.BrowserResidencyClientTests

open Gambol.Client
open Gambol.Shared
open Gambol.Shared.ViewModel
open Xunit

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error error ->
        Assert.Fail($"{label}: {error}")
        Unchecked.defaultof<_>

let private findInstanceId nodeId (siteMap: SiteMap) =
    siteMap.entries
    |> Map.tryPick (fun siteId entry ->
        if entry.nodeId = nodeId then Some siteId else None)
    |> Option.defaultWith (fun () -> failwith $"missing SiteMap entry for {nodeId}")

let private modelFor graph siteMap nextSiteId zoomRoot =
    { graph = graph
      eventId = EventId.zero
      history = ClientHistory.clear ()
      actorLiveFocusIds = Set.empty
      selectedNodes = None
      mode = Selecting
      siteMap = siteMap
      nextSiteId = nextSiteId
      zoomRoot = zoomRoot
      zoomIngress = []
      clipboard = None
      desktopCapabilities = None
      serverCapabilities = None
      desktopFileIndicator = BlankFileIndicator
      workspaceMappedLabels = Set.empty
      workspaceRoots = Map.empty
      workspaceRemotes = Map.empty
      workspaceSyncFacts = Map.empty
      pendingAutoDownloads = []
      syncInfo = { SyncInfo.initial with syncState = Polling }
      lastCmdResult = None }

type private ResidencyFixture =
    { server: Graph
      browser: Graph
      siteMap: SiteMap
      nextSiteId: SiteId
      parentId: NodeId
      childId: NodeId }

let private residencyFixture () =
    let graph0 = Graph.create ()
    let parentId = NodeId.New()
    let childId = NodeId.New()
    let parent = Node.Create(parentId, text = "parent", owner = graph0.root)
    let child = Node.Create(childId, text = "child", owner = parentId)
    let server =
        graph0
        |> Graph.addDetachedNode parent
        |> Graph.addDetachedNode child
        |> Graph.replace graph0.root 0 [] [ ChildNode.owner parentId ]
        |> requireOk "root"
        |> Graph.replace parentId 0 [] [ ChildNode.owner childId ]
        |> requireOk "parent"
    let browser =
        ResidentProjection.visibleClosureGraph (Some graph0.root) server
    let siteMap0, nextId0 =
        ViewModel.buildSiteMapFrom browser graph0.root (Sid 0)
    let parentInst = findInstanceId parentId siteMap0
    let siteMap, nextId =
        ViewModel.expandEntry parentInst browser siteMap0 nextId0
    { server = server
      browser = browser
      siteMap = siteMap
      nextSiteId = nextId
      parentId = parentId
      childId = childId }

[<Fact>]
let ``Poll answer chains the next Included residency Want`` () =
    let fixture = residencyFixture ()
    let firstWant =
        Want.compose fixture.browser fixture.siteMap fixture.browser.root
    Assert.Equal<NodeId list>([ fixture.parentId ], firstWant)
    let edges, nodes =
        ResidentProjection.wantAnswer fixture.server firstWant
    let response =
        { events = []
          nodes = nodes
          childMap = edges }
    let next, effects =
        Update.update
            (SysMsg (PollDone (None, response, None, Some EventId.zero)))
            (modelFor
                fixture.browser
                fixture.siteMap
                fixture.nextSiteId
                fixture.browser.root)
    let nextWant = Want.compose next.graph next.siteMap next.zoomRoot
    Assert.True(Map.containsKey fixture.parentId next.graph.nodes)
    Assert.True(GraphChildren.isLoaded next.graph fixture.parentId)
    Assert.Contains(
        fixture.childId,
        Graph.children next.graph fixture.parentId
        |> List.map (fun child -> child.id))
    Assert.False(Map.containsKey fixture.childId next.graph.nodes)
    Assert.Equal<NodeId list>([ fixture.childId ], nextWant)
    Assert.Contains(effects, function | PollServer _ -> true | _ -> false)

let private parsedEmptyParent () =
    let graph0 = Graph.create ()
    let parentId = NodeId.New()
    let parent =
        Node.Create(parentId, text = "parent", owner = graph0.root)
    let browser =
        graph0
        |> Graph.addDetachedNode parent
        |> Graph.replace graph0.root 0 [] [ ChildNode.owner parentId ]
        |> requireOk "parsed.root"
    let siteMap, nextId =
        ViewModel.buildSiteMapFrom browser parentId (Sid 0)
    parentId, browser, siteMap, nextId

[<Fact>]
let ``currentWant is empty when every walked id is held and the Server is ready`` () =
    let parentId, browser, siteMap, nextId = parsedEmptyParent ()
    let baseModel = modelFor browser siteMap nextId parentId
    let cold = UpdateHelpers.currentWant baseModel
    Assert.Equal<NodeId list>([], cold)
    let readyModel =
        { baseModel with
            syncInfo = SyncInfo.withServerReady true baseModel.syncInfo }
    let readyWant = UpdateHelpers.currentWant readyModel
    Assert.Equal<NodeId list>([], readyWant)

[<Fact>]
let ``PollDone leaves Sync Idle when the edit box holds new text`` () =
    let fixture = residencyFixture ()
    let siteMap, nextId =
        ViewModel.buildSiteMapFrom fixture.server fixture.parentId (Sid 0)
    let model =
        { modelFor
            fixture.server
            siteMap
            nextId
            fixture.parentId
          with mode = Editing ("parent new", EditCaret.EndOfText) }
    Assert.Empty(model.syncInfo.pending)
    Assert.Equal("parent", model.graph.nodes.[fixture.parentId].text)
    match model.mode with
    | Editing (text, _) -> Assert.Equal("parent new", text)
    | _ -> failwith "expected Editing"
    let response =
        { events = []
          nodes = []
          childMap = Map.empty }
    let next, _ =
        Update.update
            (SysMsg (PollDone (
                Some DataOutdated, response, None, Some EventId.zero)))
            model
    Assert.Equal(Idle, next.syncInfo.syncState)

type private PendingPoll =
    { model: VM
      enqueueEffects: Effect list
      first: Ev
      second: Ev
      nodeId: NodeId }

let private pollingRootModel () =
    let fixture = residencyFixture ()
    let graph = fixture.server
    let siteMap, nextId =
        ViewModel.buildSiteMapFrom graph graph.root (Sid 0)
    let model = modelFor graph siteMap nextId graph.root
    fixture.parentId, model

let private twoChangePoll () =
    let nodeId, polling = pollingRootModel ()
    let first =
        ClientHistory.mintChange
            "Split"
            [ Op.SetText(nodeId, "parent", "parent line") ]
    let model =
        { polling with
            syncInfo = { polling.syncInfo with pending = [ first ] } }
    let second = ClientHistory.mintChange "Indent" []
    let queued, effects =
        SyncPlanner.enqueuePending second model.eventId model.syncInfo
    { model = { model with syncInfo = queued }
      enqueueEffects = effects
      first = first
      second = second
      nodeId = nodeId }

let private loggedNotice id notice =
    { id = id
      submissionId = System.Guid.NewGuid()
      authority = Authority ""
      commandName = ""
      body = EventBody.Notice notice }

let private pollAt tip events : ChangeSuccessResponse =
    { eventId = tip
      buildEpochSec = 1
      pageBuildEpochSec = 1
      apiVersion = ApiVersion.current
      isReady = true
      externalChanges = false
      events = events
      message = None
      bootstrapHash = None
      nodes = []
      childMap = Map.empty }

let private submitsBatch (effects: Effect list) =
    effects
    |> List.exists (function
        | SubmitPendingBatch _ -> true
        | _ -> false)

let private applyPoll (poll: ChangeSuccessResponse) (model: VM) =
    let outcome = SyncLogic.getPollOutcome poll model.eventId
    let response = SyncLogic.changeSuccessToSync poll
    Update.update
        (SysMsg(
            PollDone(
                outcome,
                response,
                Some poll.isReady,
                Some poll.eventId)))
        model
    |> fun (next, effects) -> outcome, next, effects

[<Fact>]
let ``an edit queued while Polling is submitted when PollDone returns to Idle`` () =
    let nodeId, polling = pollingRootModel ()
    let edit =
        ClientHistory.mintChange
            "Edit"
            [ Op.SetText(nodeId, "parent", "parent line") ]
    let queued, enqueueEffects =
        SyncPlanner.enqueuePending edit polling.eventId polling.syncInfo
    Assert.Equal(Polling, queued.syncState)
    Assert.Equal<Ev list>([ edit ], queued.pending)
    Assert.False(submitsBatch enqueueEffects)
    let model = { polling with syncInfo = queued }
    let poll = pollAt EventId.zero []
    let outcome, next, effects = applyPoll poll model
    Assert.Equal(None, outcome)
    Assert.Equal(EventId.zero, next.eventId)
    Assert.Equal<Ev list>([ edit ], next.syncInfo.pending)
    Assert.Equal(Sending 1, next.syncInfo.syncState)
    let batches =
        effects
        |> List.choose (function
            | SubmitPendingBatch (baseId, batch) -> Some (baseId, batch)
            | _ -> None)
    Assert.Equal<(EventId * Ev list) list>(
        [ EventId.zero, [ edit ] ],
        batches)

[<Fact>]
let ``own persist notices during a Poll submit the pending queue`` () =
    let pending = twoChangePoll ()
    Assert.Equal(Polling, pending.model.syncInfo.syncState)
    Assert.Equal(2, pending.model.syncInfo.pending.Length)
    Assert.False(submitsBatch pending.enqueueEffects)
    let persistingId = EventIdFixtures.storedId 2
    let persistedId = EventIdFixtures.storedId 3
    let stamp =
        System.DateTime(2026, 11, 18, 0, 0, 0, System.DateTimeKind.Utc)
    let events =
        [ loggedNotice persistingId (Notice.NodePersisting pending.nodeId)
          loggedNotice
              persistedId
              (Notice.NodePersisted(pending.nodeId, persistingId, stamp)) ]
    let poll = pollAt persistedId events
    Assert.Empty(poll.nodes)
    Assert.True(Map.isEmpty poll.childMap)
    Assert.True(persistedId > EventId.zero)
    let outcome, next, effects = applyPoll poll pending.model
    Assert.Equal(Some DataOutdated, outcome)
    Assert.Equal<Ev list>(
        [ pending.first; pending.second ],
        next.syncInfo.pending)
    Assert.Equal(Sending 1, next.syncInfo.syncState)
    Assert.Equal(persistedId, next.eventId)
    Assert.Contains(
        effects,
        function
        | SubmitPendingBatch (baseId, batch) ->
            baseId = persistedId
            && batch = [ pending.first; pending.second ]
        | _ -> false)

[<Fact>]
let ``a foreign Change during a Poll stays DataOutdated`` () =
    let pending = twoChangePoll ()
    let text = pending.model.graph.nodes.[pending.nodeId].text
    let changeId = EventIdFixtures.storedId 4
    Assert.True(changeId > EventId.zero)
    let foreign =
        { id = changeId
          submissionId = System.Guid.NewGuid()
          authority = Authority "Peer"
          commandName = "Edit"
          body =
            EventBody.Change
                [ Op.SetText(pending.nodeId, text, text + " elsewhere") ] }
    let poll = pollAt changeId [ foreign ]
    Assert.Empty(poll.nodes)
    Assert.True(Map.isEmpty poll.childMap)
    let outcome, next, effects = applyPoll poll pending.model
    Assert.Equal(Some DataOutdated, outcome)
    Assert.Equal(2, next.syncInfo.pending.Length)
    Assert.Equal(DataOutdated, next.syncInfo.syncState)
    Assert.False(submitsBatch effects)
    Assert.Equal(EventId.zero, next.eventId)

[<Fact>]
let ``visibility resume before StateLoaded emits no PollServer`` () =
    let boot = VmTestHelpers.beforeFirstState (Graph.create ())
    let held, heldEffects = Update.update (SysMsg PollTick) boot
    Assert.Empty(heldEffects)
    Assert.Same(boot, held)
    Assert.Equal(Idle, held.syncInfo.syncState)

    let pollAfterLoad (eventId: EventId) =
        let response =
            { graph = Graph.create ()
              eventId = eventId
              isReady = false
              seedLiveFocusIds = Set.empty }
        let loaded, _ =
            Update.update (SysMsg (StateLoaded response)) boot
        let _, effects = Update.update (SysMsg PollTick) loaded
        match effects with
        | [ PollServer id ] -> Assert.Equal(eventId, id)
        | other ->
            Assert.Fail($"expected one PollServer, got {other}")

    pollAfterLoad (EventIdFixtures.storedId 7)
    pollAfterLoad EventId.zero

let private changeEvent (commandName: string) (ops: Op list) : Ev =
    { id = EventId.zero
      submissionId = System.Guid.NewGuid()
      authority = Authority "Browser"
      commandName = commandName
      body = EventBody.Change ops }

let private applyOpsOrFail (ops: Op list) (graph: Graph) =
    match ChangeValidation.applyOps ops { graph = graph; eventId = EventId.zero } with
    | ApplyResult.Changed state -> state.graph
    | ApplyResult.Unchanged state -> state.graph
    | ApplyResult.Invalid (_, msg) -> failwith msg

[<Fact>]
let ``PollDone keeps the Enter row selected when a Want answer is stale`` () =
    let graph, _, zoomId, helloId, sibId = SplitOriginFixtures.zoomHelloSib ()
    let suffixId = NodeId.New()
    let enterOps =
        SplitOriginFixtures.middleSplitOps helloId sibId zoomId graph suffixId
    let secondOps = [ Op.SetText(suffixId, "lo", "lo!") ]
    let edited =
        graph
        |> applyOpsOrFail enterOps
        |> applyOpsOrFail secondOps
    let siteMap, nextId = ViewModel.buildSiteMapFrom edited zoomId (Sid 0)
    let sel =
        ViewModel.singleSelection edited siteMap suffixId
        |> Option.defaultWith (fun () -> failwith "suffix selection")
    let model =
        { modelFor edited siteMap nextId zoomId with
            mode = Editing ("lo!", EditCaret.EndOfText)
            selectedNodes = Some sel
            syncInfo =
                { SyncInfo.initial with
                    syncState = Polling
                    pending =
                        [ changeEvent "Split at cursor" enterOps
                          changeEvent "Edit node" secondOps ]
                    hasGraphAtEvent = true } }
    let absentId = NodeId.New()
    let response =
        { events = []
          nodes =
            [ { edited.nodes.[helloId] with text = "hello" }
              edited.nodes.[sibId]
              Node.Create(absentId, text = "arrived", owner = zoomId) ]
          childMap =
            Map.ofList
                [ zoomId, [ ChildNode.owner helloId; ChildNode.owner sibId ]
                  absentId, [] ] }
    let next, _ =
        Update.update
            (SysMsg (PollDone (None, response, Some true, Some EventId.zero)))
            model
    Assert.Equal("arrived", next.graph.nodes.[absentId].text)
    Assert.Equal<NodeId list>(
        [ helloId; suffixId; sibId ],
        Graph.children next.graph zoomId |> List.map (fun child -> child.id))
    Assert.Equal(suffixId, ViewModel.focusedNodeId next.graph next.selectedNodes.Value)
    Assert.Contains(next.siteMap.entries, fun pair -> pair.Value.nodeId = suffixId)
    Assert.Equal("hel", next.graph.nodes.[helloId].text)
    Assert.Equal("lo!", next.graph.nodes.[suffixId].text)
    match next.mode with
    | Editing (text, _) -> Assert.Equal("lo!", text)
    | _ -> failwith "expected Editing"

[<Fact>]
let ``failed undo during catch-up stops sync and names the edit`` () =
    let nodeId, polling = pollingRootModel ()
    let commandName = "Rename line"
    let pending =
        ClientHistory.mintChange
            commandName
            [ Op.SetText(nodeId, "before", "after") ]
    let model =
        { polling with
            syncInfo = { polling.syncInfo with pending = [ pending ] } }
    let serverId = EventIdFixtures.storedId 1
    let serverEdit =
        { pending with
            id = serverId
            submissionId = System.Guid.NewGuid()
            commandName = "Edit"
            body =
                EventBody.Change [ Op.SetText(nodeId, "orig", "server") ] }
    let response =
        { events = [ serverEdit ]
          nodes = []
          childMap = Map.empty }
    let next, effects =
        Update.update
            (SysMsg (PollDone (None, response, None, Some serverId)))
            model
    Assert.Equal(ServerRejected, next.syncInfo.syncState)
    Assert.Empty(next.syncInfo.pending)
    Assert.False(submitsBatch effects)
    let _, pollEffects = SyncPlanner.tryStartPoll next.eventId next.syncInfo
    Assert.Empty(pollEffects)
    match next.lastCmdResult with
    | Some (CmdLastResult.Error (_, detail)) ->
        Assert.Contains(commandName, detail)
        let alert = SyncRiskAlert.serverRejectedAlertText next.lastCmdResult
        Assert.Contains(commandName, alert)
        Assert.Contains("Reload the page", alert)
    | other -> failwith $"expected the undo error, got {other}"

[<Fact>]
let ``a poll ParseFailed sets the command result to that error`` () =
    let nodeId, polling = pollingRootModel ()
    let message = "cannot parse binary file"
    let failed =
        loggedNotice EventId.zero (Notice.ParseFailed(nodeId, message))
    let response =
        { events = [ failed ]
          nodes = []
          childMap = Map.empty }
    let next, _ =
        Update.update
            (SysMsg (PollDone (None, response, None, Some EventId.zero)))
            polling
    Assert.Equal(
        Some (CmdLastResult.Error (None, message)),
        next.lastCmdResult)
    Assert.Equal(
        polling.graph.nodes.[nodeId].documentState,
        next.graph.nodes.[nodeId].documentState)

[<Fact>]
let ``commitTextEdit posts text and stays Editing`` () =
    let parentId, browser, siteMap, nextId = parsedEmptyParent ()
    let model =
        { modelFor browser siteMap nextId parentId with
            mode = Editing ("parent", EditCaret.EndOfText) }
    let posted, _ =
        UpdateHelpers.commitTextEdit parentId "parent" "parent next" model
    match posted.mode with
    | Editing (text, _) -> Assert.Equal("parent next", text)
    | _ -> failwith "expected Editing"
    Assert.Equal("parent next", posted.graph.nodes.[parentId].text)
    Assert.NotEmpty(posted.syncInfo.pending)

[<Fact>]
let ``commitTextEdit keeps the field caret through the pause post`` () =
    let parentId, browser, siteMap, nextId = parsedEmptyParent ()
    let caret = EditCaret.Utf16Index 2
    let model =
        { modelFor browser siteMap nextId parentId with
            mode = Editing ("parent", caret) }
    let posted, _ =
        UpdateHelpers.commitTextEdit parentId "parent" "parent next" model
    match posted.mode with
    | Editing (text, postedCaret) ->
        Assert.Equal("parent next", text)
        Assert.Equal(caret, postedCaret)
    | _ -> failwith "expected Editing"
    Assert.True(
        EditingCaretPreserve.shouldPreserveDomCaret (Some model) posted)

/// Zoom shows one row, so that row is both the first and the last visible row.
let private editingEdgeRow (caret: EditCaret) =
    let graph0 = Graph.create ()
    let zoomId = NodeId.New()
    let rowId = NodeId.New()
    let zoom = Node.Create(zoomId, text = "zoom", owner = graph0.root)
    let row = Node.Create(rowId, text = "parent", owner = zoomId)
    let browser =
        graph0
        |> Graph.addDetachedNode zoom
        |> Graph.addDetachedNode row
        |> Graph.replace graph0.root 0 [] [ ChildNode.owner zoomId ]
        |> requireOk "edge zoom"
        |> Graph.replace zoomId 0 [] [ ChildNode.owner rowId ]
        |> requireOk "edge row"
    let siteMap, nextId =
        ViewModel.buildSiteMapFrom browser zoomId (Sid 0)
    let rows = ViewModel.getVisibleRowInstanceIds siteMap
    if rows.Length <> 1 then
        failwith $"expected one visible row, got {rows.Length}"
    let sel =
        ViewModel.singleSelection browser siteMap rowId
        |> Option.defaultWith (fun () -> failwith "edge row selection")
    { modelFor browser siteMap nextId zoomId with
        mode = Editing ("parent", caret)
        selectedNodes = Some sel }

let private assertStaysEditingAt
    (expectedCaret: EditCaret)
    (model: VM)
    (next: VM, effects: Effect list)
    =
    match next.mode with
    | Editing (text, caret) ->
        Assert.Equal("parent", text)
        Assert.Equal(expectedCaret, caret)
    | _ -> failwith "expected Editing"
    Assert.Equal(model.selectedNodes, next.selectedNodes)
    Assert.Empty(effects)
    Assert.Empty(next.syncInfo.pending)

[<Fact>]
let ``Arrow up on the first visible row moves the caret to the start`` () =
    let caret = EditCaret.Utf16Index 2
    let model = editingEdgeRow caret
    let moved =
        UpdateEdit.moveEditUpAtClientX 0.0 model
    assertStaysEditingAt (EditCaret.Utf16Index 0) model moved

[<Fact>]
let ``Arrow down on the last visible row moves the caret to the end`` () =
    let caret = EditCaret.Utf16Index 2
    let model = editingEdgeRow caret
    let moved =
        UpdateEdit.moveEditDownAtClientX 0.0 model
    assertStaysEditingAt EditCaret.EndOfText model moved

let private trashTwinWorkspace () =
    let wsId = NodeId.New()
    let firstId = NodeId.New()
    let secondId = NodeId.New()
    let previousId = NodeId.New()
    let mkNode id kind name owner text =
        Node.Create(
            id,
            text = text,
            name = Filename.create name,
            owner = owner,
            kind = Special kind,
            documentState = (if kind = Workspace then Current else Unparsed))
    let place parentId childId graph =
        let len = (Graph.children graph parentId).Length
        Graph.replace parentId len [] [ ChildNode.owner childId ] graph
        |> requireOk "place"
    let serverGraph =
        Graph.create ()
        |> Graph.addDetachedNode (mkNode wsId Workspace "home" Graph.workspacesId "home")
        |> Graph.addDetachedNode (mkNode firstId File "notes.txt" wsId "")
        |> Graph.addDetachedNode (mkNode secondId File "other.txt" wsId "")
        |> Graph.addDetachedNode (mkNode previousId File "notes.txt" Graph.trashId "")
        |> place Graph.workspacesId wsId
        |> place wsId firstId
        |> place wsId secondId
        |> place Graph.trashId previousId
    serverGraph, wsId, firstId, secondId

let private localDeleteAt (parentId: NodeId) (index: int) (model: VM) =
    let classified =
        ViewModelDeleteOps.classifyDeleteForChildSpan
            model.graph parentId index (index + 1)
    let ops = ViewModelDeleteOps.planDeleteChildSpan model.graph classified
    let event = ClientHistory.mintChange "Delete" ops
    let nextState, pending =
        SyncLogic.applyLocalEvent event (UpdateHelpers.clientSyncState model)
        |> requireOk "applyLocalEvent"
    let nextSync, effects =
        SyncPlanner.enqueuePending pending model.eventId model.syncInfo
    let nextModel =
        { model with
            graph = nextState.graph
            history = nextState.history
            syncInfo = nextSync }
        |> UpdateHelpers.withSiteMap
    nextModel, pending, effects

let private serverAmendDelete
    (eventId: EventId)
    (posted: Ev)
    (serverState: GraphAtEvent)
    =
    let ops = Ev.ops posted |> Option.defaultValue []
    let stamped = { posted with id = eventId }
    match ChangeAmendment.applyPosted false eventId stamped ops serverState with
    | ApplyResult.Changed next, amended, appliedOps ->
        Assert.True(amended)
        let stored = { stamped with body = EventBody.Change appliedOps }
        { next with eventId = eventId }, stored
    | other -> failwith $"server amend delete failed: {other}"

let private ackFor (eventId: EventId) (stored: Ev) : ChangeSuccessResponse =
    { eventId = eventId
      buildEpochSec = 1
      pageBuildEpochSec = 1
      apiVersion = ApiVersion.current
      isReady = true
      externalChanges = true
      events = [ stored ]
      message = None
      bootstrapHash = None
      nodes = []
      childMap = Map.empty }

let private firstPollEffect (effects: Effect list) =
    effects
    |> List.tryPick (function
        | PollServer id -> Some id
        | _ -> None)

[<Fact>]
let ``consecutive Deletes across amended catch-up Poll converge without ServerRejected`` () =
    let serverGraph0, wsId, firstId, secondId = trashTwinWorkspace ()
    let browser0 = ResidentProjection.visibleClosureGraph (Some firstId) serverGraph0
    let siteMap0, nextId0 = ViewModel.buildSiteMapFrom browser0 browser0.root (Sid 0)
    let model0 =
        { modelFor browser0 siteMap0 nextId0 browser0.root with
            syncInfo = { SyncInfo.initial with hasGraphAtEvent = true } }
    let model1, del1, eff1 = localDeleteAt wsId 0 model0
    Assert.True(submitsBatch eff1)
    let id1 = EventIdFixtures.storedId 1
    let server1, stored1 =
        serverAmendDelete id1 del1 { graph = serverGraph0; eventId = EventId.zero }
    let model2, eff2 =
        Update.update (SysMsg (SubmitResponse ([ del1 ], ackFor id1 stored1))) model1
    Assert.True(model2.syncInfo.catchUp.IsSome)
    Assert.Equal(Some EventId.zero, firstPollEffect eff2)
    let model3, del2, eff3 = localDeleteAt wsId 0 model2
    Assert.False(submitsBatch eff3)
    Assert.Equal<Ev list>([ del2 ], model3.syncInfo.pending)
    let _, model4, eff4 = applyPoll (pollAt id1 [ stored1 ]) model3
    Assert.True(submitsBatch eff4)
    Assert.True(model4.syncInfo.catchUp.IsSome)
    Assert.Equal(Some id1, model4.syncInfo.catchUp |> Option.map (fun c -> c.eventId))
    let id2 = EventIdFixtures.storedId 2
    let server2, stored2 = serverAmendDelete id2 del2 server1
    let model5, eff5 =
        Update.update (SysMsg (SubmitResponse ([ del2 ], ackFor id2 stored2))) model4
    Assert.NotEqual(ServerRejected, model5.syncInfo.syncState)
    Assert.Empty(model5.syncInfo.pending)
    Assert.Equal(Some id1, firstPollEffect eff5)
    let _, finalModel, _ = applyPoll (pollAt id2 [ stored2 ]) model5
    Assert.Equal(Idle, finalModel.syncInfo.syncState)
    Assert.Empty(finalModel.syncInfo.pending)
    Assert.True(finalModel.syncInfo.catchUp.IsNone)
    match finalModel.lastCmdResult with
    | Some (CmdLastResult.Error (_, msg)) -> failwith $"unexpected error: {msg}"
    | _ -> ()
    Assert.Equal<ChildNode list>(
        [ ChildNode.owner firstId; ChildNode.owner secondId ],
        Graph.children server2.graph Graph.trashId)
    Assert.Equal<ChildNode list>(
        Graph.children server2.graph Graph.trashId,
        Graph.children finalModel.graph Graph.trashId)
    Assert.Equal<ChildNode list>([], Graph.children finalModel.graph wsId)

let private wireRoundTripNode (node: Node) : Node =
    let json =
        Thoth.Json.Newtonsoft.Encode.toString 0 (Serialization.encodeNode node)
    match Thoth.Json.Newtonsoft.Decode.fromString Serialization.decodeNode json with
    | Ok decoded -> decoded
    | Error err -> failwith $"wireRoundTripNode failed: {err}"

let private pollAnswerFor (server: Graph) (ids: NodeId list) : SyncResponse =
    let edges, nodes = ResidentProjection.wantAnswer server ids
    { events = []
      nodes = nodes |> List.map wireRoundTripNode
      childMap = edges }

[<Fact>]
let ``Poll arrivals complete zoomIngress breadcrumb to ROOT along zoomRoot owner chain`` () =
    let grandId, parentId, refParentId, leafId =
        NodeId.New(), NodeId.New(), NodeId.New(), NodeId.New()
    let server =
        Graph.create ()
        |> Graph.addDetachedNode (Node.Create(grandId, text = "grand", owner = Graph.rootId))
        |> Graph.addDetachedNode (Node.Create(parentId, text = "parent", owner = grandId))
        |> Graph.addDetachedNode (Node.Create(refParentId, text = "refParent", owner = grandId))
        |> Graph.addDetachedNode (Node.Create(leafId, text = "leaf", owner = parentId))
        |> Graph.replace Graph.rootId 0 [] [ ChildNode.owner grandId ]
        |> requireOk "root"
        |> Graph.replace grandId 0 [] [ ChildNode.owner parentId; ChildNode.owner refParentId ]
        |> requireOk "grand"
        |> Graph.replace parentId 0 [] [ ChildNode.owner leafId ]
        |> requireOk "parent"
        |> Graph.replace refParentId 0 [] [ ChildNode.ofOwnership Ownership.Ref leafId ]
        |> requireOk "refParent"
    let baseBrowser = ResidentProjection.visibleClosureGraph None server
    let leafEdges, leafNodes = ResidentProjection.wantAnswer server [ leafId ]
    let browser0 =
        ResidentProjection.installWantAnswer
            leafEdges
            (leafNodes |> List.map wireRoundTripNode)
            baseBrowser
        |> requireOk "install leaf"
    let siteMap0, nextId0 = ViewModel.buildSiteMapFrom browser0 leafId (Sid 0)
    let model0 = modelFor browser0 siteMap0 nextId0 leafId
    Assert.Equal<NodeId list>([ parentId ], UpdateHelpers.currentWant model0)
    let model1, effects1 =
        Update.update
            (SysMsg (PollDone (None, pollAnswerFor server [ parentId ], None, Some EventId.zero)))
            model0
    Assert.Equal<(NodeId * int) list>([ (parentId, 0) ], model1.zoomIngress)
    Assert.Equal<NodeId list>([ grandId ], UpdateHelpers.currentWant model1)
    Assert.Contains(effects1, function | PollServer _ -> true | _ -> false)
    let model2, _ =
        Update.update
            (SysMsg (PollDone (None, pollAnswerFor server [ grandId ], None, Some EventId.zero)))
            model1
    Assert.Equal<NodeId list>(
        [ Graph.rootId; grandId; parentId; leafId ],
        ViewModel.zoomIngressPathIds leafId model2.zoomIngress)
    Assert.Equal<NodeId list>([], UpdateHelpers.currentWant model2)
    let refEdges, refNodes = ResidentProjection.wantAnswer server [ refParentId ]
    let refBrowser =
        ResidentProjection.installWantAnswer
            refEdges
            (refNodes |> List.map wireRoundTripNode)
            browser0
        |> requireOk "install refParent"
    let refSite, refNext = ViewModel.buildSiteMapFrom refBrowser leafId (Sid 0)
    let refModel0 =
        { modelFor refBrowser refSite refNext leafId with
            zoomIngress = [ (refParentId, 0) ] }
    let refModel1, _ =
        Update.update
            (SysMsg (PollDone (None, pollAnswerFor server [ grandId ], None, Some EventId.zero)))
            refModel0
    Assert.Equal<NodeId list>(
        [ Graph.rootId; grandId; refParentId; leafId ],
        ViewModel.zoomIngressPathIds leafId refModel1.zoomIngress)

let private emptySyncResponse : SyncResponse =
    { events = []
      nodes = []
      childMap = Map.empty }

let private hasPollServer (effects: Effect list) =
    effects |> List.exists (function | PollServer _ -> true | _ -> false)

let private hasPollServerAt (eventId: EventId) (effects: Effect list) =
    effects |> List.exists (function | PollServer id -> id = eventId | _ -> false)

let private addLinearChain (parentId: NodeId) (labels: string list) (graph: Graph) =
    let folder (g, prev, acc) label =
        let id = NodeId.New()
        let node = Node.Create(id, text = label, owner = prev)
        let g' =
            ResidentProjection.installWantAnswer
                (Map.ofList [ id, [] ])
                [ node ]
                g
            |> requireOk "chain node"
            |> Graph.replace prev 0 [] [ ChildNode.owner id ]
            |> requireOk "chain edge"
        g', id, id :: acc
    let gFinal, _, rev = labels |> List.fold folder (graph, parentId, [])
    gFinal, List.rev rev

[<Fact>]
let ``PollDone pages past unanswered Absent ids to fetch later visible placeholders`` () =
    let zoomId = NodeId.New()
    let childIds = [ for _ in 0 .. 104 -> NodeId.New() ]
    let missing100 = List.take 100 childIds
    let present5 = List.skip 100 childIds
    let presentNodes =
        present5 |> List.mapi (fun i id -> Node.Create(id, text = $"c{100 + i}", owner = zoomId))
    let server =
        ResidentProjection.installWantAnswer
            (Map.ofList
                ((zoomId, ChildNode.owners childIds)
                 :: (present5 |> List.map (fun id -> id, []))))
            (Node.Create(zoomId, text = "zoom", owner = Graph.rootId) :: presentNodes)
            (Graph.create ())
        |> requireOk "server"
    let browser0 =
        ResidentProjection.installWantAnswer
            (Map.ofList [ zoomId, ChildNode.owners childIds ])
            [ Node.Create(zoomId, text = "zoom", owner = Graph.rootId) ]
            (Graph.create ())
        |> requireOk "browser0"
    let siteMap0, nextId0 = ViewModel.buildSiteMapFrom browser0 zoomId (Sid 0)
    let model0 =
        { modelFor browser0 siteMap0 nextId0 zoomId with
            syncInfo =
                { SyncInfo.initial with
                    syncState = Polling
                    hasGraphAtEvent = true } }
    Assert.Equal<NodeId list>(missing100, UpdateHelpers.currentWant model0)
    let model1, effects1 =
        Update.update
            (SysMsg (PollDone (None, emptySyncResponse, None, Some EventId.zero)))
            model0
    Assert.Equal<Set<NodeId>>(Set.ofList missing100, model1.syncInfo.unansweredWantIds)
    Assert.Equal<NodeId list>(present5, UpdateHelpers.currentWant model1)
    Assert.Equal(Polling, model1.syncInfo.syncState)
    Assert.True(hasPollServer effects1)
    let model2, effects2 =
        Update.update
            (SysMsg (PollDone (None, pollAnswerFor server present5, None, Some EventId.zero)))
            model1
    for id in present5 do
        Assert.True(Map.containsKey id model2.graph.nodes)
        Assert.True(GraphChildren.isLoaded model2.graph id)
    Assert.Empty(UpdateHelpers.currentWant model2)
    Assert.Equal(Idle, model2.syncInfo.syncState)
    Assert.False(hasPollServer effects2)
    let oneMissing = NodeId.New()
    let failGraph =
        ResidentProjection.installWantAnswer
            (Map.ofList [ zoomId, [ ChildNode.owner oneMissing ] ])
            [ Node.Create(zoomId, text = "zoom", owner = Graph.rootId) ]
            (Graph.create ())
        |> requireOk "failGraph"
    let failSite, failNext = ViewModel.buildSiteMapFrom failGraph zoomId (Sid 0)
    let failModel0 =
        { modelFor failGraph failSite failNext zoomId with
            syncInfo = { SyncInfo.initial with syncState = Polling; hasGraphAtEvent = true } }
    let failModel1, failEffects =
        Update.update (SysMsg (PollDone (None, emptySyncResponse, None, None))) failModel0
    Assert.Empty(failModel1.syncInfo.unansweredWantIds)
    Assert.False(hasPollServer failEffects)

[<Fact>]
let ``non-Notice Server Event clears unansweredWantIds so newly created Node can be wanted`` () =
    let zoomId = NodeId.New()
    let missingId = NodeId.New()
    let browser0 =
        ResidentProjection.installWantAnswer
            (Map.ofList [ zoomId, [ ChildNode.owner missingId ] ])
            [ Node.Create(zoomId, text = "zoom", owner = Graph.rootId) ]
            (Graph.create ())
        |> requireOk "browser0"
    let siteMap0, nextId0 = ViewModel.buildSiteMapFrom browser0 zoomId (Sid 0)
    let model0 =
        { modelFor browser0 siteMap0 nextId0 zoomId with
            syncInfo = { SyncInfo.initial with syncState = Polling; hasGraphAtEvent = true } }
    let model1, _ =
        Update.update
            (SysMsg (PollDone (None, emptySyncResponse, None, Some EventId.zero)))
            model0
    Assert.Equal<Set<NodeId>>(Set.singleton missingId, model1.syncInfo.unansweredWantIds)
    Assert.Empty(UpdateHelpers.currentWant model1)
    Assert.Equal(Idle, model1.syncInfo.syncState)
    let noticeId = EventIdFixtures.storedId 1
    let noticeResp =
        { emptySyncResponse with
            events = [ loggedNotice noticeId (Notice.NodePersisting zoomId) ] }
    let model2, _ =
        Update.update
            (SysMsg (PollDone (None, noticeResp, None, Some noticeId)))
            { model1 with syncInfo = { model1.syncInfo with syncState = Polling } }
    Assert.Equal<Set<NodeId>>(Set.singleton missingId, model2.syncInfo.unansweredWantIds)
    Assert.Empty(UpdateHelpers.currentWant model2)
    let changeId = EventIdFixtures.storedId 2
    let changeResp =
        { emptySyncResponse with
            events =
                [ { changeEvent "Edit" [ Op.SetText(zoomId, "zoom", "zoom updated") ] with
                        id = changeId } ] }
    let model3, _ =
        Update.update
            (SysMsg (PollDone (None, changeResp, None, Some changeId)))
            { model2 with syncInfo = { model2.syncInfo with syncState = Polling } }
    Assert.Empty(model3.syncInfo.unansweredWantIds)
    Assert.Equal<NodeId list>([ missingId ], UpdateHelpers.currentWant model3)

[<Fact>]
let ``unfolding a row with Absent children immediately starts PollServer`` () =
    let zoomId = NodeId.New()
    let baseGraph =
        ResidentProjection.installWantAnswer
            (Map.ofList [ zoomId, [] ])
            [ Node.Create(zoomId, text = "zoom", owner = Graph.rootId) ]
            (Graph.create ())
        |> requireOk "zoom"
    let fullGraph, chain =
        addLinearChain zoomId [ "branch"; "l1"; "l2"; "l3"; "l4"; "deep" ] baseGraph
    let branchId = chain.[0]
    let l4Id = chain.[4]
    let deepId = chain.[5]
    let browser =
        Graph.fromNodes
            fullGraph.root
            (Map.remove deepId fullGraph.nodes)
            (Map.remove deepId fullGraph.childMap)
    Assert.True(GraphChildren.isLoaded browser l4Id)
    let siteMap, nextId = ViewModel.buildSiteMapFrom browser zoomId (Sid 0)
    let branchInst = findInstanceId branchId siteMap
    let model0 =
        { modelFor browser siteMap nextId zoomId with
            syncInfo = { SyncInfo.initial with syncState = Idle; hasGraphAtEvent = true } }
    Assert.Empty(UpdateHelpers.currentWant model0)
    let unfolded, effects =
        Update.update (ApplyOp (UpdateOps.toggleFoldOp branchInst)) model0
    Assert.Equal<NodeId list>([ deepId ], UpdateHelpers.currentWant unfolded)
    Assert.Equal(Polling, unfolded.syncInfo.syncState)
    Assert.True(hasPollServerAt model0.eventId effects)
    let coldModel =
        { model0 with syncInfo = { model0.syncInfo with hasGraphAtEvent = false } }
    let _, coldEffects =
        Update.update (ApplyOp (UpdateOps.toggleFoldOp branchInst)) coldModel
    Assert.False(hasPollServer coldEffects)

[<Fact>]
let ``picking a server Find hit immediately starts PollServer for its Absent children`` () =
    SearchDialog.resetSearchResults ()
    let middleId, hitId, absentLeafId = NodeId.New(), NodeId.New(), NodeId.New()
    let middle = Node.Create(middleId, text = "middle", owner = Graph.rootId)
    let hit = Node.Create(hitId, text = "findme", owner = middleId)
    let model0 =
        { modelFor (Graph.create ()) ViewModelSiteMap.emptySiteMap (Sid 1) Graph.rootId with
            syncInfo = { SyncInfo.initial with syncState = Idle; hasGraphAtEvent = true }
            mode =
                SearchDialog
                    { invokedCommand = "Find"
                      query = "findme"
                      selectedIndex = 0
                      returnTo = Selecting
                      onPick = ViewModelSearch.searchPickSetRoot
                      serverHitIds = [] } }
    let reply: SearchPicture.Reply = { ids = [ hitId ]; matchKey = SearchPicture.Text "findme" }
    let carried: SearchPicture.CarriedWant =
        { nodes = [ hit; middle ]
          childMap =
            Map.ofList
                [ middleId, [ ChildNode.owner hitId ]
                  hitId, [ ChildNode.owner absentLeafId ] ] }
    let installed, _ =
        SearchDialog.applyServerReply ViewModelSearch.searchHitCap reply carried model0
    let picked, effects =
        Update.update (ApplyOp (SearchDialog.runSearchSelectionOp installed.mode)) installed
    Assert.Equal(hitId, picked.zoomRoot)
    Assert.Equal<NodeId list>([ absentLeafId ], UpdateHelpers.currentWant picked)
    Assert.Equal(Polling, picked.syncInfo.syncState)
    Assert.True(hasPollServerAt picked.eventId effects)

[<Fact>]
let ``LoadDone and CommandDone immediately start PollServer when currentWant is non-empty`` () =
    let dirId, absentChildId = NodeId.New(), NodeId.New()
    let browser0 =
        ResidentProjection.installWantAnswer
            (Map.ofList [ dirId, [] ])
            [ Node.Create(dirId, text = "dir", owner = Graph.rootId) ]
            (Graph.create ())
        |> requireOk "dir"
    let siteMap0, nextId0 = ViewModel.buildSiteMapFrom browser0 dirId (Sid 0)
    let rev1 = EventIdFixtures.storedId 1
    let addChildEv =
        { changeEvent "Parse" [ Op.Replace(dirId, [], [ ChildNode.owner absentChildId ]) ] with
            id = rev1 }
    let loadingModel =
        { modelFor browser0 siteMap0 nextId0 dirId with
            syncInfo = { SyncInfo.initial with syncState = Loading; hasGraphAtEvent = true } }
    let loadResp = { emptySyncResponse with events = [ addChildEv ] }
    let afterLoad, loadEffects =
        Update.update (SysMsg (LoadDone (None, loadResp, rev1, Some true))) loadingModel
    Assert.Equal(Polling, afterLoad.syncInfo.syncState)
    Assert.True(hasPollServerAt rev1 loadEffects)
    let idleModel =
        { modelFor browser0 siteMap0 nextId0 dirId with
            syncInfo = { SyncInfo.initial with syncState = Idle; hasGraphAtEvent = true } }
    let afterCmd, cmdEffects =
        Update.update (SysMsg (CommandDone [ addChildEv ])) idleModel
    Assert.Equal(Polling, afterCmd.syncInfo.syncState)
    Assert.Contains(cmdEffects, function | RequestWorkspaceRemotes -> true | _ -> false)
    Assert.True(hasPollServerAt afterCmd.eventId cmdEffects)

[<Fact>]
let ``PollDone installs fill-only Want answers while Loading Uploading or DataOutdated`` () =
    let zoomId, absentId, grandAbsentId = NodeId.New(), NodeId.New(), NodeId.New()
    let browser0 =
        ResidentProjection.installWantAnswer
            (Map.ofList [ zoomId, [ ChildNode.owner absentId ] ])
            [ Node.Create(zoomId, text = "zoom", owner = Graph.rootId) ]
            (Graph.create ())
        |> requireOk "zoom"
    let siteMap0, nextId0 = ViewModel.buildSiteMapFrom browser0 zoomId (Sid 0)
    let wantResp: SyncResponse =
        { events = []
          nodes = [ Node.Create(absentId, text = "arrived", owner = zoomId) ]
          childMap = Map.ofList [ absentId, [ ChildNode.owner grandAbsentId ] ] }
    let loadingModel =
        { modelFor browser0 siteMap0 nextId0 zoomId with
            syncInfo = { SyncInfo.initial with syncState = Loading; hasGraphAtEvent = true } }
    let afterLoading, loadingEffects =
        Update.update
            (SysMsg (PollDone (None, wantResp, Some true, Some EventId.zero)))
            loadingModel
    Assert.True(Map.containsKey absentId afterLoading.graph.nodes)
    Assert.True(GraphChildren.isLoaded afterLoading.graph absentId)
    Assert.Equal(Loading, afterLoading.syncInfo.syncState)
    Assert.False(hasPollServer loadingEffects)
    let uploadingModel =
        { modelFor browser0 siteMap0 nextId0 zoomId with
            syncInfo = { SyncInfo.initial with syncState = Uploading; hasGraphAtEvent = true } }
    let afterUploading, uploadingEffects =
        Update.update
            (SysMsg (PollDone (None, wantResp, Some true, Some EventId.zero)))
            uploadingModel
    Assert.True(Map.containsKey absentId afterUploading.graph.nodes)
    Assert.Equal(Uploading, afterUploading.syncInfo.syncState)
    Assert.False(hasPollServer uploadingEffects)
    let localEdit = changeEvent "Edit" [ Op.SetText(zoomId, "zoom", "local") ]
    let pendingModel =
        { modelFor browser0 siteMap0 nextId0 zoomId with
            syncInfo =
                { SyncInfo.initial with
                    syncState = Polling
                    pending = [ localEdit ]
                    hasGraphAtEvent = true } }
    let afterPending, pendingEffects =
        Update.update
            (SysMsg (PollDone (Some DataOutdated, wantResp, Some true, Some EventId.zero)))
            pendingModel
    Assert.True(Map.containsKey absentId afterPending.graph.nodes)
    Assert.Equal(DataOutdated, afterPending.syncInfo.syncState)
    Assert.Equal<Ev list>([ localEdit ], afterPending.syncInfo.pending)
    Assert.False(hasPollServer pendingEffects)
    let emptyPendingModel =
        { modelFor browser0 siteMap0 nextId0 zoomId with
            syncInfo =
                { SyncInfo.initial with
                    syncState = Polling
                    pending = []
                    hasGraphAtEvent = true } }
    let afterEmpty, emptyEffects =
        Update.update
            (SysMsg (PollDone (Some DataOutdated, wantResp, Some true, Some EventId.zero)))
            emptyPendingModel
    Assert.True(Map.containsKey absentId afterEmpty.graph.nodes)
    Assert.Equal<NodeId list>([ grandAbsentId ], UpdateHelpers.currentWant afterEmpty)
    Assert.Equal(Polling, afterEmpty.syncInfo.syncState)
    Assert.True(hasPollServer emptyEffects)

