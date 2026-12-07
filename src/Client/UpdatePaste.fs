module Gambol.Client.UpdatePaste

open Gambol.Client.UpdateHelpers
open Gambol.Shared
open Gambol.Shared.Paste
open Gambol.Shared.ViewModel

// ---------------------------------------------------------------------------
// Paste
// ---------------------------------------------------------------------------

/// Parse node IDs format (newline-separated GUIDs) and resolve to existing nodes.
let private tryResolveNodeIdsFormat (nodeIdsText: string) (graph: Graph) : NodeId list option =
    if System.String.IsNullOrWhiteSpace nodeIdsText then None
    else
        let ids =
            nodeIdsText.Split('\n')
            |> Array.toList
            |> List.choose (fun line ->
                match System.Guid.TryParse(line.Trim()) with
                | true, guid ->
                    let id = NodeId guid
                    if Map.containsKey id graph.nodes then Some id else None
                | _ -> None)
        if ids.IsEmpty then None else Some ids

/// Prefer node IDs from clipboard format, else GUIDs parsed from paste entry lines.
let private tryPasteLinkIds
    (graph: Graph) (preferredNodeIds: string option) (entries: (string * int) list)
    : NodeId list option =
    match preferredNodeIds |> Option.bind (fun s -> tryResolveNodeIdsFormat s graph) with
    | Some ids -> Some ids
    | None ->
        let ids =
            entries
            |> List.choose (fun (text, _) ->
                match System.Guid.TryParse(text.Trim()) with
                | true, guid ->
                    let id = NodeId guid
                    if Map.containsKey id graph.nodes then Some id else None
                | _ -> None)
        if ids.IsEmpty then None else Some ids

let private spliceTextAtCaret (line: string) (caret: int) (insert: string) : string =
    line.[..caret - 1] + insert + line.[caret..]

let private oneLineCaretUtf16
    (model: VM) (caretUtf16: int) (pastedUtf16: int) (nodeUtf16: int) =
    let request = PasteAfterRequest.OneLine(caretUtf16, pastedUtf16, nodeUtf16)
    caretUtf16AfterKeptPaste model request

let private rememberOneLine (caretUtf16: int) (pastedUtf16: int) (nodeUtf16: int) =
    OneLinePasteMetrics.publishOneLine caretUtf16 pastedUtf16 nodeUtf16

let private nodeText (graph: Graph) (nodeId: NodeId) =
    match Map.tryFind nodeId graph.nodes with
    | Some node -> node.text
    | None -> ""

let private createdNodeIds (graph: Graph) (topIds: NodeId list) : NodeId list =
    let rec walk acc id =
        let childIds = Graph.children graph id |> List.map (fun child -> child.id)
        List.fold walk (id :: acc) childIds
    topIds |> List.fold walk [] |> List.rev

let private ancestorIds (graph: Graph) (nodeId: NodeId) : NodeId list =
    let rec loop acc id =
        match Graph.tryFindParentAndIndex id graph with
        | None -> acc
        | Some (parentId, _) -> loop (parentId :: acc) parentId
    loop [] nodeId

let private expandCollapsed
    (graph: Graph) (siteMap: SiteMap) (nextId: SiteId) (nodeId: NodeId)
    : SiteMap * SiteId =
    match
        siteMap.entries
        |> Map.tryPick (fun _ entry ->
            if entry.nodeId = nodeId && not entry.expanded then Some entry
            else None)
    with
    | None -> siteMap, nextId
    | Some entry -> expandEntry entry.instanceId graph siteMap nextId

/// New pasted nodes start collapsed. Open each ancestor so the last node has a row.
let private revealCreatedNode (model: VM) (nodeId: NodeId) : VM =
    let siteMap0, next0 =
        reconcileSiteMapFrom
            model.graph model.zoomRoot model.siteMap model.nextSiteId
    let siteMap, nextId =
        ancestorIds model.graph nodeId
        |> List.fold
            (fun (siteMap, nextId) ancestorId ->
                expandCollapsed model.graph siteMap nextId ancestorId)
            (siteMap0, next0)
    { model with siteMap = siteMap; nextSiteId = nextId }

