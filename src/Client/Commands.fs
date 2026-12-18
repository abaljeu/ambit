module Gambol.Client.Commands

open Browser.Dom
open Browser.Types
open Fable.Core
open Gambol.Shared
open Gambol.Shared.Paste
open Gambol.Shared.ViewModel
open Gambol.Client.JsInterop
open Gambol.Client.Update
open Gambol.Client.UpdateEdit
open Gambol.Client.UpdateHelpers
open Gambol.Client.RunLaunch
open Gambol.Client.UpdateOps
open Gambol.Client.UpdatePaste
open Gambol.Client.UpdateSave
open Gambol.Client.UpdateWorkspaceSync
open Gambol.Client.UpdateWorkspaceLoad
open Gambol.Client.UpdateFileSearch
open Gambol.Client.UpdateRename
open Gambol.Client.UpdateAmbleRun
open Gambol.Client.UpdateActorLive
open Gambol.Client.UpdateValidateGraph
open Gambol.Shared.CommandDockLayout
open Gambol.Shared.CommandEntry

// ---------------------------------------------------------------------------
// Command types
// ---------------------------------------------------------------------------

type CommandOp = unit -> Updater option

type CommandEntry2 = {
    id: CommandId
    name: string
    run: CommandOp
}

let private cmd (id: CommandId) (run: CommandOp) : CommandEntry2 =
    { id = id; name = displayName id; run = run }

let private prePickCmd
    (id: CommandId)
    (name: string)
    (run: CommandOp)
    : CommandEntry2 =
    { id = id; name = name; run = run }

// ---------------------------------------------------------------------------
// Editing command ops (read live caret from DOM)
// ---------------------------------------------------------------------------

let private keyAlways (updater: Updater) : CommandOp = fun () -> Some updater

let private focusedSelectionId (model: VM) : NodeId option =
    model.selectedNodes
    |> Option.bind (tryFocusedNodeId model.graph)

let private cancelAvailable (model: VM) =
    match focusedSelectionId model with
    | None -> false
    | Some focusId ->
        ActorLive.offersCancel focusId model.actorLiveFocusIds

let private execCancelOp (model: VM) : VM * Effect list =
    match focusedSelectionId model with
    | None -> model, []
    | Some focusId -> cancelFocusOp focusId model

let private execAmbleRunOp
    (committed: VM)
    (commitEffects: Effect list)
    (focusId: NodeId)
    : VM * Effect list =
    if not (AmbleRun.shouldExec committed.graph focusId) then
        committed, commitEffects
    else
        let afterDelete, delEffects =
            match Map.tryFind focusId committed.graph.nodes with
            | Some _ when (Graph.children committed.graph focusId).Length > 0 ->
                deleteChildSpan
                    focusId 0 (Graph.children committed.graph focusId).Length committed
            | _ -> committed, []
        let kidsLeft =
            match Map.tryFind focusId afterDelete.graph.nodes with
            | Some _ -> (Graph.children afterDelete.graph focusId).Length > 0
            | None -> false
        if kidsLeft then
            afterDelete, commitEffects @ delEffects
        else
            let ran, runEffects = runAmbleOp afterDelete
            ran, commitEffects @ delEffects @ runEffects

let private queueRun
    (request: ActorStart)
    (committed: VM)
    (commitEffects: Effect list)
    : VM * Effect list =
    let syncInfo, queued =
        RunLaunch.queueStart
            request
            committed.eventId
            committed.syncInfo
            commitEffects
    { committed with syncInfo = syncInfo }, queued

/// Posts the ActorStart when the option holds one.
let private queueRunOption
    (committed: VM)
    (commitEffects: Effect list)
    (request: ActorStart option)
    : (VM * Effect list) option =
    request
    |> Option.map (fun start -> queueRun start committed commitEffects)

let private submitQuery
    (committed: VM)
    (commitEffects: Effect list)
    (focusId: NodeId)
    : (VM * Effect list) option =
    CommandRequest.tryQueryStart
        committed.graph
        committed.siteMap
        committed.zoomRoot
        focusId
        committed.eventId
    |> queueRunOption committed commitEffects

