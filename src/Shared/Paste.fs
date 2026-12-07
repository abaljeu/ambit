module Gambol.Shared.Paste

open System
open Gambol.Shared

let private ownedChildren = ChildNode.owners

/// Parse clipboard plain text into (nodeText, depth) pairs.
/// Tabs at the start of a line indicate nesting depth.
/// Runs of 2+ consecutive blank lines collapse to a single blank entry.
let parsePasteText (text: string) : (string * int) list =
    let lines =
        text.Split([| "\r\n"; "\r"; "\n" |], System.StringSplitOptions.None)
        |> Array.toList
    let parsed =
        lines
        |> List.map (fun line ->
            let depth = line |> Seq.takeWhile ((=) '\t') |> Seq.length
            (line.Substring(depth), depth))
    // Collapse runs of 2+ consecutive blank lines to 1 blank
    let rec collapse acc lastWasBlank entries =
        match entries with
        | [] -> List.rev acc
        | (text, _) :: rest when text = "" && lastWasBlank -> collapse acc true rest
        | (text, depth) :: rest -> collapse ((text, depth) :: acc) (text = "") rest
    collapse [] false parsed

/// Turn a list of (text, depth) pairs into NewNode + Replace ops that wire
/// the nodes into a subtree.  Returns (topLevelIds, ops).
let buildPasteOps (entries: (string * int) list) : NodeId list * Op list =
    let withIds = entries |> List.map (fun (text, depth) -> (NodeId.New(), text, depth))
    let addChild childrenMap parentId nodeId =
        let existing = childrenMap |> Map.tryFind parentId |> Option.defaultValue []
        childrenMap |> Map.add parentId (existing @ [nodeId])
    let childrenMap, topLevel, _ =
        withIds |> List.fold (fun (childrenMap, topLevel, stack) (nodeId, _, depth) ->
            let stack = stack |> List.skipWhile (fun (d, _) -> d >= depth)
            match stack with
            | (_, parentId) :: _ ->
                addChild childrenMap parentId nodeId, topLevel, (depth, nodeId) :: stack
            | [] ->
                childrenMap, topLevel @ [nodeId], (depth, nodeId) :: stack
        ) (Map.empty, [], [])
    let newNodeOps = withIds |> List.map (fun (id, text, _) -> Op.NewNode(id, text))
    let replaceOps =
        childrenMap
        |> Map.toList
        |> List.map (fun (parentId, childIds) ->
            ChildListWire.insertAt parentId [] 0 (ownedChildren childIds))
    topLevel, newNodeOps @ replaceOps

// ---------------------------------------------------------------------------
// Copy / Cut clipboard support
// ---------------------------------------------------------------------------

/// Serialize selected nodes and their visible (unfolded) children as tab-indented
/// text, identical to the snapshot format.  Called synchronously in the copy/cut
/// event handler so the result can be written to e.clipboardData before returning.
let serializeSubtree (graph: Graph) (siteMap: SiteMap) (topLevelIds: NodeId list) : string =
    let occIdx = ViewModel.buildOccurrenceIndex siteMap
    let sb = Text.StringBuilder()
    let nl = Environment.NewLine
    let rec walk (depth: int) (nodeId: NodeId) =
        match Map.tryFind nodeId graph.nodes with
        | None -> ()
        | Some node ->
            sb.Append(String.replicate depth "\t")
                .Append(node.text)
                .Append(nl)
            |> ignore
            match Map.tryFind nodeId occIdx |> Option.bind List.tryHead
                  |> Option.bind (fun instId ->
                      Map.tryFind instId siteMap.entries) with
            | Some entry when entry.expanded ->
                entry.children |> List.iter (fun childInstId ->
                    walk (depth + 1) siteMap.entries.[childInstId].nodeId)
            | _ -> ()
    topLevelIds |> List.iter (walk 0)
    sb.ToString()

/// Header for a clipboard node. A missing Header is None.
let private readClipboardNode (graph: Graph) (nodeId: NodeId) : Node option =
    Map.tryFind nodeId graph.nodes

