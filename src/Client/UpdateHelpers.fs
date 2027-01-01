module Gambol.Client.UpdateHelpers

open Browser.Dom
open Fable.Core.JsInterop
open Gambol.Client.JsInterop
open Gambol.Shared
open Gambol.Shared.CommandEntry
open Gambol.Shared.ViewModel
open Gambol.Shared.ViewModelMoveOps
open Gambol.Shared.ViewModelSplitOps
open Thoth.Json.Core

// ---------------------------------------------------------------------------
// File identity (derived from URL path)
// ---------------------------------------------------------------------------

let currentFile =
    let path = Browser.Dom.window.location.pathname
    if path.StartsWith("/") then path.Substring(1) else path

/// DeployEpochSec restart signal / initial-load establish — no new chrome.
let reseedDeployEpochOnServerSignal (serverBuildEpochSec: int) : bool =
    let webpageTime = readBuildEpochSec ()
    if SyncLogic.serverProcessRestarted webpageTime serverBuildEpochSec then
        writeBuildEpochSec serverBuildEpochSec
        consoleLog (
            "[Gambol sync] server restart signal — reseed deploy epoch")
        true
    elif webpageTime <= 0 && serverBuildEpochSec > 0 then
        writeBuildEpochSec serverBuildEpochSec
        true
    else
        false

// ---------------------------------------------------------------------------
// Mutating POST headers (X-Gambol-Client from getClientHint)
// ---------------------------------------------------------------------------

let private withClientIdentity (extra: (string * obj) list) : obj =
    let hint = ClientIdentity.normalize (getClientHint ())
    createObj ((ClientIdentity.HeaderName ==> hint) :: extra)

let emptyMutatingPostHeaders () : obj =
    withClientIdentity []

let jsonMutatingPostHeaders () : obj =
    withClientIdentity [ "Content-Type" ==> "application/json" ]

let currentWant (model: VM) : NodeId list =
    Want.composeExcluding
        model.syncInfo.unansweredWantIds
        model.graph
        model.siteMap
        model.zoomRoot

/// True after StateLoaded has installed a GraphAtEvent.
let graphAtEventLoaded (model: VM) : bool =
    model.syncInfo.hasGraphAtEvent

let currentPollRequest (eventId: EventId) (model: VM) : PollRequest =
    { eventId = eventId
      want = currentWant model }

let currentChangeRequest (events: Ev list) (model: VM) : ChangeRequest =
    { events = SyncBatch.toWireBatch events
      want = currentWant model }

/// Selection focus, or the zoom root when the selection is empty.
let commandFocusId (model: VM) : NodeId =
    match model.selectedNodes with
    | Some selection -> focusedNodeId model.graph selection
    | None -> model.zoomRoot

let workspaceMappingPresence (model: VM) : WorkspaceMappingPresence =
    let labels =
        model.workspaceRemotes
        |> Map.toList
        |> List.map fst
        |> Set.ofList
    PathPick.mappingPresence labels model.workspaceMappedLabels

let loadSaveCommandRequest
    (operation: LoadSaveOperation)
    (prePick: LoadSavePrePick)
    (model: VM)
    : LoadSaveCommandRequest =
    let focusId = commandFocusId model
    { operation = operation
      prePick = prePick
      holdStack = false
      start =
        CommandRequest.actorStart
            model.graph
            model.siteMap
            model.zoomRoot
            focusId
            focusId
            model.eventId }

/// Focus target used by Load (same resolution as the Load command).
let focusContextualTarget (model: VM) : ContextualTarget option =
    model.selectedNodes
    |> Option.bind (fun selection ->
        contextualTarget
            model.graph
            selection.range.parent.nodeId
            selection.focus)

/// Selected NodeIds for the current selection range (full selection).
let selectedLoadTargetIds (model: VM) : NodeId list =
    match model.selectedNodes with
    | None -> []
    | Some sel ->
        match Map.tryFind sel.range.parent.nodeId model.graph.nodes with
        | None -> []
        | Some _ ->
            Graph.children model.graph sel.range.parent.nodeId
            |> List.skip sel.range.start
            |> List.take (sel.range.endd - sel.range.start)
            |> List.map (fun child -> child.id)

let selectionSpansWorkspaces (model: VM) =
    ResidentProjection.selectionSpansMultipleWorkspaces
        model.graph
        (selectedLoadTargetIds model)

let private loadTargetIntent (targetId: NodeId) : LoadTarget =
    { targetId = targetId }