let private selectionAtNode (model: VM) (nodeId: NodeId) : Selection option =
    match model.selectedNodes, Graph.tryFindParentAndIndex nodeId model.graph with
    | Some sel, Some (parentId, index) when parentId = sel.range.parent.nodeId ->
        match Map.tryFind sel.range.parent.instanceId model.siteMap.entries with
        | Some parent ->
            Some
                { range = { parent = parent; start = index; endd = index + 1 }
                  focus = index }
        | None -> singleSelection model.graph model.siteMap nodeId
    | _ -> singleSelection model.graph model.siteMap nodeId

/// Keep `Editing` after paste: baseline text from graph; caret clamped to that text.
let private editingModeAfterPaste (m: VM) (focusId: NodeId) (caretUtf16: int) : VM =
    let t = m.graph.nodes.[focusId].text
    { m with mode = Editing (t, EditCaret.utf16ClampedToLength caretUtf16 t.Length) }

let private editingUnchangedAtCaret (model: VM) (line: string) (caret: int) : VM =
    { model with mode = Editing (line, EditCaret.utf16ClampedToLength caret line.Length) }

/// Edit the last node this paste created, caret at the end of its text.
let private placeOnCreated
    (model: VM) (topIds: NodeId list) (fallbackFocus: NodeId) (fallbackCaret: int)
    : VM =
    let ids = createdNodeIds model.graph topIds
    let texts = ids |> List.map (nodeText model.graph)
    match ids, placeAfterPaste (PasteAfterRequest.CreatedTexts texts) with
    | _, PasteAfter.EditLastCreated (index, caret)
        when index >= 0 && index < ids.Length ->
        let nodeId = ids.[index]
        let shown = revealCreatedNode model nodeId
        match selectionAtNode shown nodeId with
        | Some sel ->
            { shown with
                mode = Editing (texts.[index], caret)
                selectedNodes = Some sel }
        | None -> editingModeAfterPaste shown fallbackFocus fallbackCaret
    | _ -> editingModeAfterPaste model fallbackFocus fallbackCaret

/// The pasted span, with the focus on its first node.
let private selectionOnPastedSpan
    (parent: SiteEntry) (start: int) (pastedCount: int)
    : Selection =
    { range = { parent = parent; start = start; endd = start + pastedCount }
      focus = start }

/// Link paste keeps the pasted span focused on its first node.
/// External paste focuses the node after that span.
let private selectionAfterSelectPaste
    (model: VM) (selRange: SiteNodeRange) (pastedCount: int) (isLink: bool)
    : Selection =
    if isLink then
        selectionOnPastedSpan selRange.parent selRange.start pastedCount
    else
        let childCount = (Graph.children model.graph selRange.parent.nodeId).Length
        let request =
            PasteAfterRequest.Select(selRange.start, pastedCount, childCount)
        match placeAfterPaste request with
        | PasteAfter.SelectNode (start, endd, focus) ->
            { range = { parent = selRange.parent; start = start; endd = endd }
              focus = focus }
        | _ -> selectionOnPastedSpan selRange.parent selRange.start pastedCount

/// Live edit text, caret, and focused node at the moment of paste.
type private PasteEdit = {
    currentText: string
    cursorPos: int
    focusId: NodeId
}

/// Parent row and child index where the paste is applied.
type private PasteSlot = {
    parentId: NodeId
    parentEntry: SiteEntry
    focusIdx: int
}

/// Top-level nodes and ops from one cold-parse paste plan.
type private ColdPastePlan = {
    topLevelIds: NodeId list
    ops: Op list
}

module private ColdPastePlan =
    let empty = { topLevelIds = []; ops = [] }

let private normalizePasteLines (pastedText: string) : string list =
    pastedText.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n')
    |> Array.toList