/// Collect selected nodes and their visible children into a self-contained
/// ClipboardContent. Receives top-level children directly from a parent.children slice.
/// Each node's children list is trimmed to only the visible (unfolded) children.
let collectSubtree (graph: Graph) (siteMap: SiteMap) 
        (topLevelChildren: ChildNode list) : ClipboardContent =
    let occIdx = ViewModel.buildOccurrenceIndex siteMap
    let findEntry nodeId =
        Map.tryFind nodeId occIdx
        |> Option.bind List.tryHead
        |> Option.bind (fun instId -> Map.tryFind instId siteMap.entries)
    let rec walk
        (accNodes: Map<NodeId, Node>)
        (accChildMap: Map<NodeId, ChildNode list>)
        (nodeId: NodeId)
        (visibleChildren: ChildNode list)
        (visibleChildInstIds: SiteId list)
        =
        match readClipboardNode graph nodeId with
        | None -> accNodes, accChildMap
        | Some node ->
            let accNodes = accNodes |> Map.add nodeId node
            let accChildMap = accChildMap |> Map.add nodeId visibleChildren
            visibleChildInstIds |> List.fold (fun (accNodes, accChildMap) childInstId ->
                let childEntry = siteMap.entries.[childInstId]
                let grandchildren = if childEntry.expanded then childEntry.children else []
                let visibleGrandchildren =
                    if childEntry.expanded then
                        Graph.children graph childEntry.nodeId
                    else
                        []
                walk
                    accNodes
                    accChildMap
                    childEntry.nodeId
                    visibleGrandchildren
                    grandchildren) (accNodes, accChildMap)
    let nodes, childMap =
        topLevelChildren |> List.fold (fun (accNodes, accChildMap) topChild ->
            let topId = topChild.id
            match findEntry topId with
            | Some topEntry ->
                let children = if topEntry.expanded then topEntry.children else []
                let visibleChildren =
                    if topEntry.expanded then Graph.children graph topId else []
                walk accNodes accChildMap topId visibleChildren children
            | None ->
                match readClipboardNode graph topId with
                | None -> accNodes, accChildMap
                | Some node ->
                    Map.add topId node accNodes,
                    Map.add topId [] accChildMap
        ) (Map.empty, Map.empty)
    let topLevelIds =
        topLevelChildren
        |> List.map (fun child -> child.id)
        |> List.filter (fun id -> Map.containsKey id nodes)
    { topLevelIds = topLevelIds
      nodes = nodes
      childMap = childMap }

/// Remap all NodeIds in a ClipboardContent to fresh ones, producing NewNode +
/// Replace ops that recreate the subtree with independent identities (deep copy).
let buildPasteOpsFromClipboard (clipboard: ClipboardContent) : NodeId list * Op list =
    let idMap =
        clipboard.nodes
        |> Map.toList
        |> List.map (fun (oldId, _) -> oldId, NodeId.New())
        |> Map.ofList
    let mapId oldId = idMap.[oldId]
    let newTopLevelIds = clipboard.topLevelIds |> List.map mapId
    let newNodeOps =
        clipboard.nodes
        |> Map.toList
        |> List.map (fun (oldId, node) -> Op.NewNode(mapId oldId, node.text))
    let replaceOps =
        clipboard.childMap
        |> Map.toList
        |> List.choose (fun (oldId, kids) ->
            if kids.IsEmpty then None
            else
                let remappedChildren = // not sure about this
                    kids
                    |> List.map (fun child -> { child with id = mapId child.id })
                Some (ChildListWire.insertAt (mapId oldId) [] 0 remappedChildren))
    newTopLevelIds, newNodeOps @ replaceOps

/// Where the caret or the selection goes after a paste. The value does not
/// read the edit field. The caller passes the caret index and the node texts.
[<RequireQualifiedAccess>]
type PasteAfterRequest =
    | OneLine of caretUtf16: int * pastedUtf16: int * nodeUtf16: int
    | CreatedTexts of string list
    | Select of start: int * pastedCount: int * childCount: int

