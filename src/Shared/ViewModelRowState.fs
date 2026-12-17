namespace Gambol.Shared

// ---------------------------------------------------------------------------
// Row selection, file indicator, and label helpers
// ---------------------------------------------------------------------------

module ViewModelRowState =

    open ViewModelSelection

    /// True when entry is directly within the selected index range AND is a child
    /// of the exact same parent instance that the selection was made on.
    /// Prevents sibling occurrences of the same NodeId (DIGRAPH links) from lighting up.
    let private isInstanceDirectlySelected (sel: Selection) (_siteMap: SiteMap) (entry: SiteEntry) : bool =
        match entry.parentInstanceId with
        | Some parentInstId when parentInstId = sel.range.parent.instanceId ->
            entry.childIndex >= sel.range.start && entry.childIndex < sel.range.endd
        | _ -> false

    /// True when entry is at the focused index AND is a child of the exact same
    /// parent instance that the selection was made on.
    let private isInstanceFocused (sel: Selection) (_siteMap: SiteMap) (entry: SiteEntry) : bool =
        match entry.parentInstanceId with
        | Some parentInstId when parentInstId = sel.range.parent.instanceId ->
            entry.childIndex = sel.focus
        | _ -> false

    /// Walk up the parentInstanceId chain: true if entry or any ancestor satisfies pred.
    let private ancestorMatch (siteMap: SiteMap) (entry: SiteEntry) (pred: SiteEntry -> bool) : bool =
        let rec go parentInstId =
            match parentInstId with
            | None -> false
            | Some pid ->
                match Map.tryFind pid siteMap.entries with
                | None -> false
                | Some pe -> pred pe || go pe.parentInstanceId
        pred entry || go entry.parentInstanceId

    let isEntrySelected (model: VM) (entry: SiteEntry) =
        if model.selectedNodes = None && entry.parentInstanceId = None then true
        else
            match model.selectedNodes with
            | None -> false
            | Some sel -> ancestorMatch model.siteMap entry (isInstanceDirectlySelected sel model.siteMap)

    let isEntryFocused (model: VM) (entry: SiteEntry) =
        if model.selectedNodes = None && entry.parentInstanceId = None then true
        else
            match model.selectedNodes with
            | None -> false
            | Some sel -> ancestorMatch model.siteMap entry (isInstanceFocused sel model.siteMap)

    let isEditingEntry (model: VM) (entry: SiteEntry) : bool =
        let effectiveMode =
            match model.mode with
            | CommandPalette (_, _, ret) -> ret
            | SearchDialog s -> s.returnTo
            | FileSearchDialog s -> s.returnTo
            | CssClassPrompt (ret, _) -> ret
            | RenamePrompt (ret, _) -> ret
            | m -> m
        match effectiveMode, model.selectedNodes with
        | Editing _, None    -> entry.parentInstanceId = None
        | Editing _, Some sel -> isInstanceFocused sel model.siteMap entry
        | _ -> false

    /// `#edit-input` seed: keep a real draft; if the snapshot is empty and
    /// the focused Node has text, hydrate from Graph (not a blank box).
    let editInputSeedText (draft: string) (nodeText: string) =
        if draft = "" && nodeText <> "" then nodeText else draft

    let tryVisibleEditingEntry (model: VM) : SiteEntry option =
        ViewModelSiteMap.getVisibleInstanceIds model.siteMap
        |> List.tryPick (fun id ->
            Map.tryFind id model.siteMap.entries
            |> Option.filter (isEditingEntry model))

    let private recoveredEditingSelection (model: VM) : Selection option =
        let fromGraphFocus =
            match model.selectedNodes with
            | Some sel ->
                tryFocusedNodeId model.graph sel
                |> Option.bind (singleSelection model.graph model.siteMap)
            | None -> None
        let fromInstance =
            model.selectedNodes
            |> Option.bind focusedInstanceId
            |> Option.bind (singleSelectionForInstance model.siteMap)
        fromInstance
        |> Option.orElse fromGraphFocus
        |> Option.orElse (
            ViewModelSiteMap.firstChildSelection model.siteMap model.zoomRoot)

    /// Stale-empty snapshot only: draft "" on a Node that has text.
    /// A non-empty draft, including one that differs from Node.text, stays.
    let private staleEmptyEditingMode (draft: string) (nodeText: string) : Mode option =
        if draft = "" && nodeText <> "" then
            Some (Editing (nodeText, EditCaret.Utf16Index 0))
        else
            None

    let private snapshotKeepingDraft (model: VM) (nodeText: string) : Mode =
        match model.mode with
        | Editing (draft, _) ->
            match staleEmptyEditingMode draft nodeText with
            | Some mode -> mode
            | None -> model.mode
        | _ -> model.mode

    let private editingSnapshotFor (model: VM) (sel: Selection) : Mode =
        match tryFocusedNodeId model.graph sel with
        | Some nid ->
            match Map.tryFind nid model.graph.nodes with
            | Some node -> snapshotKeepingDraft model node.text
            | None -> model.mode
        | None -> model.mode

    let private rehydrateEditingFromNode (model: VM) (entry: SiteEntry) =
        match Map.tryFind entry.nodeId model.graph.nodes with
        | None -> model
        | Some node ->
            match snapshotKeepingDraft model node.text with
            | mode when LanguagePrimitives.PhysicalEquality mode model.mode ->
                model
            | mode -> { model with mode = mode }

    /// Site-map refresh while Editing. A stale-empty draft ("") on a Node
    /// with text becomes that text and caret 0, so a remount can show the
    /// Node. Any other draft and its caret stay. A mounted blank box is not
    /// rewritten in the DOM here; see `mountedBlankEditText`.
    let retargetEditingSelection (model: VM) : VM =
        match model.mode with
        | Editing _ ->
            match tryVisibleEditingEntry model with
            | Some entry -> rehydrateEditingFromNode model entry
            | None ->
                match recoveredEditingSelection model with
                | None -> model
                | Some sel ->
                    { model with
                        selectedNodes = Some sel
                        mode = editingSnapshotFor model sel }
        | _ -> model

    let private sameFocusedInstance (prior: Selection) (next: Selection) =
        match focusedInstanceId prior, focusedInstanceId next with
        | Some priorId, Some nextId -> priorId = nextId
        | _ -> false

    /// Server sync: keep an `Editing` draft only when `next` is still `prior`'s
    /// focused instance. A removed node ends edit, then adopts `next` as `Selecting`.
    let finishServerSyncEditing
        (prior: Selection)
        (next: Selection option)
        (model: VM)
        : VM =
        match next |> Option.filter (sameFocusedInstance prior) with
        | Some kept ->
            { model with selectedNodes = Some kept }
            |> retargetEditingSelection
        | None ->
            let dropped =
                match model.mode with
                | Editing _ -> { model with mode = Selecting }
                | _ -> model
            match next with
            | Some sel ->
                { dropped with selectedNodes = Some sel }
                |> retargetEditingSelection
            | None -> retargetEditingSelection dropped

    /// Text for a mounted `#edit-input` that is still blank after stale-empty
    /// recovery. Live characters stay. Writing this text stops commit from
    /// posting the blank over the Node.
    let mountedBlankEditText (domText: string) (before: VM) (after: VM) : string option =
        if domText <> "" then
            None
        else
            match before.mode, after.mode, tryVisibleEditingEntry after with
            | Editing ("", _), Editing (draft, _), Some entry when draft <> "" ->
                match Map.tryFind entry.nodeId after.graph.nodes with
                | Some node when node.text = draft -> Some draft
                | _ -> None
            | _ -> None

    /// Enter edit mode for a view-line instance in one model step (selection + Editing).
    /// Returns None for unknown instances or the graph root node.
    /// A known instance with no Header keeps the current mode.
    let startEditInstanceAtPos (instanceId: SiteId) (cursorPos: int) (model: VM) : VM option =
        match Map.tryFind instanceId model.siteMap.entries with
        | None -> None
        | Some entry when entry.nodeId = model.graph.root -> None
        | Some entry ->
            let selectedNodes =
                if instanceId = model.siteMap.rootId then
                    None
                else
                    singleSelectionForInstance model.siteMap instanceId
            match Map.tryFind entry.nodeId model.graph.nodes with
            | None -> Some { model with selectedNodes = selectedNodes }
            | Some node ->
                Some
                    { model with
                        selectedNodes = selectedNodes
                        mode = Editing (node.text, EditCaret.Utf16Index cursorPos) }

    let isActiveEntry (model: VM) (entry: SiteEntry) : bool =
        match model.selectedNodes with
        | None -> entry.instanceId = model.siteMap.rootId
        | Some sel -> focusedInstanceId sel = Some entry.instanceId

    let activeNodeId (model: VM) : NodeId option =
        match model.selectedNodes with
        | None ->
            model.siteMap.entries
            |> Map.tryFind model.siteMap.rootId
            |> Option.map (fun entry -> entry.nodeId)
        | Some sel ->
            tryFocusedNodeId model.graph sel
            |> Option.orElse (
                focusedInstanceId sel
                |> Option.bind (fun instId -> Map.tryFind instId model.siteMap.entries)
                |> Option.map (fun entry -> entry.nodeId))

    let tryFindFocusedPath (graph: Graph) (sel: Selection) : (NodeId * string) option =
        let focusId = focusedNodeId graph sel

        NodeDesktopPath.pathForNodeId graph focusId
        |> Option.map (fun path -> focusId, path)

    let activeFileReference (model: VM) : (NodeId * FileReference) option =
        activeNodeId model
        |> Option.bind (fun nodeId ->
            NodeDesktopPath.fileReferenceForNodeId model.graph nodeId
            |> Option.map (fun fileRef -> nodeId, fileRef))

    let private indicatorMatches nodeId path =
        function
        | CheckingFileStatus (indicatorNodeId, indicatorPath)
        | FileStatusIndicator (indicatorNodeId, indicatorPath, _, _) ->
            indicatorNodeId = nodeId && indicatorPath = path
        | _ -> false

    let private refreshDesktopMappedFileIndicator nodeId path model =
        match model.desktopCapabilities with
        | None -> { model with desktopFileIndicator = BlankFileIndicator }, []
        | Some { file = { canStatus = false } } ->
            { model with desktopFileIndicator = BlankFileIndicator }, []
        | Some _ when indicatorMatches nodeId path model.desktopFileIndicator -> model, []
        | Some { file = { canStatus = true } } ->
            { model with desktopFileIndicator = CheckingFileStatus (nodeId, path) },
            [ RequestDesktopFileStatus (nodeId, path) ]

    let private refreshWorkspaceFileIndicator nodeId path model =
        match model.serverCapabilities with
        | Some { canFileStatus = true } ->
            if indicatorMatches nodeId path model.desktopFileIndicator then
                model, []
            else
                { model with desktopFileIndicator = CheckingFileStatus (nodeId, path) },
                [ RequestServerFileStatus (nodeId, path) ]
        | Some { canFileStatus = false } ->
            refreshDesktopMappedFileIndicator nodeId path model
        | None ->
            { model with desktopFileIndicator = BlankFileIndicator }, []

    let refreshDesktopFileIndicator (model: VM) : VM * Effect list =
        match activeFileReference model with
        | None
        | Some (_, NoFileReference) ->
            { model with desktopFileIndicator = BlankFileIndicator }, []
        | Some (_, InvalidFileReference) ->
            { model with desktopFileIndicator = InvalidFileReferenceIndicator }, []
        | Some (nodeId, FileReference path) ->
            if path.StartsWith(NodeDesktopPath.rootPrefix, System.StringComparison.Ordinal) then
                refreshWorkspaceFileIndicator nodeId path model
            else
                refreshDesktopMappedFileIndicator nodeId path model

    let applyDesktopFileStatus
        (nodeId: NodeId)
        (path: string)
        (status: DesktopFileStatus)
        (sourceModifiedUtc: System.DateTime option)
        (model: VM)
        : VM =
        match activeFileReference model with
        | Some (activeNodeId, FileReference activePath)
            when activeNodeId = nodeId && activePath = path ->
            { model with
                desktopFileIndicator =
                    FileStatusIndicator (nodeId, path, status, sourceModifiedUtc) }
        | _ -> model

    let desktopFileIndicatorText (model: VM) (entry: SiteEntry) (node: Node) : string =
        if not (isActiveEntry model entry) then ""
        else
            match model.desktopFileIndicator with
            | FileStatusIndicator (_, _, status, sourceModifiedUtc) ->
                FileSyncIndicator.indicatorTextForStatus node.updateTime status sourceModifiedUtc
            | other -> DesktopFileIndicator.toText other

    let private isSpecialArtifactNode (node: Node) : bool =
        match node.kind with
        | Special (Workspace | Directory | File)
            when not (Graph.isSystemDirectoryNode node.id) -> true
        | _ -> false

    let private graphContainsArtifactPath (graph: Graph) (path: string) : bool =
        match NodeDesktopPath.canonicalDesktopPath graph path with
        | None -> false
        | Some canonicalPath ->
            graph.nodes
            |> Map.toSeq
            |> Seq.map snd
            |> Seq.filter (fun n ->
                match n.kind with
                | Special (Workspace | Directory | File) -> true
                | _ -> false)
            |> Seq.choose (fun n -> NodeDesktopPath.pathForNodeId graph n.id)
            |> Seq.choose (NodeDesktopPath.canonicalDesktopPath graph)
            |> Seq.exists ((=) canonicalPath)

    /// Graph-derived indicator when the row's artifact cannot resolve (same DU as desktop).
    let rowArtifactIndicatorState
        (model: VM)
        (_entry: SiteEntry)
        (node: Node)
        : DesktopFileIndicator option =
        if isSpecialArtifactNode node
           && Option.isNone (NodeDesktopPath.pathForNodeId model.graph node.id) then
            Some AbsentArtifactIndicator
        else
            match FileReference.parseFirst node.text with
            | InvalidFileReference -> Some InvalidFileReferenceIndicator
            | FileReference path
                when path.StartsWith(NodeDesktopPath.rootPrefix)
                     && not (graphContainsArtifactPath model.graph path) ->
                Some AbsentArtifactIndicator
            | _ -> None

    /// Outline row label: Special nodes prefer `text`, then `name`; canonical nodes keep `text`.
    let outlineDisplayText (node: Node) : string =
        if Graph.isCanonicalNode node.id then
            node.text
        else
            if NodeKind.artifact node.kind then
                if node.text <> "" then
                    node.text
                else
                    match node.name with
                    | Filename.Ok n -> n
                    | _ -> ""
            else
                node.text

    /// Display labels for the zoom ingress path (root → … → zoomRoot).
    let zoomIngressPathTexts
        (graph: Graph)
        (zoomRoot: NodeId)
        (stack: (NodeId * int) list)
        : string list =
        ViewModelOccurrence.zoomIngressPathIds zoomRoot stack
        |> List.choose (fun id -> Map.tryFind id graph.nodes)
        |> List.map outlineDisplayText

    /// Right-hand row label from `Node.name` (Empty → blank).
    let rowNameDisplayText (name: Filename) : string =
        match name with
        | Filename.Ok s | Filename.Invalid s -> s
        | Filename.Empty -> ""

    let specialKindRowClass (nodeId: NodeId) (kind: NodeKind) : string option =
        if nodeId = Graph.trashId then
            Some "amb-row-special-trash"
        elif nodeId = Graph.systemId then
            Some "amb-row-special-system"
        else
            match kind with
            | Normal -> None
            | Special Workspaces -> Some "amb-row-special-workspaces"
            | Special Workspace -> Some "amb-row-special-workspace"
            | Special Directory -> Some "amb-row-special-directory"
            | Special File -> Some "amb-row-special-file"

    let specialKindSymbol (nodeId: NodeId) (kind: NodeKind) : string option =
        if nodeId = Graph.trashId then
            Some "\u00D7"
        elif nodeId = Graph.systemId then
            Some "\u2699"
        else
            match kind with
            | Normal -> None
            | Special Workspaces -> Some "\u229E"
            | Special Workspace -> Some "@"
            | Special Directory -> Some "\u25A4"
            | Special File -> Some "\u2261"

    let rowArtifactAbsentClassEligible (model: VM) (entry: SiteEntry) (node: Node) : bool =
        (isSpecialArtifactNode node
         && rowArtifactIndicatorState model entry node = Some AbsentArtifactIndicator)
        || (isActiveEntry model entry
            && match model.desktopFileIndicator with
               | FileStatusIndicator (_, _, MissingArtifact, _) -> true
               | _ -> false)

    let private rowOwnership (model: VM) (entry: SiteEntry) : Ownership =
        entry.parentInstanceId
        |> Option.bind (fun parentId -> Map.tryFind parentId model.siteMap.entries)
        |> Option.bind (fun parent ->
            model.graph.nodes
            |> Map.tryFind parent.nodeId
            |> Option.bind (fun _ ->
                GraphChildren.get model.graph parent.nodeId
                |> List.tryItem entry.childIndex
                |> Option.map (fun child ->
                    Node.childOwnership model.graph parent.nodeId child)))
        |> Option.defaultValue Ownership.Owner

    let rowOwnershipClass (model: VM) (entry: SiteEntry) : string =
        match rowOwnership model entry with
        | Ownership.Owner -> "amb-row-owned"
        | Ownership.Ref -> "amb-row-ref"

    let rowFileUnparsedClassEligible (model: VM) (entry: SiteEntry) : bool =
        rowOwnership model entry = Ownership.Owner
        && DocumentPartition.isMemberOfUnparsedFile model.graph entry.nodeId

    /// Unparsed observation: owned File membership, or Unparsed Directory root.
    let rowUnparsedObservationEligible (model: VM) (entry: SiteEntry) : bool =
        rowFileUnparsedClassEligible model entry
        || (rowOwnership model entry = Ownership.Owner
            && match Map.tryFind entry.nodeId model.graph.nodes with
               | Some { kind = Special Directory
                        documentState = ds } when
                   DocumentState.toLegacy ds = Unparsed ->
                   true
               | _ -> false)

    let private normalizeWorkspaceLabel (label: string) =
        if isNull label then ""
        else label.Trim().ToLowerInvariant()

    let canCompareWorkspacePathSync (model: VM) (label: string) : bool =
        DesktopCapabilities.canWorkspaceSync model.desktopCapabilities
        && Set.contains
            (normalizeWorkspaceLabel label)
            model.workspaceMappedLabels

    let private tryParseLabelRelative (model: VM) (nodeId: NodeId) =
        NodeDesktopPath.pathForNodeId model.graph nodeId
        |> Option.bind NodeDesktopPath.tryParseWorkspacePath
        |> Option.bind (fun (label, tail) ->
            match WorkspaceSyncScope.normalizeRelative (tail.TrimEnd('/')) with
            | Error _ -> None
            | Ok relative -> Some(label, relative))

    let tryWorkspaceSyncFact
        (model: VM)
        (nodeId: NodeId)
        : (string * WorkspaceSyncPathFact) option =
        tryParseLabelRelative model nodeId
        |> Option.bind (fun (label, relative) ->
            model.workspaceSyncFacts
            |> Map.tryFind (normalizeWorkspaceLabel label)
            |> Option.bind (Map.tryFind relative)
            |> Option.map (fun fact -> label, fact))

    let applyWorkspacePathSyncSnapshot
        (mappedLabels: Set<string>)
        (factsByLabel: Map<string, Map<string, WorkspaceSyncPathFact>>)
        (model: VM)
        : VM =
        let labels =
            mappedLabels
            |> Set.map normalizeWorkspaceLabel
        let facts =
            factsByLabel
            |> Map.toList
            |> List.map (fun (k, v) -> normalizeWorkspaceLabel k, v)
            |> Map.ofList
        { model with
            workspaceMappedLabels = labels
            workspaceSyncFacts = facts }

    /// Host-aware path sync status for Workspace/File/Directory rows (and Unparsed elsewhere).
    let rowWorkspacePathSyncStatus
        (model: VM)
        (entry: SiteEntry)
        (node: Node)
        : WorkspacePathSyncStatus option =
        let unparsed = rowUnparsedObservationEligible model entry
        match
            DocumentPartition.isMemberOfPullingFile model.graph entry.nodeId,
            node.kind
        with
        | true, _ -> Some WorkspacePathSyncStatus.PullingFile
        | false, Special (Workspace | File | Directory) ->
            match tryWorkspaceSyncFact model entry.nodeId with
            | Some(label, fact) ->
                WorkspacePathSyncStatus.resolveWithNodeStamp
                    (canCompareWorkspacePathSync model label)
                    (Some fact)
                    node.updateTime
                    unparsed
            | None ->
                match tryParseLabelRelative model entry.nodeId with
                | Some(label, _) ->
                    WorkspacePathSyncStatus.resolveWithNodeStamp
                        (canCompareWorkspacePathSync model label)
                        None
                        node.updateTime
                        unparsed
                | None ->
                    WorkspacePathSyncStatus.resolveWithNodeStamp
                        false
                        None
                        node.updateTime
                        unparsed
        | false, _ ->
            WorkspacePathSyncStatus.resolveWithNodeStamp
                false
                None
                node.updateTime
                unparsed

    let rowWorkspacePathSyncClass
        (model: VM)
        (entry: SiteEntry)
        (node: Node)
        : string option =
        rowWorkspacePathSyncStatus model entry node
        |> Option.map WorkspacePathSyncStatus.rowClass

    /// Workspaces, System, and Trash only — other kinds use sync glyphs or blank.
    let rowFileIndicatorKindSymbol (nodeId: NodeId) (kind: NodeKind) : string option =
        if nodeId = Graph.trashId then
            Some "\u00D7"
        elif nodeId = Graph.systemId then
            Some "\u2699"
        else
            match kind with
            | Special Workspaces -> Some "\u229E"
            | _ -> None

    let rowFileIndicator (model: VM) (entry: SiteEntry) (node: Node) : string * string option =
        match rowWorkspacePathSyncStatus model entry node with
        | Some status ->
            WorkspacePathSyncStatus.glyph status,
            Some(WorkspacePathSyncStatus.shortLabel status)
        | None ->
            rowFileIndicatorKindSymbol node.id node.kind |> Option.defaultValue "", None

    let rowFileIndicatorText (model: VM) (entry: SiteEntry) (node: Node) : string =
        rowFileIndicator model entry node |> fst

    let addSpecialKindRowClass (nodeId: NodeId) (kind: NodeKind) (className: string) : string =
        match specialKindRowClass nodeId kind with
        | Some sk -> CssClass.add sk className
        | None -> className

    let private residencyText (graph: Graph) (node: Node) : string =
        let children =
            match GraphChildren.status graph node.id with
            | Loaded -> "Loaded"
            | Unloaded -> "Unloaded"
        let document =
            match Node.documentStateEnum node with
            | Current -> "Current"
            | Unparsed -> "Unparsed"
            | PullingFile -> "PullingFile"
        $"Residency: {children}, {document}"

    /// Desktop local path for a Node (e.g. "d:\life\note.md"), when its workspace label
    /// has a local root mapping. Display-only string join; never a validated resolve.
    let private tryWorkspaceLocalPath (model: VM) (nodeId: NodeId) : string option =
        tryParseLabelRelative model nodeId
        |> Option.bind (fun (label, relative) ->
            Map.tryFind (normalizeWorkspaceLabel label) model.workspaceRoots
            |> Option.map (fun root ->
                let trimmedRoot = root.TrimEnd('\\', '/')
                let relBack = relative.Replace('/', '\\')
                if relBack = "" then trimmedRoot else trimmedRoot + "\\" + relBack))

    /// Remote line for a named Workspace when that label has a configured git remote.
    let private workspaceRemoteLine (model: VM) (node: Node) : string option =
        match node.kind with
        | Special Workspace when node.id <> Graph.rootId ->
            match Filename.tryValue node.name with
            | None -> None
            | Some label ->
                Map.tryFind
                    (normalizeWorkspaceLabel label)
                    model.workspaceRemotes
                |> Option.map WorkspaceRemoteTip.bulletLine
        | _ -> None

    /// Bullet hover-inspector tip: `\n`-joined non-obvious Node facts in fixed order
    /// (Guid tail, residency, workspace path, local path, remote, Update Time, CSS
    /// classes). Each line is self-gating; absent facts are omitted. `formatLocal`
    /// renders a UTC time in the viewer's local zone (injected because Shared has no
    /// browser clock).
    let bulletTip (formatLocal: System.DateTime -> string) (model: VM) (node: Node) : string =
        let workspacePathLine =
            NodeDesktopPath.pathForNodeId model.graph node.id
            |> Option.filter (fun p ->
                p.StartsWith(NodeDesktopPath.rootPrefix, System.StringComparison.Ordinal))
            |> Option.map (fun p -> $"Path: {p}")
        let localPathLine =
            tryWorkspaceLocalPath model node.id
            |> Option.map (fun p -> $"Local: {p}")
        let cssLine =
            match CssClass.toList node.cssClasses with
            | [] -> None
            | classes ->
                let joined = String.concat " " classes
                Some $"Classes: {joined}"
        [ Some $"Guid \u2026{NodeId.GuidTail8 node.id.Value}"
          Some(residencyText model.graph node)
          workspacePathLine
          localPathLine
          workspaceRemoteLine model node
          Some $"Updated: {formatLocal node.updateTime}"
          cssLine ]
        |> List.choose id
        |> String.concat "\n"