/// After Upload/Parse stages: Fetch+Poll for the full selection; else ordinary Poll.
let tryStartLoadFetch (model: VM) : SyncInfo * Effect list =
    let targetIds = selectedLoadTargetIds model
    if List.isEmpty targetIds then
        SyncPlanner.tryStartPoll (model.eventId) model.syncInfo
    elif
        ResidentProjection.selectionSpansMultipleWorkspaces
            model.graph
            targetIds
    then
        model.syncInfo, []
    else
        let targets = targetIds |> List.map loadTargetIntent
        SyncPlanner.tryStartLoad
            (model.eventId)
            targets
            model.syncInfo

// ---------------------------------------------------------------------------
// Pending-queue localStorage persistence
// ---------------------------------------------------------------------------

let private pendingKey = "gambol-pending-v1"

let savePendingQueue (items: Ev list) =
    if items.IsEmpty then localStorageRemove pendingKey
    else
        let encoded =
            Encode.list (
                items |> List.map Gambol.Shared.EventJson.encode)
        let json = Thoth.Json.JavaScript.Encode.toString 0 encoded
        localStorageSet pendingKey json

let loadPendingQueue () : Ev list =
    let json = localStorageGet pendingKey
    if isNull json || json = "" then []
    else
        match Thoth.Json.JavaScript.Decode.fromString
            (Decode.list Gambol.Shared.EventJson.decode) json with
        | Ok items -> items
        | Error _ -> []

// ---------------------------------------------------------------------------
// Update helpers
// ---------------------------------------------------------------------------

/// Read the live edit field text from the DOM (`contentEditable` `div#edit-input`).
/// `None` when the box is not mounted — do not treat that as empty text.
let tryReadEditInputValue () : string option =
    let el = document.getElementById "edit-input"
    if isNull el then None
    else
        let t = el.textContent
        Some (if isNull t then "" else t)

/// Read the live edit field text from the DOM (`contentEditable` `div#edit-input`).
let readEditInputValue () : string =
    tryReadEditInputValue () |> Option.defaultValue ""

/// Read caret start offset (UTF-16) within `#edit-input`.
let readEditInputCursor () : int =
    let el = document.getElementById "edit-input"
    if isNull el then 0
    else getContentEditableSelectionStart el

/// Read selection end offset within `#edit-input`.
let readEditInputSelectionEnd () : int =
    let el = document.getElementById "edit-input"
    if isNull el then 0
    else getContentEditableSelectionEnd el

/// Apply a change to the local model, enqueue it for posting to the server,
/// and return the updated VM plus effects, or an error if rejected locally.
/// Fires SubmitPendingBatch only when the queue was empty and no request is in-flight.
/// Blocked states (ServerRejected / CodeOutdated / DataOutdated / WaitingToRetry) queue
/// changes locally but do not fire a POST.
let clientSyncState (model: VM) : ClientSyncState =
    let state =
        ClientSyncState.create model.graph model.eventId model.history
    { state with
        actorLiveFocusIds = model.actorLiveFocusIds
        pending = model.syncInfo.pending }

let applyAndPost
    (commandName: string)
    (ops: Op list)
    (model: VM)
    : Result<VM * Effect list, string> =
    let event = ClientHistory.mintChange commandName ops
    match SyncLogic.applyLocalEvent event (clientSyncState model) with
    | Error error -> Error error
    | Ok (nextState, pendingItem) ->
        let nextSyncInfo, effects =
            SyncPlanner.enqueuePending
                pendingItem
                (model.eventId)
                model.syncInfo
        if
            effects
            |> List.exists (function
                | SubmitPendingBatch _ -> true
                | _ -> false)
        then
            consoleLog (
                "[Gambol sync] applyAndPost fireFirst modelRev="
                + string model.eventId.Value
                + " qLen="
                + string nextSyncInfo.pending.Length)
        Ok
            ({ model with
                graph = nextState.graph
                history = nextState.history
                syncInfo = nextSyncInfo },
             effects)

/// Extract the child span covered by a SiteNodeRange.
let rangeChildren (graph: Graph) (range: SiteNodeRange) =
    Graph.children graph range.parent.nodeId
    |> List.skip range.start
    |> List.take (range.endd - range.start)

let ownedChild = ChildNode.owner

let ownedChildren = ChildNode.owners

let childrenForPaste (graph: Graph) (ids: NodeId list) : ChildNode list =
    let existingOwnerIds =
        graph.childMap
        |> Map.toSeq
        |> Seq.collect (fun (_, kids) -> kids)
        |> Seq.choose (fun child ->
            match child.ref with
            | Ownership.Owner -> Some child.id
            | Ownership.Ref -> None)
        |> Set.ofSeq

    let folder (seenOwnerIds, children) id =
        let ownership =
            if Set.contains id seenOwnerIds then Ownership.Ref else Ownership.Owner

        let child = ChildNode.ofOwnership ownership id
        Set.add id seenOwnerIds, child :: children

    let _, childrenRev = ids |> List.fold folder (existingOwnerIds, [])
    childrenRev |> List.rev