let private runError
    (committed: VM)
    (commitEffects: Effect list)
    (msg: string)
    : VM * Effect list =
    { committed with
        lastCmdResult = Some (CmdLastResult.Error (Some "Run", msg)) },
    commitEffects

let private queueCommandLine
    (committed: VM)
    (commitEffects: Effect list)
    (nodeId: NodeId)
    : (VM * Effect list) option =
    CommandRequest.tryCommandLineStart
        committed.graph
        committed.siteMap
        committed.zoomRoot
        nodeId
        committed.eventId
    |> queueRunOption committed commitEffects

/// `>` before `=`. Refused targets error; bare `>` posts nothing.
let private execCommandLine
    (committed: VM)
    (commitEffects: Effect list)
    (focusId: NodeId)
    : (VM * Effect list) option =
    match
        CommandRequest.commandLineNodeOnOwnerPath
            committed.graph focusId committed.zoomRoot
    with
    | None -> None
    | Some id ->
        match CommandRequest.runTargetError committed.graph id with
        | Error msg -> Some (runError committed commitEffects msg)
        | Ok () ->
            match queueCommandLine committed commitEffects id with
            | Some ran -> Some ran
            | None -> Some (committed, commitEffects)

let private scanStopTargetError
    (committed: VM)
    (focusId: NodeId)
    : string option =
    CommandRequest.scanStopOnOwnerPath
        committed.graph focusId committed.zoomRoot
    |> Option.bind (fun scanId ->
        match CommandRequest.runTargetError committed.graph scanId with
        | Error msg -> Some msg
        | Ok () -> None)

let private execRunAfterCommand
    (committed: VM)
    (commitEffects: Effect list)
    (focusId: NodeId)
    : VM * Effect list =
    match submitQuery committed commitEffects focusId with
    | Some ran -> ran
    | None ->
        match scanStopTargetError committed focusId with
        | Some msg -> runError committed commitEffects msg
        | None when
            CommandRequest.isAmbleScanStop
                committed.graph focusId committed.zoomRoot ->
            execAmbleRunOp committed commitEffects focusId
        | None ->
            match
                CommandRequest.tryStart
                    committed.graph
                    committed.siteMap
                    committed.zoomRoot
                    focusId
                    committed.eventId with
            | Ok request ->
                queueRun request committed commitEffects
            | Error msg ->
                if AmbleRun.shouldExec committed.graph focusId then
                    execAmbleRunOp committed commitEffects focusId
                else
                    runError committed commitEffects msg

let private execRunOp (model: VM) : VM * Effect list =
    match model.selectedNodes with
    | Some sel when
        CommandRequest.nodeHeaderIsAbsent
            model.graph
            (focusedNodeId model.graph sel) ->
        model, []
    | _ ->
        afterEditCommit model (fun committed commitEffects ->
            match committed.selectedNodes with
            | None -> committed, commitEffects
            | Some sel ->
                let focusId = focusedNodeId committed.graph sel
                match CommandRequest.runTargetError committed.graph focusId with
                | Error msg -> runError committed commitEffects msg
                | Ok () ->
                    match execCommandLine committed commitEffects focusId with
                    | Some ran -> ran
                    | None -> execRunAfterCommand committed commitEffects focusId)

let private splitAtCursor () : Updater option =
    let text = readEditInputValue ()
    let pos = readEditInputCursor ()
    Some (splitNodeOp text pos)

let private editMoveUp () : Updater option =
    let el = document.getElementById "edit-input"
    if isNull el || not (isContentEditableCaretOnVisualFirstLine el) then
        None
    else
        match getContentEditableCaretClientX el with
        | None -> None
        | Some x -> Some (moveEditUpAtClientX x)