let private planColdPaste (text: string) : ColdPastePlan option =
    match DocumentColdParse.planPasteOps text with
    | Ok (topLevelIds, ops) -> Some { topLevelIds = topLevelIds; ops = ops }
    | Error _ -> None

let private pasteNodesSelecting
    (model: VM) (sel: Selection) (entries: (string * int) list)
    (preferredNodeIds: string option) (pastedText: string)
    : VM * Effect list =
    let isLink, plan =
        match tryPasteLinkIds model.graph preferredNodeIds entries with
        | Some existingIds ->
            true, { topLevelIds = existingIds; ops = [] }
        | None ->
            match planColdPaste pastedText with
            | Some plan -> false, plan
            | None -> false, ColdPastePlan.empty

    if plan.topLevelIds.IsEmpty then
        model, []
    else
        let selRange = sel.range
        let parentId = selRange.parent.nodeId
        let parentChildren = Graph.children model.graph parentId
        let replaceOp =
            ChildListWire.edit
                parentId
                parentChildren
                selRange.start
                (selRange.endd - selRange.start)
                selRange.start
                (childrenForPaste model.graph plan.topLevelIds)
        match applyAndPost "Paste" (plan.ops @ [replaceOp]) model with
        | Ok (m, effects) ->
            let newSel =
                selectionAfterSelectPaste m selRange plan.topLevelIds.Length isLink
            { m with selectedNodes = Some newSel }, effects
        | Error _ -> model, []

let private pasteEditingLink
    (model: VM) (originalText: string) (currentText: string) (cursorPos: int) (focusId: NodeId)
    (parentId: NodeId) (focusIdx: int) (refIds: NodeId list)
    : VM * Effect list =
    let setTextOps =
        if currentText <> originalText then [ Op.SetText(focusId, originalText, currentText) ]
        else []
    let parentChildren = Graph.children model.graph parentId
    let insertOp =
        ChildListWire.insertAt
            parentId
            parentChildren
            (focusIdx + 1)
            (childrenForPaste model.graph refIds)
    match applyAndPost "Paste" (setTextOps @ [insertOp]) model with
    | Ok (m, effects) -> editingModeAfterPaste m focusId cursorPos, effects
    | Error _ -> model, []

let private pasteEditingSingleLine
    (model: VM) (originalText: string) (currentText: string) (cursorPos: int) (focusId: NodeId)
    (firstText: string)
    : VM * Effect list =
    let newText = spliceTextAtCaret currentText cursorPos firstText
    let afterCaret = oneLineCaretUtf16 model cursorPos firstText.Length newText.Length
    if newText = originalText then
        rememberOneLine cursorPos firstText.Length newText.Length
        editingUnchangedAtCaret model originalText afterCaret, []
    else
        let ops = [ Op.SetText(focusId, originalText, newText) ]
        match applyAndPost "Paste" ops model with
        | Ok (m, effects) ->
            rememberOneLine cursorPos firstText.Length newText.Length
            editingModeAfterPaste m focusId afterCaret, effects
        | Error _ -> model, []

let private pasteEditingMultiline
    (model: VM) (originalText: string) (currentText: string) (cursorPos: int) (focusId: NodeId)
    (parentId: NodeId) (focusIdx: int) (firstText: string) (restText: string)
    : VM * Effect list =
    let newText = spliceTextAtCaret currentText cursorPos firstText
    let setTextOps =
        if newText <> originalText then [ Op.SetText(focusId, originalText, newText) ]
        else []
    let remaining =
        match planColdPaste restText with
        | Some plan -> plan
        | None -> ColdPastePlan.empty
    let parentChildren = Graph.children model.graph parentId
    let insertOps =
        if remaining.topLevelIds.IsEmpty then []
        else
            [ ChildListWire.insertAt
                  parentId
                  parentChildren
                  (focusIdx + 1)
                  (childrenForPaste model.graph remaining.topLevelIds) ]
    let allOps = setTextOps @ remaining.ops @ insertOps
    let afterCaret = oneLineCaretUtf16 model cursorPos firstText.Length newText.Length
    if allOps.IsEmpty then
        rememberOneLine cursorPos firstText.Length newText.Length
        editingUnchangedAtCaret model originalText afterCaret, []
    else
        match applyAndPost "Paste" allOps model with
        | Ok (m, effects) when remaining.topLevelIds.IsEmpty ->
            rememberOneLine cursorPos firstText.Length newText.Length
            editingModeAfterPaste m focusId afterCaret, effects
        | Ok (m, effects) ->
            placeOnCreated m remaining.topLevelIds focusId afterCaret, effects
        | Error _ -> model, []