/// The node being edited when selectedNodes = None: the zoom root if zoomed, else the graph root.
let viewRootNodeId (model: VM) : NodeId =
    model.zoomRoot

/// True when autosync from a poll response must not proceed:
///   - pending queue is non-empty (defensive; tryStartPoll already blocks this)
///   - mode is Editing and the live edit field differs from the graph (dirty edit)
let isAutoSyncBlocked (model: VM) : bool =
    if not model.syncInfo.pending.IsEmpty then
        true
    else
        match model.mode with
        | Editing _ ->
            let editingId =
                match model.selectedNodes with
                | Some sel -> focusedNodeId model.graph sel
                | None -> viewRootNodeId model
            let graphText =
                model.graph.nodes
                |> Map.tryFind editingId
                |> Option.map (fun n -> n.text)
                |> Option.defaultValue ""
            readEditInputValue () <> graphText
        | _ -> false

/// After applying server changes, keep Editing mode only if the server didn't
/// touch the node being edited. Otherwise switch to Selecting.
let adjustModeAfterServerApply (prevGraph: Graph) (model: VM) : VM =
    match model.mode with
    | Editing _ ->
        let editingId =
            match model.selectedNodes with
            | Some sel -> focusedNodeId model.graph sel
            | None -> viewRootNodeId model
        let prevText =
            prevGraph.nodes |> Map.tryFind editingId |> Option.map (fun n -> n.text)
        let newText =
            model.graph.nodes |> Map.tryFind editingId |> Option.map (fun n -> n.text)
        if prevText = newText then model
        else { model with mode = Selecting }
    | _ -> model

/// If `newText` differs from the graph, the same `SetText` op `commitTextEdit` would post (no mode change).
/// Old text is the live node text, so a stale edit-start snapshot cannot fail compare-and-swap.
let tryTextCommitOps (nodeId: NodeId) (newText: string) (graph: Graph) : Op list =
    RunEditCommit.commitTextOps nodeId newText graph

/// Keep `Editing` and store the posted text so a later row rebuild shows that text.
let private withPostedEditing (newText: string) (model: VM) : VM =
    match model.mode with
    | Editing (_, caret) -> { model with mode = Editing (newText, caret) }
    | _ -> model

/// Post a text edit and leave `mode` as `Editing`.
/// Callers that leave the row set `Selecting` after this returns.
let commitTextEdit
    (nodeId: NodeId)
    (_originalText: string)
    (newText: string)
    (model: VM)
    : VM * Effect list =
    match tryTextCommitOps nodeId newText model.graph with
    | [] -> withLastCmdOk (withPostedEditing newText model), []
    | ops ->
        match applyAndPost (displayName EditNode) ops model with
        | Ok (m, effects) ->
            withLastCmdOk (withPostedEditing newText m), effects
        | Error msg -> withMoveError msg model, []

/// Typing pause: post the live edit text and stay in edit mode.
let postTextOnEditPause (model: VM) : VM * Effect list =
    match model.mode with
    | Editing (originalText, _) ->
        match tryReadEditInputValue () with
        | None -> model, []
        | Some text ->
            let nodeId =
                match model.selectedNodes with
                | Some sel -> focusedNodeId model.graph sel
                | None -> viewRootNodeId model
            commitTextEdit nodeId originalText text model
    | _ -> model, []

let private commitViewRootSelecting (originalText: string) (model: VM) : VM * Effect list =
    let posted, effects =
        commitTextEdit
            (viewRootNodeId model)
            originalText
            (readEditInputValue ())
            model
    { posted with mode = Selecting }, effects