let private editMoveDown () : Updater option =
    let el = document.getElementById "edit-input"
    if isNull el || not (isContentEditableCaretOnVisualLastLine el) then
        None
    else
        match getContentEditableCaretClientX el with
        | None -> None
        | Some x -> Some (moveEditDownAtClientX x)

/// `<` and `O` are one-character keys. Editing drops those before this runs.
let private selectionShift (onEdge: HTMLElement -> bool) (delta: int) : CommandOp =
    fun () ->
        let el = document.getElementById "edit-input"
        if isNull el || onEdge el then Some (shiftArrowOp delta) else None

/// Edit-mode keys only. Dock and palette keep the always-on command run.
let editingKeyHandler (id: CommandId) (fallback: CommandOp) : CommandOp =
    match id with
    | SelectionUp ->
        selectionShift isContentEditableFocusOnVisualFirstLine -1
    | SelectionDown ->
        selectionShift isContentEditableFocusOnVisualLastLine 1
    | _ -> fallback

let private handleBackspace () : Updater option =
    if readEditInputCursor () = 0 && readEditInputSelectionEnd () = 0 then
        Some (joinWithPrevious (readEditInputValue ()))
    else None

let private handleDelete () : Updater option =
    let v = readEditInputValue ()
    if readEditInputSelectionEnd () = v.Length && readEditInputCursor () = v.Length then
        Some (joinWithNext v)
    else None

let private handleArrowLeft () : Updater option =
    if readEditInputCursor () = 0 && readEditInputSelectionEnd () = 0 then
        Some (moveEditUp System.Int32.MaxValue)
    else None

let private handleArrowRight () : Updater option =
    let v = readEditInputValue ()
    let len = v.Length
    if readEditInputCursor () = len && readEditInputSelectionEnd () = len then
        Some (moveEditDown 0)
    else None

let private stripHtmlToText (html: string) : string =
    let d = document.createElement "div"
    d.innerHTML <- html
    let t = d.innerText
    let s =
        if System.String.IsNullOrEmpty t then d.textContent else t
    if isNull s then "" else s.Trim()

let private plainTextForOpenTarget (raw: string) : string =
    if raw.IndexOf '<' >= 0 then stripHtmlToText raw else raw

let private firstChildPlainOpt (graph: Graph) (focusId: NodeId) : string option =
    Map.tryFind focusId graph.nodes
    |> Option.bind (fun _ ->
        List.tryHead (Graph.children graph focusId)
        |> Option.bind (fun ch -> Map.tryFind ch.id graph.nodes)
        |> Option.map (fun n -> plainTextForOpenTarget n.text))

let private openFileNode (model: VM) (focusId: NodeId) : VM * Effect list =
    match NodeDesktopPath.fileOpenUrl model.graph focusId with
    | Some url ->
        openUrlInNewTab url
        model, []
    | None -> model, []

let private openLinkTarget (model: VM) (focusId: NodeId) : VM * Effect list =
    let primaryRaw =
        match model.mode with
        | Editing _ -> readEditInputValue ()
        | _ -> model.graph.nodes.[focusId].text

    let primaryPlain = plainTextForOpenTarget primaryRaw
    let childPlain = firstChildPlainOpt model.graph focusId

    match OpenTarget.tryFindOpenableUriWithFirstChildFallback primaryPlain childPlain with
    | None -> model, []
    | Some url ->
        openUrlInNewTab url
        model, []

let jumpTargetOp (model: VM) : VM * Effect list =
    let focusId =
        match model.selectedNodes with
        | None -> viewRootNodeId model
        | Some sel -> focusedNodeId model.graph sel

    match Map.tryFind focusId model.graph.nodes with
    | None -> model, []
    | Some node ->
        match NodeDesktopPath.nodeOpenAction node.kind with
        | NodeDesktopPath.NodeOpenAction.OpenFile ->
            openFileNode model focusId
        | NodeDesktopPath.NodeOpenAction.OpenLink ->
            openLinkTarget model focusId
        | NodeDesktopPath.NodeOpenAction.NoOp ->
            model, []