[<RequireQualifiedAccess>]
type PasteAfter =
    | EditFocus of EditCaret
    | EditLastCreated of index: int * caret: EditCaret
    | SelectNode of start: int * endd: int * focus: int

let private caretAtEnd (length: int) =
    EditCaret.utf16ClampedToLength length length

let private caretAfterInsert (caretUtf16: int) (pastedUtf16: int) (nodeUtf16: int) =
    EditCaret.utf16ClampedToLength (caretUtf16 + pastedUtf16) nodeUtf16

/// One plain line stays on the edited node, at the end of the inserted text.
/// Several created nodes: the caret is at the end of the last one's text.
/// Select mode: the one node after the pasted span, or the last pasted node
/// when that span already ends the parent.
let placeAfterPaste (request: PasteAfterRequest) : PasteAfter =
    match request with
    | PasteAfterRequest.OneLine (caretUtf16, pastedUtf16, nodeUtf16) ->
        PasteAfter.EditFocus (caretAfterInsert caretUtf16 pastedUtf16 nodeUtf16)
    | PasteAfterRequest.CreatedTexts texts ->
        match List.tryLast texts with
        | None -> PasteAfter.EditFocus (EditCaret.Utf16Index 0)
        | Some last ->
            PasteAfter.EditLastCreated (texts.Length - 1, caretAtEnd last.Length)
    | PasteAfterRequest.Select (start, pastedCount, childCount) ->
        let after = start + pastedCount
        if pastedCount > 0 && after < childCount then
            PasteAfter.SelectNode (after, after + 1, after)
        else
            let last = max start (start + pastedCount - 1)
            PasteAfter.SelectNode (last, last + 1, last)

let private focusedNodeText (model: VM) : string =
    match model.selectedNodes with
    | None -> ""
    | Some sel ->
        match ViewModelSelection.tryFocusedNodeId model.graph sel with
        | None -> ""
        | Some nodeId ->
            match Map.tryFind nodeId model.graph.nodes with
            | Some node -> node.text
            | None -> ""

/// End index of one insert that grows `beforeText` into `afterText`.
let private insertionEnd (beforeText: string) (afterText: string) : int option =
    let pasted = afterText.Length - beforeText.Length
    if pasted <= 0 then
        None
    else
        let rec find (index: int) : int option =
            if index > beforeText.Length then
                None
            elif beforeText.[index..] = afterText.[index + pasted ..] then
                Some (index + pasted)
            elif index < beforeText.Length
                && beforeText.[index] = afterText.[index] then
                find (index + 1)
            else
                None
        find 0

/// One-line paste while the field caret is kept. `model.mode` still has the
/// pre-paste caret (index 0 on the stale-empty path). None when the focused
/// node text did not grow by one insertion, as on poll and sync.
let keptOneLineRequest (previous: VM) (model: VM) : PasteAfterRequest option =
    if not (EditingCaretPreserve.shouldPreserveDomCaret (Some previous) model) then
        None
    else
        let beforeText = focusedNodeText previous
        let afterText = focusedNodeText model
        match insertionEnd beforeText afterText with
        | None -> None
        | Some endUtf16 ->
            let pastedUtf16 = afterText.Length - beforeText.Length
            let caretUtf16 = endUtf16 - pastedUtf16
            Some (PasteAfterRequest.OneLine(caretUtf16, pastedUtf16, afterText.Length))

/// UTF-16 index at the end of a one-line paste. The caret on `model.mode`
/// is not the answer: that index is the pre-paste caret on the kept path.
let caretUtf16AfterKeptPaste (model: VM) (request: PasteAfterRequest) : int =
    match model.mode, placeAfterPaste request with
    | Editing _, PasteAfter.EditFocus (EditCaret.Utf16Index index) -> index
    | _, PasteAfter.EditFocus (EditCaret.Utf16Index index) -> index
    | _, PasteAfter.EditFocus EditCaret.EndOfText ->
        match request with
        | PasteAfterRequest.OneLine (_, _, nodeUtf16) -> nodeUtf16
        | _ -> 0
    | _ -> 0