let private selectPasted
    (model: VM)
    (parent: SiteEntry)
    (start: int)
    (count: int)
    : VM =
    let range = { parent = parent; start = start; endd = start + count }
    { model with
        mode = Selecting
        selectedNodes = Some { range = range; focus = start } }

let private createdOpCount (ops: Op list) =
    ops
    |> List.filter (function
        | Op.NewNode _ | Op.NewSpecialNode _ -> true
        | _ -> false)
    |> List.length

/// Several created nodes take the last-node caret. One node keeps today's place.
let private finishMarkdownPaste
    (model: VM)
    (edit: PasteEdit)
    (slot: PasteSlot)
    (plan: ColdPastePlan)
    (effects: Effect list)
    : VM * Effect list =
    let created = max (createdOpCount plan.ops) plan.topLevelIds.Length
    if created > 1 then
        placeOnCreated model plan.topLevelIds edit.focusId edit.cursorPos, effects
    elif System.String.IsNullOrEmpty edit.currentText then
        selectPasted model slot.parentEntry slot.focusIdx plan.topLevelIds.Length, effects
    else
        editingModeAfterPaste model edit.focusId edit.cursorPos, effects

/// Whole markdown paste. An empty focus node is replaced by the tree.
/// A node that already has text keeps that text; the tree is the next sibling.
let private pasteEditingMarkdown
    (model: VM)
    (originalText: string)
    (edit: PasteEdit)
    (slot: PasteSlot)
    (pastedText: string)
    : VM * Effect list =
    match planColdPaste pastedText with
    | None -> model, []
    | Some plan when List.isEmpty plan.topLevelIds -> model, []
    | Some plan ->
        let empty = System.String.IsNullOrEmpty edit.currentText
        let parentChildren = Graph.children model.graph slot.parentId
        let inserted = childrenForPaste model.graph plan.topLevelIds
        let setTextOps =
            if empty || edit.currentText = originalText then []
            else [ Op.SetText(edit.focusId, originalText, edit.currentText) ]
        let placeOp =
            if empty then
                ChildListWire.edit
                    slot.parentId
                    parentChildren
                    slot.focusIdx
                    1
                    slot.focusIdx
                    inserted
            else
                ChildListWire.insertAt
                    slot.parentId
                    parentChildren
                    (slot.focusIdx + 1)
                    inserted
        match applyAndPost "Paste" (setTextOps @ plan.ops @ [ placeOp ]) model with
        | Error _ -> model, []
        | Ok (m, effects) -> finishMarkdownPaste m edit slot plan effects

let private pasteEditingPlainText
    (model: VM) (originalText: string) (currentText: string) (cursorPos: int) (focusId: NodeId)
    (parentId: NodeId) (focusIdx: int) (pastedText: string)
    : VM * Effect list =
    match normalizePasteLines pastedText with
    | [] -> model, []
    | [ firstLine ] ->
        let depth = firstLine |> Seq.takeWhile ((=) '\t') |> Seq.length
        let firstText = firstLine.Substring(depth)
        pasteEditingSingleLine model originalText currentText cursorPos focusId firstText
    | firstLine :: rest ->
        let depth = firstLine |> Seq.takeWhile ((=) '\t') |> Seq.length
        let firstText = firstLine.Substring(depth)
        let restText = String.concat "\n" rest
        pasteEditingMultiline
            model originalText currentText cursorPos focusId parentId focusIdx firstText restText

