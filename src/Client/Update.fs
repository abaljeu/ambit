module Gambol.Client.Update

open Gambol.Shared
open Gambol.Shared.ViewModel
open Gambol.Client.JsInterop
open Gambol.Client.UpdateCodec
open Gambol.Client.UpdateHelpers
open Gambol.Client.UpdateOps
open Gambol.Client.UpdateActorLive

let encodePendingBatchBody = UpdateCodec.encodePendingBatchBody
let decodeStateResponse = UpdateCodec.decodeStateResponse
let decodeChangeSuccessResponse = UpdateCodec.decodeChangeSuccessResponse
let currentFile = UpdateHelpers.currentFile

// ---------------------------------------------------------------------------
// update : Msg -> VM -> VM * Effect list
// ---------------------------------------------------------------------------

let private rejectPending detail (model: VM) : VM * Effect list =
    let err = Some (CmdLastResult.Error (None, detail))
    if model.syncInfo.pending.IsEmpty then
        { model with lastCmdResult = err }, []
    else
        { model with
            lastCmdResult = err
            syncInfo =
                model.syncInfo
                |> SyncInfo.withPending []
                |> SyncInfo.withSyncState ServerRejected },
        [ SavePendingQueue [] ]

type private AppliedSubmit =
    { state: ClientSyncState
      syncInfo: SyncInfo
      effects: Effect list
      suffixOps: Op list
      needsCatchUp: bool }

type private SubmitReconciliation =
    { outcome: AckReconcile
      needsCatchUp: bool }

let private reconcileSubmit
    (submitted: Ev list)
    (response: ChangeSuccessResponse)
    (model: VM)
    : SubmitReconciliation =
    let needsCatchUp =
        response.externalChanges
        || not (SyncLogic.isConfirmationEcho submitted response.events)
    let state = clientSyncState model
    let outcome =
        if needsCatchUp then
            SyncLogic.reconcileExternalAck
                submitted response.eventId state model.syncInfo
        else
            SyncLogic.reconcileAck
                submitted response.events response.eventId state model.syncInfo
    { outcome = outcome
      needsCatchUp = needsCatchUp }

let private applyIgnoredSubmitAnswer
    (requestedWant: NodeId list)
    (response: ChangeSuccessResponse)
    (model: VM)
    : VM * Effect list =
    match
        SyncAnswer.applyChangeSuccess response (clientSyncState model)
    with
    | Error _ ->
        { model with
            syncInfo = SyncInfo.withSyncState DataOutdated model.syncInfo },
        []
    | Ok answered ->
        (withAppliedSync answered model
         |> withSiteMapAfterServerSync
         |> adjustModeAfterServerApply model.graph,
         [])
        |> SyncAnswer.finishWantReply
            requestedWant
            (SyncLogic.changeSuccessToSync response)