/// Split the currently-edited node at the cursor position.
///
/// cursor at 0   → blank sibling inserted above; current node keeps its text
///                  and stays in edit one row down.
/// cursor > 0, expanded with children → text-after becomes first child; focus at start of new child.
/// cursor > 0    → current node gets text-before; new sibling gets text-after; focus at start of new node.
let splitNode (currentText: string) (cursorPos: int) (model: VM) : VM * Effect list =
    match model.mode, model.selectedNodes with
    | Editing (originalText, _), None ->
        // View root is being edited: commit text, no split
        commitViewRootSelecting originalText model
    | Editing (originalText, _), Some sel ->
        // The node being edited is the focus node.
        let focusedId  = focusedNodeId model.graph sel
        let modelText = model.graph.nodes.[focusedId].text
        let parentId    = sel.range.parent.nodeId
        let indexInParent = sel.focus
        let clampedPos = max 0 (min cursorPos currentText.Length)
        let textBefore = currentText.[..clampedPos - 1]
        let textAfter  = currentText.[clampedPos..]
        let newChild = ChildNode.New()
        let newId = newChild.id

        let focusedHasExpandedChildren =
            SiteMap.nodeIsExpanded model.siteMap (focusedInstanceId sel)

        let (newNodeOwner, insertIndex, newNodeText) =
            if clampedPos = 0 then
                // blank node above; current node stays in edit
                (parentId, indexInParent, textBefore)
            elif focusedHasExpandedChildren then
                // text-after becomes first child of expanded focused node
                (focusedId, 0, textAfter)
            else
                // new node after; focus moves to new node
                (parentId, indexInParent + 1, textAfter)

        let ownerChildren = Graph.children model.graph newNodeOwner

        let ops =
            [ yield Op.NewNode(newChild.id, newNodeText)
              yield ChildListWire.insertAt newNodeOwner ownerChildren insertIndex [ newChild ]
              // update current node's text only when it actually changes
              let updatedText = if clampedPos = 0 then currentText else textBefore
              if updatedText <> modelText then
                  yield Op.SetText(focusedId, modelText, updatedText) ]

        match applyAndPost (displayName SplitAtCursor) ops model with
        | Ok (m, effects) ->
            let effRoot = m.zoomRoot
            let siteMap, nextId =
                ViewModel.reconcileSiteMapFrom m.graph effRoot m.siteMap m.nextSiteId
            let m2 = { m with siteMap = siteMap; nextSiteId = nextId }
            let focusInstId =
                if clampedPos = 0 then
                    focusedInstanceId sel
                else
                    let ownerInstId =
                        if newNodeOwner = focusedId then
                            focusedInstanceId sel
                        else
                            Some sel.range.parent.instanceId
                    ownerInstId
                    |> Option.bind (fun id -> Map.tryFind id m2.siteMap.entries)
                    |> Option.bind (fun p ->
                        if insertIndex < p.children.Length then Some p.children.[insertIndex]
                        else None)
            continueEditAfterSplit
                { text =
                    { cursorPos = clampedPos
                      currentText = currentText
                      newNodeText = newNodeText }
                  newNodeId = newId
                  focusInstanceId = focusInstId }
                m2,
            effects
        | Error msg -> withMoveError msg model, []
    | _ -> model, []

/// If currently editing, commit the edit and return Selecting model; otherwise return model as-is.
let commitIfEditing (model: VM) : VM * Effect list =
    match model.mode, model.selectedNodes with
    | Editing (originalText, _), selOpt ->
        match tryReadEditInputValue () with
        | None -> { model with mode = Selecting }, []
        | Some text ->
            let nodeId =
                match selOpt with
                | Some sel -> focusedNodeId model.graph sel
                | None -> viewRootNodeId model
            let posted, effects = commitTextEdit nodeId originalText text model
            { posted with mode = Selecting }, effects
    | _ -> model, []

let private completeZoomIngress
    (graph: Graph)
    (zoomRoot: NodeId)
    (ingress: (NodeId * int) list)
    : (NodeId * int) list =
    if zoomRoot = graph.root then
        ingress
    else
        let topId =
            match List.tryLast ingress with
            | Some (parentId, _) -> parentId
            | None -> zoomRoot
        if topId = graph.root then
            ingress
        else
            let seen = zoomRoot :: List.map fst ingress |> Set.ofList
            let tail =
                ViewModel.ownerPathIngress graph topId
                |> List.takeWhile (fun (parentId, _) ->
                    not (Set.contains parentId seen))
            if List.isEmpty tail then ingress else ingress @ tail

/// Site map after a graph mutation, before selection refresh.
/// Normalizes zoomRoot against the current Graph first (stale Zoom after
/// cache replay or remote delete). When Zoom falls back, rebuilds SiteMap
/// and zoomIngress from the fallback root; otherwise completes zoomIngress
/// along newly arrived owner ancestors toward ROOT.
let private rebasedSiteMap (model: VM) : VM =
    let zoomRoot, siteMap0, nextId0, zoomChanged =
        ViewModel.retargetZoomIfMissing
            model.graph model.zoomRoot model.siteMap model.nextSiteId
    let siteMap, nextId =
        if zoomChanged then
            siteMap0, nextId0
        else
            ViewModel.reconcileSiteMapFrom
                model.graph zoomRoot model.siteMap model.nextSiteId
    let ingress =
        if zoomChanged then
            ViewModel.ownerPathIngress model.graph zoomRoot
        else
            completeZoomIngress model.graph zoomRoot model.zoomIngress
    { model with
        siteMap = siteMap
        nextSiteId = nextId
        zoomRoot = zoomRoot
        zoomIngress = ingress }