let private pasteNodesEditing
    (model: VM) (sel: Selection) (entries: (string * int) list) (preferredNodeIds: string option)
    (originalText: string) (pastedText: string)
    : VM * Effect list =
    let currentText = readEditInputValue ()
    let cursorPos = readEditInputCursor ()
    let focusId = focusedNodeId model.graph sel
    let parentId = sel.range.parent.nodeId
    let focusIdx = sel.focus
    match tryPasteLinkIds model.graph preferredNodeIds entries with
    | Some refIds ->
        pasteEditingLink
            model originalText currentText cursorPos focusId parentId focusIdx refIds
    | None ->
        if DocumentColdParse.pasteRelativePath pastedText
           = DocumentColdParse.PasteMarkdownRelativePath then
            let edit =
                { currentText = currentText
                  cursorPos = cursorPos
                  focusId = focusId }
            let slot =
                { parentId = parentId
                  parentEntry = sel.range.parent
                  focusIdx = focusIdx }
            pasteEditingMarkdown model originalText edit slot pastedText
        else
            pasteEditingPlainText
                model originalText currentText cursorPos focusId parentId focusIdx pastedText

/// When preferredNodeIds is Some (from cut/copy-as-links clipboard format), resolve
/// to existing nodes and insert as links (Op.Replace only, no NewNode).
/// Select mode: replaces selection with resolved nodes.
/// Edit mode: commits current text then inserts resolved nodes as siblings below; stays Editing.
///
/// Otherwise (external text): DocumentColdParse.planPasteOps (markdown line test, else Plain).
/// Select mode: replaces selection with pasted subtree.
/// Edit mode, plain: splices the first line into the node; remaining lines become siblings.
/// Edit mode, markdown: plans the whole paste as one tree.
let pasteNodes (pastedText: string) (preferredNodeIds: string option) (model: VM)
    : VM * Effect list =
    OneLinePasteMetrics.clearOneLine ()
    match model.selectedNodes with
    | None -> model, []
    | Some sel ->
        let entries = parsePasteText pastedText
        if entries.IsEmpty then model, []
        else
            match model.mode with
            | CommandPalette _ | SearchDialog _ | FileSearchDialog _ | CssClassPrompt _ | RenamePrompt _ -> model, []
            | Selecting ->
                pasteNodesSelecting model sel entries preferredNodeIds pastedText
            | Editing (originalText, _) ->
                pasteNodesEditing model sel entries preferredNodeIds originalText pastedText

/// CutSelection: store clipboard content, remove selected nodes, update selection.
/// Post-cut priority: sibling after > sibling before > parent.
let cutSelection (model: VM) : VM * Effect list =
    match model.selectedNodes with
    | None -> model, []
    | Some sel when
        CommandRequest.anyNodeHeaderIsAbsent
            model.graph
            (rangeChildren model.graph sel.range
             |> List.map (fun child -> child.id)) ->
        model, []
    | Some sel ->
        let parentId = sel.range.parent.nodeId
        let parentChildren = Graph.children model.graph parentId
        let selectedChildren = rangeChildren model.graph sel.range
        let cb = collectSubtree model.graph model.siteMap selectedChildren
        let removeOp =
            ChildListWire.removeRange
                parentId
                parentChildren
                sel.range.start
                selectedChildren.Length
        match applyAndPost "Cut" [removeOp] model with
        | Ok (m, effects) ->
            let newChildren = Graph.children m.graph sel.range.parent.nodeId
            let newSel =
                if sel.range.start < newChildren.Length then
                    let i = sel.range.start
                    Some { range = { parent = sel.range.parent; start = i; endd = i + 1 }
                           focus = i }
                elif sel.range.start > 0 then
                    let i = sel.range.start - 1
                    Some { range = { parent = sel.range.parent; start = i; endd = i + 1 }
                           focus = i }
                else
                    singleSelection m.graph m.siteMap sel.range.parent.nodeId
            { m with clipboard = Some cb; selectedNodes = newSel }, effects
        | Error _ -> model, []