let private finishAppliedSubmit
    (requestedWant: NodeId list)
    (response: ChangeSuccessResponse)
    (model: VM) (applied: AppliedSubmit) : VM * Effect list =
    let applied =
        match SyncAnswer.applyChangeSuccess response applied.state with
        | Ok state -> { applied with state = state }
        | Error _ ->
            { applied with
                syncInfo =
                    SyncInfo.withSyncState DataOutdated applied.syncInfo
                effects = [] }
    let updated =
        { model with
            graph = applied.state.graph
            eventId = applied.state.eventId
            history = applied.state.history
            syncInfo = applied.syncInfo
            lastCmdResult =
                match response.message with
                | Some msg -> Some(CmdLastResult.Detail(None, msg))
                | None -> model.lastCmdResult }
        |> withSiteMapAfterServerSync
    let updated', autoEffects =
        UpdateWorkspaceDownload.accumulateAutoDownloadFromOps
            applied.suffixOps updated
    let updated' = withLaunchResults response.events updated'
    let nextSync, pollEffects =
        if
            applied.syncInfo.pending.IsEmpty
            && applied.syncInfo.catchUp.IsSome
        then
            SyncPlanner.tryStartPoll model.eventId applied.syncInfo
        else
            applied.syncInfo, []
    ({ updated' with syncInfo = nextSync },
     SavePendingQueue nextSync.pending
     :: applied.effects @ pollEffects @ autoEffects)
    |> SyncAnswer.finishWantReply
        requestedWant
        (SyncLogic.changeSuccessToSync response)

let private downloadPolledOps (events: Ev list) (model: VM) : VM * Effect list =
    UpdateWorkspaceDownload.accumulateAutoDownloadFromOps
        (List.collect SyncLogic.opsForDownload events)
        model

let private eventsAreNotices (events: Ev list) =
    not (SyncAnswer.eventsHaveNonNotice events)

let private keepDataOutdated (readyModel: VM) (si: SyncInfo) : VM * Effect list =
    { readyModel with
        syncInfo = SyncInfo.withSyncState DataOutdated si },
    []

/// A failed undo names the edit, stops sync, and the existing alert says to reload.
let private applyFailure (detail: string) (model: VM) (si: SyncInfo) =
    if ResidentProjection.isPendingUndoFailure detail then
        rejectPending detail { model with syncInfo = si }
    else
        keepDataOutdated model si

/// Apply a submit that tryStartSubmit starts. An empty list leaves the model.
let private appendStartedSubmit (model: VM) (effects: Effect list) : VM * Effect list =
    let syncInfo, more =
        SyncPlanner.tryStartSubmit model.eventId model.syncInfo
    match more with
    | [] -> model, effects
    | _ -> { model with syncInfo = syncInfo }, effects @ more

/// Apply a Notice tail, keep the pending queue, and submit that queue.
let private submitPendingAfterNotices
    (syncResponse: SyncResponse)
    (readyModel: VM)
    (si: SyncInfo)
    : VM * Effect list =
    match
        SyncLogic.applySyncResponse
            syncResponse
            (clientSyncState readyModel)
    with
    | Error msg -> applyFailure msg readyModel si
    | Ok newState ->
        let applied =
            { readyModel with
                graph = newState.graph
                eventId = newState.eventId
                syncInfo = si }
            |> withSiteMapAfterServerSync
        appendStartedSubmit applied []

/// Empty pending and an empty event list leave the Idle sync state in si.
/// A Notice tail with a pending queue applies, keeps that queue, and submits.
/// Any other pending queue stays DataOutdated. Fill-only Want answers install either way.
let private applyPollDataOutdated
    (events: Ev list)
    (syncResponse: SyncResponse)
    (readyModel: VM)
    (si: SyncInfo)
    : VM * Effect list =
    if not readyModel.syncInfo.pending.IsEmpty then
        if events.IsEmpty || not (eventsAreNotices events) then
            keepDataOutdated (SyncAnswer.installFillOnly syncResponse readyModel) si
        else
            submitPendingAfterNotices syncResponse readyModel si
    elif events.IsEmpty then
        { SyncAnswer.installFillOnly syncResponse readyModel with syncInfo = si }, []
    else
        match
            SyncLogic.applySyncResponse
                syncResponse
                (clientSyncState readyModel)
        with
        | Error msg -> applyFailure msg readyModel si
        | Ok newState ->
            consoleLog (
                "[Gambol sync] PollDone autoSync applied="
                + string events.Length
                + " newRev="
                + string newState.eventId.Value)
            let synced =
                withAppliedResult events newState si readyModel
                |> withSiteMapAfterServerSync
                |> adjustModeAfterServerApply readyModel.graph
            downloadPolledOps events synced

let private applySubmitResponse
    (submitted: Ev list)
    (response: ChangeSuccessResponse)
    (model: VM)
    : VM * Effect list =
    match model.syncInfo.syncState with
    | ServerRejected | CodeOutdated | DataOutdated ->
        consoleLog (
            "[Gambol sync] SubmitResponse IGNORED blocked-risk serverAck="
            + string response.eventId.Value
            + " modelRev=" + string model.eventId.Value)
        model, []
    | _ ->
        let requestedWant = currentWant model
        let reconciliation = reconcileSubmit submitted response model
        match reconciliation.outcome with
        | AckReconcile.Ignored ->
            applyIgnoredSubmitAnswer requestedWant response model
        | AckReconcile.Rejected detail -> rejectPending detail model
        | AckReconcile.Applied (nextState, nextSync, submitEffects, suffixOps) ->
            consoleLog (
                "[Gambol sync] SubmitResponse apply prevRev="
                + string model.eventId.Value
                + " serverAck=" + string response.eventId.Value
                + " pendingNext=" + string nextSync.pending.Length
                + " external=" + string reconciliation.needsCatchUp)
            finishAppliedSubmit
                requestedWant
                response
                model
                { state = nextState
                  syncInfo = nextSync
                  effects = submitEffects
                  suffixOps = suffixOps
                  needsCatchUp = reconciliation.needsCatchUp }

let private updateNodeSearchQuery (query: string) (model: VM) : VM * Effect list =
    match model.mode with
    | SearchDialog s when s.query <> query ->
        Gambol.Client.SearchDialog.resetSearchResults ()
        let next =
            { model with
                mode =
                    SearchDialog
                        { s with
                            query = query
                            selectedIndex = 0
                            serverHitIds = [] } }
        next, [ ArmSearchQuietGap query ]
    | _ -> model, []

let private updateFileSearchQuery (query: string) (model: VM) : VM * Effect list =
    match model.mode with
    | FileSearchDialog s when s.query <> query ->
        Gambol.Client.FileSearchDialog.resetFileSearchResults ()
        { model with
            mode =
                FileSearchDialog { s with query = query; selectedIndex = 0 } },
        []
    | _ -> model, []

let private stateLoaded (response: StateResponse) (model: VM) : VM * Effect list =
    let graph = response.graph
    let zoomRoot = ViewModel.firstGraphChild graph
    let siteMap, nextId =
        ViewModel.buildSiteMapFrom graph zoomRoot (Sid 0)
    { graph = graph
      eventId = response.eventId
      history = ClientHistory.clear ()
      actorLiveFocusIds = response.seedLiveFocusIds
      selectedNodes = None
      mode = Selecting
      siteMap = siteMap
      nextSiteId = nextId
      zoomRoot = zoomRoot
      zoomIngress = ViewModel.ownerPathIngress graph zoomRoot
      clipboard = None
      desktopCapabilities = model.desktopCapabilities
      serverCapabilities = model.serverCapabilities
      desktopFileIndicator = BlankFileIndicator
      workspaceMappedLabels = model.workspaceMappedLabels
      workspaceRoots = model.workspaceRoots
      workspaceRemotes = model.workspaceRemotes
      workspaceSyncFacts = model.workspaceSyncFacts
      pendingAutoDownloads = []
      syncInfo =
        SyncInfo.initial
        |> SyncInfo.withServerReady response.isReady
        |> SyncInfo.withGraphAtEvent true
      lastCmdResult = None }, []

let private ackSyncRisk (model: VM) : VM * Effect list =
    { model with
        syncInfo = { model.syncInfo with syncRiskAcknowledged = true } },
    []

let private submitRejected (detail: string) (model: VM) : VM * Effect list =
    consoleLog (
        "[Gambol sync] SubmitRejected modelRev="
        + string model.eventId.Value
        + " pending="
        + string model.syncInfo.pending.Length
        + " detail="
        + detail)
    rejectPending detail model

let private submitNetworkError
    (baseEventId: EventId)
    (events: Ev list)
    (kind: SubmitNetworkErrorKind)
    (model: VM)
    : VM * Effect list =
    consoleLog (
        "[Gambol sync] SubmitNetworkError modelRev="
        + string model.eventId.Value
        + " pending="
        + string model.syncInfo.pending.Length
        + " kind="
        + string kind)
    if model.syncInfo.pending.IsEmpty then
        model, []
    else
        let n =
            match model.syncInfo.syncState with
            | Sending n -> n
            | WaitingToRetry (n, _, _) -> n
            | _ -> 1
        let delayMs = SyncRetry.retryDelayMs n kind
        { model with
            syncInfo =
                model.syncInfo
                |> SyncInfo.withSyncState
                    (WaitingToRetry (n, baseEventId, events)) },
        [ ScheduleRetry delayMs ]

let private setPollingActive (active: bool) (model: VM) : VM * Effect list =
    { model with
        syncInfo = { model.syncInfo with isPollingActive = active } },
    []

let private desktopCapabilitiesDetected
    (capabilities: DesktopCapabilities option)
    (model: VM)
    : VM * Effect list =
    let model' = { model with desktopCapabilities = capabilities }
    if DesktopCapabilities.canWorkspaceSync capabilities then
        model', [ RequestWorkspacePathSyncSnapshot ]
    else
        { model' with
            workspaceMappedLabels = Set.empty
            workspaceRoots = Map.empty
            workspaceSyncFacts = Map.empty },
        []

let private serverCapabilitiesDetected
    (capabilities: ServerCapabilities option)
    (model: VM)
    : VM * Effect list =
    { model with serverCapabilities = capabilities },
    [ RequestWorkspaceRemotes ]

let private workspaceRemotesReceived
    (remotes: Map<string, WorkspaceRemoteTip>)
    (model: VM)
    : VM * Effect list =
    let normalized =
        remotes
        |> Map.toList
        |> List.map (fun (label, tip) ->
            label.Trim().ToLowerInvariant(), tip)
        |> Map.ofList
    { model with workspaceRemotes = normalized }, []

let private desktopFileStatusReceived
    (nodeId: NodeId)
    (path: string)
    (status: DesktopFileStatus)
    (sourceModifiedUtc: System.DateTime option)
    (model: VM)
    : VM * Effect list =
    applyDesktopFileStatus nodeId path status sourceModifiedUtc model, []

let private workspacePathSyncSnapshotReceived
    (mappedLabels: Set<string>)
    (factsByLabel: Map<string, Map<string, WorkspaceSyncPathFact>>)
    (rootsByLabel: Map<string, string>)
    (model: VM)
    : VM * Effect list =
    let model' =
        ViewModel.applyWorkspacePathSyncSnapshot mappedLabels factsByLabel model
    { model' with workspaceRoots = rootsByLabel }, []

let private pollTick (model: VM) : VM * Effect list =
    if graphAtEventLoaded model then
        let si, effects =
            SyncPlanner.tryStartPoll
                (model.eventId)
                model.syncInfo
        { model with syncInfo = si }, effects
    else
        model, []

let private withReceivedReady (readyOpt: bool option) (model: VM) : VM =
    match readyOpt with
    | Some ready ->
        { model with
            syncInfo =
                model.syncInfo
                |> SyncInfo.withServerReady ready }
    | None -> model

let private commandError (message: string) (model: VM) : VM =
    { model with
        lastCmdResult = Some (CmdLastResult.Error (None, message)) }

let private attachFailureMessage
    (message: string option)
    (model: VM, effects: Effect list)
    : VM * Effect list =
    match message with
    | None -> model, effects
    | Some text -> commandError text model, effects

let private attachParseFailure
    (events: Ev list)
    (outcome: VM * Effect list)
    : VM * Effect list =
    attachFailureMessage (SyncLogic.parseFailedMessage events) outcome

let private attachPersistFailure
    (events: Ev list)
    (outcome: VM * Effect list)
    : VM * Effect list =
    outcome
    |> attachFailureMessage (SyncLogic.persistFailedMessage events)
    |> attachParseFailure events

let private pollWhileUploading
    (busy: SyncState)
    (stateOpt: SyncState option)
    (syncResponse: SyncResponse)
    (readyModel: VM)
    : VM * Effect list =
    let events = syncResponse.events
    match stateOpt with
    | Some DataOutdated
        when
            not events.IsEmpty
            && not (isAutoSyncBlocked readyModel) ->
        match
            SyncLogic.applySyncResponse
                syncResponse
                (clientSyncState readyModel)
        with
        | Error msg when ResidentProjection.isPendingUndoFailure msg ->
            applyFailure msg readyModel readyModel.syncInfo
        | Error _ -> readyModel, []
        | Ok newState ->
            let kept =
                withAppliedSync newState readyModel
                |> withActorCmdResult events
                |> withApplyDetail newState
                |> withSiteMapAfterServerSync
                |> adjustModeAfterServerApply readyModel.graph
            { kept with
                syncInfo = SyncInfo.withSyncState busy kept.syncInfo }
            |> downloadPolledOps events
    | _ -> SyncAnswer.installFillOnly syncResponse readyModel, []

type private SettledPoll =
    { syncResponse: SyncResponse
      responseEventId: EventId option
      readyModel: VM
      idleSync: SyncInfo }

let private installCatchUpBaselineWant
    (response: SyncResponse)
    (nextBaseline: CatchUpBaseline option)
    : Result<CatchUpBaseline option, string> =
    match nextBaseline with
    | None -> Ok None
    | Some baseline ->
        match
            ResidentProjection.installWantAnswer
                response.childMap
                response.nodes
                baseline.graph
        with
        | Error msg -> Error msg
        | Ok graph -> Ok (Some { baseline with graph = graph })

let private applyCatchUpAnswer
    (poll: SettledPoll)
    (newState: ClientSyncState)
    (nextBaseline: CatchUpBaseline option)
    : VM * Effect list =
    match SyncAnswer.apply poll.syncResponse newState with
    | Error msg -> applyFailure msg poll.readyModel poll.idleSync
    | Ok answeredState ->
        match installCatchUpBaselineWant poll.syncResponse nextBaseline with
        | Error msg -> applyFailure msg poll.readyModel poll.idleSync
        | Ok answeredBaseline ->
            consoleLog (
                "[Gambol sync] PollDone catchUp applied="
                + string poll.syncResponse.events.Length
                + " newRev="
                + string answeredState.eventId.Value)
            let synced =
                withAppliedResult
                    poll.syncResponse.events
                    answeredState
                    (poll.idleSync |> SyncInfo.withCatchUp answeredBaseline)
                    poll.readyModel
                |> withSiteMapAfterServerSync
                |> adjustModeAfterServerApply poll.readyModel.graph
            downloadPolledOps poll.syncResponse.events synced

let private applyCatchUpEvents
    (baseline: CatchUpBaseline)
    (poll: SettledPoll)
    : VM * Effect list =
    let events = poll.syncResponse.events
    let serverRev =
        poll.responseEventId |> Option.defaultValue baseline.eventId
    match
        SyncLogic.consumeCatchUpPollRetainingBaseline
            baseline
            events
            serverRev
            (clientSyncState poll.readyModel)
    with
    | Error msg -> applyFailure msg poll.readyModel poll.idleSync
    | Ok (newState, nextBaseline) ->
        applyCatchUpAnswer poll newState nextBaseline

let private applyEmptyCatchUp (poll: SettledPoll) : VM * Effect list =
    match
        SyncLogic.applySyncResponse
            poll.syncResponse
            (clientSyncState poll.readyModel)
    with
    | Error msg -> applyFailure msg poll.readyModel poll.idleSync
    | Ok answeredState ->
        withAppliedResult
            []
            answeredState
            (poll.idleSync |> SyncInfo.clearCatchUp)
            poll.readyModel
        |> withSiteMapAfterServerSync,
        []

let private applyUnstatedPoll (poll: SettledPoll) : VM * Effect list =
    let events = poll.syncResponse.events
    match
        SyncLogic.applySyncResponse
            poll.syncResponse
            (clientSyncState poll.readyModel)
    with
    | Error msg -> applyFailure msg poll.readyModel poll.idleSync
    | Ok answeredState ->
        withAppliedResult events answeredState poll.idleSync poll.readyModel
        |> withSiteMapAfterServerSync
        |> adjustModeAfterServerApply poll.readyModel.graph
        |> downloadPolledOps events

let private applyStatedPoll
    (stateOpt: SyncState option)
    (poll: SettledPoll)
    : VM * Effect list =
    match stateOpt with
    | None -> applyUnstatedPoll poll
    | Some CodeOutdated ->
        { poll.readyModel with
            syncInfo = SyncInfo.withSyncState CodeOutdated poll.idleSync },
        []
    | Some DataOutdated ->
        applyPollDataOutdated
            poll.syncResponse.events
            poll.syncResponse
            poll.readyModel
            poll.idleSync
    | Some s ->
        { poll.readyModel with
            syncInfo = SyncInfo.withSyncState s poll.idleSync },
        []

let private pollWhileSettled
    (stateOpt: SyncState option)
    (syncResponse: SyncResponse)
    (responseEventId: EventId option)
    (readyModel: VM)
    : VM * Effect list =
    let poll =
        { syncResponse = syncResponse
          responseEventId = responseEventId
          readyModel = readyModel
          idleSync = SyncInfo.withSyncState Idle readyModel.syncInfo }
    match readyModel.syncInfo.catchUp, syncResponse.events with
    | Some baseline, _ :: _ -> applyCatchUpEvents baseline poll
    | Some _, [] -> applyEmptyCatchUp poll
    | _ -> applyStatedPoll stateOpt poll

let private pollDone
    (stateOpt: SyncState option)
    (syncResponse: SyncResponse)
    (readyOpt: bool option)
    (responseEventId: EventId option)
    (model: VM)
    : VM * Effect list =
    let readyModel = withReceivedReady readyOpt model
    let requestedWant =
        if responseEventId.IsSome then currentWant readyModel else []
    // While Uploading or Loading: keep the busy indicator. Do not apply
    // Poll tails during Loading; fill-only Want answers still install.
    let outcome =
        match readyModel.syncInfo.syncState with
        | Loading -> SyncAnswer.installFillOnly syncResponse readyModel, []
        | Uploading as busy ->
            pollWhileUploading busy stateOpt syncResponse readyModel
        | _ ->
            pollWhileSettled stateOpt syncResponse responseEventId readyModel
    let settled, prior =
        attachPersistFailure syncResponse.events outcome
    let submitted, withSubmit = appendStartedSubmit settled prior
    if responseEventId.IsSome then
        SyncAnswer.finishWantReply
            requestedWant
            syncResponse
            (submitted, withSubmit)
    else
        submitted, withSubmit

let private bootGraphApplied
    (applied: AppliedBrowserGraph)
    (ready: bool)
    (model: VM)
    : VM * Effect list =
    { model with
        graph = applied.projectedGraph
        eventId = applied.projectedEventId
        history = applied.projectedHistory
        actorLiveFocusIds = applied.projectedLiveFocusIds
        syncInfo =
            model.syncInfo
            |> SyncInfo.withServerReady ready
            |> SyncInfo.withSyncState Idle }
    |> withSiteMapAfterServerSync
    |> adjustModeAfterServerApply model.graph,
    []

let private loadHasPayload (response: SyncResponse) =
    not (List.isEmpty response.events)
    || SyncAnswer.hasWantPayload response

let private loadHasPendingLocal (model: VM) =
    not model.syncInfo.pending.IsEmpty
    || match model.syncInfo.syncState with
       | Sending _ | WaitingToRetry _ -> true
       | _ -> false

let private applyLoadPayload
    (responseRevision: EventId)
    (syncResponse: SyncResponse)
    (readyModel: VM)
    (si: SyncInfo)
    : VM * Effect list =
    match
        SyncLogic.applyLoadResponse
            responseRevision
            (loadHasPendingLocal readyModel)
            syncResponse
            (clientSyncState readyModel)
    with
    | Error msg -> applyFailure msg readyModel si
    | Ok newState ->
        consoleLog (
            "[Gambol sync] LoadDone applied events="
            + string syncResponse.events.Length
            + " nodes="
            + string syncResponse.nodes.Length
            + " newRev="
            + string newState.eventId.Value)
        let synced =
            withAppliedResult syncResponse.events newState si readyModel
            |> withSiteMapAfterServerSync
            |> adjustModeAfterServerApply readyModel.graph
        (synced, [])
        |> SyncAnswer.clearUnansweredIfNonNotice syncResponse.events

let private loadDone
    (stateOpt: SyncState option)
    (syncResponse: SyncResponse)
    (responseRevision: EventId)
    (readyOpt: bool option)
    (model: VM)
    : VM * Effect list =
    let readyModel = withReceivedReady readyOpt model
    let si = SyncInfo.withSyncState Idle readyModel.syncInfo
    let hasPayload = loadHasPayload syncResponse
    match stateOpt with
    | Some CodeOutdated ->
        { readyModel with
            syncInfo = SyncInfo.withSyncState CodeOutdated si },
        []
    | Some DataOutdated when not hasPayload || isAutoSyncBlocked readyModel ->
        keepDataOutdated readyModel si
    | None when not hasPayload ->
        { readyModel with syncInfo = si }, []
    | None when isAutoSyncBlocked readyModel ->
        keepDataOutdated readyModel si
    | None
    | Some DataOutdated ->
        applyLoadPayload responseRevision syncResponse readyModel si
        |> attachParseFailure syncResponse.events
    | Some s ->
        { readyModel with syncInfo = SyncInfo.withSyncState s si }, []

let private commandFailed (detail: string) (model: VM) : VM * Effect list =
    { model with
        lastCmdResult = Some (CmdLastResult.Error (Some "Run", detail)) },
    []

let update (msg: Msg) (model: VM) : VM * Effect list =
    match msg with
    | ApplyOp op -> op model |> SyncAnswer.startAutoWantIfIdle
    | NodeSearchQuery query -> updateNodeSearchQuery query model
    | FileSearchQuery query -> updateFileSearchQuery query model
    | SysMsg (StateLoaded response) -> stateLoaded response model
    | AckSyncRisk -> ackSyncRisk model
    | SysMsg (SubmitResponse (submitted, response)) ->
        applySubmitResponse submitted response model
    | SysMsg (SubmitRejected detail) -> submitRejected detail model
    | SysMsg (SubmitNetworkError (baseEventId, events, kind)) ->
        submitNetworkError baseEventId events kind model
    | SysMsg (SetPollingActive active) -> setPollingActive active model
    | SysMsg (DesktopCapabilitiesDetected capabilities) ->
        desktopCapabilitiesDetected capabilities model
    | SysMsg (ServerCapabilitiesDetected capabilities) ->
        serverCapabilitiesDetected capabilities model
    | SysMsg (WorkspaceRemotesReceived remotes) ->
        workspaceRemotesReceived remotes model
    | SysMsg (DesktopFileStatusReceived (nodeId, path, status, sourceModifiedUtc)) ->
        desktopFileStatusReceived nodeId path status sourceModifiedUtc model
    | SysMsg (WorkspacePathSyncSnapshotReceived (mappedLabels, factsByLabel, rootsByLabel)) ->
        workspacePathSyncSnapshotReceived mappedLabels factsByLabel rootsByLabel model
    | SysMsg PollTick -> pollTick model
    | SysMsg AutoDownloadTick ->
        UpdateWorkspaceDownload.runAutoDownloadTick model
    | SysMsg (PollDone (stateOpt, syncResponse, readyOpt, responseEventId)) ->
        pollDone stateOpt syncResponse readyOpt responseEventId model
    | SysMsg (BootGraphApplied (applied, ready)) ->
        bootGraphApplied applied ready model
        |> SyncAnswer.startAutoWantIfIdle
    | SysMsg (LoadDone (stateOpt, syncResponse, responseRevision, readyOpt)) ->
        loadDone stateOpt syncResponse responseRevision readyOpt model
        |> SyncAnswer.startAutoWantIfIdle
    | SysMsg (CommandDone events) ->
        applyCommandEvents events model
        |> SyncAnswer.clearUnansweredIfNonNotice events
        |> SyncAnswer.startAutoWantIfIdle
    | SysMsg (CommandFailed detail) -> commandFailed detail model
    | SysMsg RetrySubmit -> UpdateOps.retryPendingOp false model