[<Emit("navigator.clipboard.writeText($0).then(function(){ $1(); }).catch(function(e){ console.error('Clipboard write failed:', e); })")>]
let private writeClipboardText (text: string) (continuation: unit -> unit) : unit = jsNative

let private nodeIdsPrefix = "x-gambol-nodeids:"

let copySelectionAsLinks (model: VM) : VM * Effect list =
    match model.selectedNodes with
    | None -> model, []
    | Some sel ->
        let selectedIds =
            Graph.children model.graph sel.range.parent.nodeId
            |> List.skip sel.range.start
            |> List.take (sel.range.endd - sel.range.start)
        let idsText =
            selectedIds
            |> List.map (fun child -> child.id)
            |> List.map (fun (NodeId guid) -> guid.ToString())
            |> String.concat "\n"
        writeClipboardText (nodeIdsPrefix + "\n" + idsText) ignore
        copySelectionOp model

let copyOp (model: VM) : VM * Effect list =
    match model.selectedNodes with
    | None -> model, []
    | Some sel ->
        let selectedIds = rangeNodeIds model.graph sel.range
        if CommandRequest.anyNodeHeaderIsAbsent model.graph selectedIds then
            model, []
        else
            let serialized =
                serializeSubtree model.graph model.siteMap selectedIds
            writeClipboardText serialized ignore
            copySelectionOp model

let private aboutStartedText () =
    let epoch = readBuildEpochSec ()
    if epoch > 0 then epochSecToTorontoString epoch else "unknown"

let private aboutOp (model: VM) : VM * Effect list =
    let line =
        productAboutLine
            (readProductVersion ())
            (readDeployStamp ())
            (aboutStartedText ())
    { model with lastCmdResult = Some (CmdLastResult.Detail (None, line)) }, []

// ---------------------------------------------------------------------------
// Command registry
// ---------------------------------------------------------------------------

let commandRegistry : CommandEntry2 list =
    [
      cmd EditNode (keyAlways startEditOp)
      cmd Rename (keyAlways openRenamePromptOp)
      cmd Exec (keyAlways execRunOp)
      cmd Cancel (keyAlways execCancelOp)
      cmd SplitAtCursor splitAtCursor
      cmd Delete (keyAlways deleteSelectionOp)
      cmd JoinWithPrevious handleBackspace
      cmd JoinWithNext handleDelete
      cmd CursorUp (keyAlways moveSelectionUp)
      cmd CursorDown (keyAlways moveSelectionDown)
      cmd CursorFoldLeft (keyAlways cursorFoldLeftOp)
      cmd CursorLeftToParent (keyAlways arrowFoldLeftOp)
      cmd CursorUnfoldRight (keyAlways cursorUnfoldRightOp)
      cmd CursorRightToChild (keyAlways arrowRightSelectionOp)
      cmd MoveToPreviousNode handleArrowLeft
      cmd MoveToNextNode handleArrowRight
      cmd SelectionUp (keyAlways (shiftArrowOp -1))
      cmd SelectionDown (keyAlways (shiftArrowOp 1))
      cmd EditCursorUp editMoveUp
      cmd EditCursorDown editMoveDown
      cmd MoveUp (keyAlways moveNodeUpOp)
      cmd MoveDown (keyAlways moveNodeDownOp)
      cmd CursorToStart (keyAlways pageCursorLevelStartOp)
      cmd CursorToEnd (keyAlways pageCursorLevelEndOp)
      cmd MoveSelectionToStart (keyAlways moveSelectionToLevelStartOp)
      cmd MoveSelectionToEnd (keyAlways moveSelectionToLevelEndOp)
      cmd SelectToStart (keyAlways shiftPgUpOp)
      cmd SelectToEnd (keyAlways shiftPgDownOp)
      cmd CursorToTopOfView (keyAlways homeSelectionOp)
      cmd CursorToEndOfView (keyAlways endSelectionOp)
      cmd MoveSelectionToTopOfView (keyAlways moveSelectionToViewRootStartOp)
      cmd MoveSelectionToEndOfView (keyAlways moveSelectionToViewRootEndOp)
      cmd Indent (keyAlways indentOp)
      cmd Outdent (keyAlways outdentOp)
      cmd Escape (keyAlways handleEsc)
      cmd FoldUnfold (keyAlways toggleFoldSelectionOp)
      cmd ZoomIn (keyAlways zoomInOp)
      cmd ZoomOut (keyAlways zoomOutOp)
      cmd ZoomOwner (keyAlways zoomOwnerOp)
      cmd Undo (keyAlways undoOp)
      cmd Redo (keyAlways redoOp)
      cmd CopyContent (keyAlways copyOp)
      cmd CopyAsLinks (keyAlways copySelectionAsLinks)
      cmd DupNodes (keyAlways duplicateSelectionOp)
      cmd InsertFile (keyAlways openFileSearchDialogOp)
      cmd CommandPalette (keyAlways openCommandPaletteOp)
      cmd MoveSelected (keyAlways moveNodesOp)
      cmd Find (keyAlways findRootOp)
      cmd EditClasses (keyAlways openCssClassPromptOp)
      cmd ToggleBold (keyAlways (toggleCssClassOp ToggleBold "b"))
      cmd ToggleItalic (keyAlways (toggleCssClassOp ToggleItalic "i"))
      cmd ToggleCheck (keyAlways (toggleCssClassOp ToggleCheck "check"))
      cmd JumpToTarget (keyAlways jumpTargetOp)
      cmd Load (keyAlways loadOp)
      prePickCmd Load "git Load" (keyAlways (loadOpFor LoadSavePrePick.Git))
      prePickCmd Load "desk Load" (keyAlways (loadOpFor LoadSavePrePick.Desk))
      cmd Save (keyAlways saveOp)
      prePickCmd Save "git Save" (keyAlways (saveOpFor LoadSavePrePick.Git))
      prePickCmd Save "desk Save" (keyAlways (saveOpFor LoadSavePrePick.Desk))
      cmd CheckGraph (keyAlways validateGraphOp)
      cmd About (keyAlways aboutOp)
    ]

