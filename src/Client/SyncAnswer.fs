module Gambol.Client.SyncAnswer

open Gambol.Shared
open Gambol.Shared.ViewModel
open Gambol.Client.UpdateHelpers

let withoutEvents (response: SyncResponse) : SyncResponse =
    { response with events = [] }

let fromChangeSuccess (response: ChangeSuccessResponse) : SyncResponse =
    response
    |> SyncLogic.changeSuccessToSync
    |> withoutEvents

let apply
    (response: SyncResponse)
    (state: ClientSyncState)
    : Result<ClientSyncState, string> =
    SyncLogic.applyWantPreservingPending response state

let applyChangeSuccess
    (response: ChangeSuccessResponse)
    (state: ClientSyncState)
    : Result<ClientSyncState, string> =
    SyncLogic.applyWantPreservingPending
        (SyncLogic.changeSuccessToSync response)
        state

let hasWantPayload (response: SyncResponse) : bool =
    not (List.isEmpty response.nodes)
    || not (Map.isEmpty response.childMap)

let eventsHaveNonNotice (events: Ev list) : bool =
    events
    |> List.exists (fun event ->
        match event.body with
        | EventBody.Notice _ -> false
        | _ -> true)

let clearUnansweredIfNonNotice
    (events: Ev list)
    (model: VM, effects: Effect list)
    : VM * Effect list =
    if eventsHaveNonNotice events then
        { model with
            syncInfo = SyncInfo.clearUnansweredWantIds model.syncInfo },
        effects
    else
        model, effects

let reconcileUnanswered
    (requestedWant: NodeId list)
    (events: Ev list)
    (model: VM)
    : VM * bool =
    if eventsHaveNonNotice events then
        { model with
            syncInfo = SyncInfo.clearUnansweredWantIds model.syncInfo },
        false
    else
        let prev = model.syncInfo.unansweredWantIds
        let stillAbsent =
            prev
            |> Set.filter (fun id -> not (Map.containsKey id model.graph.nodes))
        let next =
            requestedWant
            |> List.fold
                (fun acc id ->
                    if Map.containsKey id model.graph.nodes then acc
                    else Set.add id acc)
                stillAbsent
        let advanced = not (Set.isSubset next prev)
        { model with
            syncInfo = SyncInfo.withUnansweredWantIds next model.syncInfo },
        advanced

let private startPollWhenWanted
    (model: VM, effects: Effect list)
    : VM * Effect list =
    let syncInfo, pollEffects =
        SyncPlanner.tryStartPoll model.eventId model.syncInfo
    { model with syncInfo = syncInfo }, effects @ pollEffects

let continueAutoWant
    (response: SyncResponse)
    (advanced: bool)
    (model: VM, effects: Effect list)
    : VM * Effect list =
    if
        (not (hasWantPayload response) && not advanced)
        || List.isEmpty (currentWant model)
    then
        model, effects
    else
        startPollWhenWanted (model, effects)

let finishWantReply
    (requestedWant: NodeId list)
    (response: SyncResponse)
    (model: VM, effects: Effect list)
    : VM * Effect list =
    let reconciled, advanced =
        reconcileUnanswered requestedWant response.events model
    continueAutoWant response advanced (reconciled, effects)

let startAutoWantIfIdle (model: VM, effects: Effect list) : VM * Effect list =
    if not (graphAtEventLoaded model) || List.isEmpty (currentWant model) then
        model, effects
    else
        startPollWhenWanted (model, effects)

let installFillOnly (response: SyncResponse) (model: VM) : VM =
    if not (hasWantPayload response) then
        model
    else
        match apply response (clientSyncState model) with
        | Error _ -> model
        | Ok answered ->
            { model with graph = answered.graph }
            |> withSiteMapAfterServerSync