/// Rebuild the site map after a graph mutation, preserving fold states.
/// Also refreshes selectedNodes.range.parent from the new siteMap so that
/// focusedInstanceId can resolve against an up-to-date parent.children list.
/// Local commands such as `moveNodeDownOp` keep the destination focus index.
let withSiteMap (model: VM) : VM =
    let model' = rebasedSiteMap model
    match model'.selectedNodes with
    | None -> model'
    | Some sel ->
        let adapted =
            ViewModel.refreshSelection model'.graph model'.siteMap sel
            |> Option.orElse (ViewModel.firstChildSelection model'.siteMap model'.zoomRoot)
        match adapted with
        | Some refreshed ->
            { model' with selectedNodes = Some refreshed }
            |> ViewModel.retargetEditingSelection
        | None -> ViewModel.retargetEditingSelection model'

/// Server sync and catch-up only. Local commands keep `withSiteMap`.
let withSiteMapAfterServerSync (model: VM) : VM =
    let model' = rebasedSiteMap model
    match model'.selectedNodes with
    | None -> model'
    | Some sel ->
        let next =
            ViewModelSelection.refreshSelectionForServerSync
                model'.graph model'.siteMap sel
            |> Option.orElse (
                ViewModel.firstChildSelection model'.siteMap model'.zoomRoot)
        ViewModelRowState.finishServerSyncEditing sel next model'

// ---------------------------------------------------------------------------
// Move-edit caret (shared with UpdateEdit)
// ---------------------------------------------------------------------------

type MoveEditCaret =
    | MoveEditUtf16 of int
    | MoveEditPrevLastLineX of float
    | MoveEditNextFirstLineX of float

[<RequireQualifiedAccess>]
type private MoveEditChoice =
    | Unmoved
    | Edge of EditCaret
    | Neighbour of SiteId

/// Pick the destination row before any read of `edit-input`.
let private chooseMoveEditRow (delta: int) (sel: Selection) (model: VM) : MoveEditChoice =
    match focusedInstanceId sel with
    | None -> MoveEditChoice.Unmoved
    | Some focusInstId ->
        let rows = getVisibleRowInstanceIds model.siteMap
        match rows |> List.tryFindIndex ((=) focusInstId) with
        | None -> MoveEditChoice.Unmoved
        | Some idx ->
            let targetIdx = idx + delta
            if targetIdx < 0 then
                MoveEditChoice.Edge (EditCaret.Utf16Index 0)
            elif targetIdx >= rows.Length then
                MoveEditChoice.Edge EditCaret.EndOfText
            else
                MoveEditChoice.Neighbour rows.[targetIdx]

let private caretAtOutlineEdge (caret: EditCaret) (model: VM) : VM * Effect list =
    match model.mode with
    | Editing (text, _) -> { model with mode = Editing (text, caret) }, []
    | _ -> model, []

let private commitThenMoveEdit
    (how: MoveEditCaret)
    (sel: Selection)
    (targetInstId: SiteId)
    (model: VM)
    : VM * Effect list =
    let currentId = focusedNodeId model.graph sel
    let originalText =
        match model.mode with
        | Editing (text, _) -> text
        | _ -> ""
    let committed, effects =
        commitTextEdit currentId originalText (readEditInputValue ()) model
    let targetEntry = committed.siteMap.entries.[targetInstId]
    let targetText = committed.graph.nodes.[targetEntry.nodeId].text
    let caret =
        match how with
        | MoveEditUtf16 pos ->
            EditCaret.utf16ClampedToLength pos targetText.Length
        | MoveEditPrevLastLineX x -> EditCaret.LastVisualLineAtClientX x
        | MoveEditNextFirstLineX x -> EditCaret.FirstVisualLineAtClientX x
    { committed with
        mode = Editing (targetText, caret)
        selectedNodes = singleSelectionForInstance committed.siteMap targetInstId },
    effects

let moveEditImpl (delta: int) (how: MoveEditCaret) (model: VM) : VM * Effect list =
    match model.selectedNodes with
    | None -> model, []
    | Some sel ->
        match chooseMoveEditRow delta sel model with
        | MoveEditChoice.Unmoved -> model, []
        | MoveEditChoice.Edge caret -> caretAtOutlineEdge caret model
        | MoveEditChoice.Neighbour targetInstId ->
            commitThenMoveEdit how sel targetInstId model