// ---------------------------------------------------------------------------
// Palette and button filtering
// ---------------------------------------------------------------------------

let rec paletteWasSelecting (returnTo: Mode) : bool =
    match returnTo with
    | Selecting -> true
    | Editing _ -> false
    | Mode.CommandPalette (_, _, inner) -> paletteWasSelecting inner
    | SearchDialog s -> paletteWasSelecting s.returnTo
    | FileSearchDialog s -> paletteWasSelecting s.returnTo
    | CssClassPrompt (inner, _) -> paletteWasSelecting inner
    | RenamePrompt (inner, _) -> paletteWasSelecting inner

let commandContextMode (mode: Mode) : Mode =
    match mode with
    | Mode.CommandPalette (_, _, ret) -> ret
    | SearchDialog s -> s.returnTo
    | FileSearchDialog s -> s.returnTo
    | CssClassPrompt (inner, _) -> inner
    | RenamePrompt (inner, _) -> inner
    | m -> m

let commandsForPalette (model: VM) (returnTo: Mode) : CommandEntry2 list =
    let sel = paletteWasSelecting returnTo
    commandRegistry
    |> List.filter (fun c ->
        match commandFor c.id with
        | None -> false
        | Some e ->
            inKeyScope sel e.keyScope
            && (c.id <> Load || loadAvailable model)
            && (c.id <> Cancel || cancelAvailable model))

let filteredCommands (model: VM) (returnTo: Mode) (query: string) : CommandEntry2 list =
    let baseList = commandsForPalette model returnTo
    if query = "" then baseList
    else
        let q = query.ToLowerInvariant()
        baseList
        |> List.filter (fun c ->
            c.name.ToLowerInvariant().Contains q)

let tryFindCommand (id: CommandId) : CommandEntry2 option =
    commandRegistry |> List.tryFind (fun c -> c.id = id)
