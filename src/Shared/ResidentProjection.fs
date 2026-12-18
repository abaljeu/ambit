namespace Gambol.Shared

/// Projected Graph transitions for a resident (possibly partial) client Graph.
[<RequireQualifiedAccess>]
module ResidentProjection =

    /// Apply one Op under Loaded rules: header facts only when Resident;
    /// structural Replace only when the parent child list is Loaded.
    let internal applyOpAllowing
        (guardUnparsed: bool)
        (changedVersion: EventId option)
        (op: Op)
        (state: GraphAtEvent)
        : ApplyResult
        =
        match op with
        | Op.SetText(nodeId, _, _)
        | Op.SetClasses(nodeId, _, _)
        | Op.SetName(nodeId, _, _)
        | Op.SetUpdateTime(nodeId, _, _) ->
            if Map.containsKey nodeId state.graph.nodes then
                Op.applyAllowing guardUnparsed changedVersion op state
            else
                ApplyResult.Unchanged state
        | Op.Replace(parentId, _, _) ->
            match Map.tryFind parentId state.graph.nodes with
            | Some _ when GraphChildren.isLoaded state.graph parentId ->
                Op.applyAllowing guardUnparsed changedVersion op state
            | _ ->
                ApplyResult.Unchanged state
        | Op.NewNode _
        | Op.NewSpecialNode _ ->
            Op.applyAllowing guardUnparsed changedVersion op state

    let applyOp (op: Op) (state: GraphAtEvent) : ApplyResult =
        applyOpAllowing true (Some EventId.zero) op state

    /// Document-state Notice for a resident Node.
    /// An absent Node stays unchanged.
    /// Parsing and persist Notices do not write this enum.
    let internal applyDocumentNotice (notice: Notice) (state: GraphAtEvent) : ApplyResult =
        match Ev.documentStateFromNotice notice with
        | None -> ApplyResult.Unchanged state
        | Some (nodeId, newState) ->
            if not (Map.containsKey nodeId state.graph.nodes) then
                ApplyResult.Unchanged state
            else
                match Graph.setDocumentState nodeId newState state.graph with
                | Error msg -> ApplyResult.Invalid(state, msg)
                | Ok graph -> ApplyResult.Changed { state with graph = graph }

    let internal applyOpsAllowing
        (guardUnparsed: bool)
        (changedVersion: EventId option)
        (ops: Op list)
        (state: GraphAtEvent)
        : ApplyResult
        =
        let step (accState, hasChanged) op =
            match applyOpAllowing guardUnparsed changedVersion op accState with
            | ApplyResult.Invalid _ as err -> Error err
            | ApplyResult.Unchanged s' -> Ok(s', hasChanged)
            | ApplyResult.Changed s' -> Ok(s', true)

        let result =
            ops
            |> List.fold
                (fun acc op ->
                    match acc with
                    | Error err -> Error err
                    | Ok (s, changed) -> step (s, changed) op)
                (Ok(state, false))

        match result with
        | Error (ApplyResult.Invalid(_, message)) ->
            ApplyResult.Invalid(state, message)
        | Error err -> err
        | Ok (s, false) -> ApplyResult.Unchanged s
        | Ok (s, true) -> ApplyResult.Changed s

    let applyOps (ops: Op list) (state: GraphAtEvent) : ApplyResult =
        applyOpsAllowing true (Some EventId.zero) ops state

    let private casUserMessage (message: string) =
        if message = "old name does not match" then
            Some "can't change the name"
        elif message = "old text does not match" then
            Some "can't change the text"
        elif message = "old classes do not match" then
            Some "can't change the classes"
        elif message = "old span does not match"
             || message = "old span out of bounds" then
            Some "can't change the structure"
        else
            None

    let private firstNote (prior: string option) (next: string option) =
        match prior with
        | Some _ -> prior
        | None -> next

    type SyncPending =
        { pending: Ev list
          submissionId: System.Guid }

    let emptyPending : SyncPending =
        { pending = []
          submissionId = System.Guid.Empty }

    /// Shown when catch-up cannot undo one pending edit. The client stops sync.
    let pendingUndoFailure (commandName: string) (reason: string) =
        $"Undo of pending edit '{commandName}' failed: {reason}"

    let isPendingUndoFailure (detail: string) =
        detail.StartsWith(
            "Undo of pending edit '",
            System.StringComparison.Ordinal)

    let private failedUndo (event: Ev) (state: GraphAtEvent) (reason: string) =
        ApplyResult.Invalid(state, pendingUndoFailure event.commandName reason)

    /// Inverse ops stay open in an Unparsed document. A creation is not in
    /// `Op.invertAll`, so `Op.undo` removes that Node after the inverses.
    let private undoInverses (event: Ev) (state: GraphAtEvent) =
        let inverses = Ev.inverseOps event |> Option.defaultValue []
        if List.isEmpty inverses then
            ApplyResult.Unchanged state
        else
            applyOpsAllowing false (Some EventId.zero) inverses state

    let private undoOneCreation (state: GraphAtEvent) (op: Op) =
        match op with
        | Op.NewNode _
        | Op.NewSpecialNode _ -> Op.undo op state
        | _ -> ApplyResult.Unchanged state

    let private undoCreations (ops: Op list) (state: GraphAtEvent) =
        let step acc op =
            match acc with
            | ApplyResult.Invalid _ -> acc
            | ApplyResult.Changed current
            | ApplyResult.Unchanged current ->
                match undoOneCreation current op with
                | ApplyResult.Unchanged _ -> acc
                | next -> next
        List.fold step (ApplyResult.Unchanged state) ops

    let private combineUndo (inverted: ApplyResult) (creations: ApplyResult) =
        match inverted, creations with
        | _, ApplyResult.Changed next -> ApplyResult.Changed next
        | ApplyResult.Changed next, _ -> ApplyResult.Changed next
        | _ -> creations

    /// Undo one pending edit. An Invalid inverse is the result.
    let internal undoOnePendingEvent (event: Ev) (state: GraphAtEvent) =
        match undoInverses event state with
        | ApplyResult.Invalid (_, reason) -> failedUndo event state reason
        | inverted ->
            let baseState =
                match inverted with
                | ApplyResult.Changed next
                | ApplyResult.Unchanged next -> next
                | ApplyResult.Invalid _ -> state
            let ops = Ev.ops event |> Option.defaultValue []
            match undoCreations ops baseState with
            | ApplyResult.Invalid (_, reason) -> failedUndo event state reason
            | creations -> combineUndo inverted creations

    /// Undo these edits from last to first. An Invalid undo is returned
    /// on the starting Graph.
    let internal undoPendingEvents (events: Ev list) (state: GraphAtEvent) : ApplyResult =
        let step acc event =
            match acc with
            | ApplyResult.Invalid _ -> acc
            | ApplyResult.Changed current
            | ApplyResult.Unchanged current ->
                match undoOnePendingEvent event current with
                | ApplyResult.Invalid (_, reason) ->
                    ApplyResult.Invalid(state, reason)
                | ApplyResult.Unchanged _ -> acc
                | ApplyResult.Changed next -> ApplyResult.Changed next
        events
        |> List.rev
        |> List.fold step (ApplyResult.Unchanged state)

    let private undoAllPending
        (sync: SyncPending)
        (state: GraphAtEvent)
        : ApplyResult =
        let events =
            sync.pending
            |> List.filter (fun ev -> ev.submissionId <> sync.submissionId)
        undoPendingEvents events state

    /// Poll/sync apply: when the old-value precondition fails, undo every
    /// pending Graph op, then apply the Server payload.
    let private applyOpForSyncAllowing
        (guardUnparsed: bool)
        (changedVersion: EventId option)
        (op: Op)
        (state: GraphAtEvent)
        (sync: SyncPending)
        : ApplyResult * string option =
        match applyOpAllowing guardUnparsed changedVersion op state with
        | ApplyResult.Invalid (s, msg) ->
            match casUserMessage msg with
            | Some userMsg ->
                match undoAllPending sync s with
                | ApplyResult.Invalid (_, undoMsg) ->
                    ApplyResult.Invalid(s, undoMsg), None
                | ApplyResult.Changed next
                | ApplyResult.Unchanged next ->
                    match applyOpAllowing guardUnparsed changedVersion op next with
                    | ApplyResult.Invalid (s', msg') ->
                        match casUserMessage msg' with
                        | Some still -> ApplyResult.Unchanged s', Some still
                        | None -> ApplyResult.Invalid (s', msg'), None
                    | other -> other, Some userMsg
            | None -> ApplyResult.Invalid (s, msg), None
        | other -> other, None

    let applyOpForSync
        (op: Op)
        (state: GraphAtEvent)
        (sync: SyncPending)
        : ApplyResult * string option =
        applyOpForSyncAllowing true (Some EventId.zero) op state sync

    let internal applyOpsForSyncAllowing
        (guardUnparsed: bool)
        (changedVersion: EventId option)
        (ops: Op list)
        (state: GraphAtEvent)
        (sync: SyncPending)
        : ApplyResult * string option =
        let step (accState, hasChanged, note) op =
            match applyOpForSyncAllowing guardUnparsed changedVersion op accState sync with
            | ApplyResult.Invalid _ as err, _ -> Error err
            | ApplyResult.Unchanged s', msg ->
                Ok (s', hasChanged, firstNote note msg)
            | ApplyResult.Changed s', msg ->
                Ok (s', true, firstNote note msg)

        let result =
            ops
            |> List.fold
                (fun acc op ->
                    match acc with
                    | Error err -> Error err
                    | Ok accState -> step accState op)
                (Ok (state, false, None))

        match result with
        | Error (ApplyResult.Invalid (_, message)) ->
            ApplyResult.Invalid (state, message), None
        | Error err -> err, None
        | Ok (s, false, note) -> ApplyResult.Unchanged s, note
        | Ok (s, true, note) -> ApplyResult.Changed s, note

    let applyOpsForSync
        (ops: Op list)
        (state: GraphAtEvent)
        (sync: SyncPending)
        : ApplyResult * string option =
        applyOpsForSyncAllowing true (Some EventId.zero) ops state sync

    /// Fill Absent Nodes from a Want answer.
    /// A held Header stays. A held child list stays, including `[]`.
    /// A child id with no Header stays on an installed edge.
    /// Absent `childMap` keys stay Unloaded.
    let installWantAnswer
        (edges: Map<NodeId, ChildNode list>)
        (nodes: Node list)
        (graph: Graph)
        : Result<Graph, string> =
        let fillAbsent key value acc =
            if Map.containsKey key acc then acc
            else Map.add key value acc
        let mergedNodes =
            nodes
            |> List.fold
                (fun acc node -> fillAbsent node.id node acc)
                graph.nodes
        let mergedChildMap =
            edges
            |> Map.fold
                (fun acc key kids -> fillAbsent key kids acc)
                graph.childMap
        Ok(Graph.fromNodes graph.root mergedNodes mergedChildMap)

    /// Header and child-id list for each requested id that has a Header.
    /// The list is ids only. A child id with no Header stays in the list.
    /// The returned nodes are those Headers.
    let wantAnswer
        (graph: Graph)
        (want: NodeId list)
        : Map<NodeId, ChildNode list> * Node list =
        let package id =
            match Map.tryFind id graph.nodes with
            | None -> None
            | Some node ->
                let kids =
                    GraphChildren.tryGet graph id
                    |> Option.defaultValue []
                Some(node, kids)
        let answers = want |> List.distinct |> List.choose package
        let edges =
            answers
            |> List.map (fun (node, kids) -> node.id, kids)
            |> Map.ofList
        let nodes = answers |> List.map fst
        edges, nodes

    let private reservedParentIds : NodeId list =
        [ GraphBuild.rootId
          GraphBuild.trashId
          GraphBuild.workspacesId
          GraphBuild.systemId ]

    let private resolveZoom (savedZoom: NodeId option) (graph: Graph) =
        match savedZoom with
        | Some id when Map.containsKey id graph.nodes -> id
        | _ -> graph.root

    let private ownerAncestorIds (graph: Graph) (nodeId: NodeId) : NodeId list =
        let rec walk acc current visited =
            if Set.contains current visited then
                acc
            else
                match Map.tryFind current graph.ownerParentByChild with
                | None -> acc
                | Some parent ->
                    walk
                        (parent :: acc)
                        parent
                        (Set.add current visited)
        List.rev (walk [] nodeId Set.empty)

    let private loadedParentIds (savedZoom: NodeId option) (graph: Graph) =
        let zoom = resolveZoom savedZoom graph
        reservedParentIds
        @ ownerAncestorIds graph zoom
        @ [ zoom ]
        |> List.distinct
        |> List.filter (fun id -> Map.containsKey id graph.nodes)

    /// Reserved parents, Zoom ancestors, and Zoom. Same package as wantAnswer.
    let visibleClosureWantAnswer
        (savedZoom: NodeId option)
        (graph: Graph)
        : Map<NodeId, ChildNode list> * Node list =
        wantAnswer graph (loadedParentIds savedZoom graph)

    /// Visible-closure Graph beside complete-Workspace `rootBootstrapGraph`.
    /// Missing or stale Zoom uses ROOT. Does not widen to a Workspace.
    let visibleClosureGraph
        (savedZoom: NodeId option)
        (graph: Graph)
        : Graph =
        let edges, nodes = visibleClosureWantAnswer savedZoom graph
        let nodeMap =
            nodes
            |> List.fold (fun acc node -> Map.add node.id node acc) Map.empty
        Graph.fromNodes graph.root nodeMap edges

    let private isNamedWorkspaceBoundary (packageRootId: NodeId) (node: Node) : bool =
        match node.kind with
        | Special Workspace when node.id <> packageRootId -> true
        | _ -> false

    /// Owner-closure of a Workspace package; stops at nested named Workspace headers.
    let private collectOwnedIds (graph: Graph) (packageRootId: NodeId) : Set<NodeId> =
        let rec loop (nodeId: NodeId) (visited: Set<NodeId>) =
            if Set.contains nodeId visited then
                visited
            else
                match Map.tryFind nodeId graph.nodes with
                | None -> visited
                | Some node ->
                    let visited' = Set.add nodeId visited
                    if isNamedWorkspaceBoundary packageRootId node then
                        visited'
                    else
                        GraphChildren.get graph nodeId
                        |> List.choose (fun c ->
                            if Node.childOwnership graph nodeId c = Ownership.Owner then
                                Some c.id
                            else
                                None)
                        |> List.fold (fun visited id -> loop id visited) visited'

        loop packageRootId Set.empty

    /// Ref targets from the owned package that lie outside that package.
    let private collectRefHeaderIds (graph: Graph) (ownedIds: Set<NodeId>) : Set<NodeId> =
        ownedIds
        |> Set.toList
        |> List.collect (fun id ->
            match Map.tryFind id graph.nodes with
            | None -> []
            | Some _ ->
                GraphChildren.get graph id
                |> List.choose (fun c ->
                    if
                        Node.childOwnership graph id c = Ownership.Ref
                        && not (Set.contains c.id ownedIds)
                    then
                        Some c.id
                    else
                        None))
        |> Set.ofList

    /// Projected Nodes and Loaded child lists for one Workspace package root.
    let private projectWorkspaceSlice
        (graph: Graph)
        (packageRootId: NodeId)
        : Map<NodeId, Node> * Map<NodeId, ChildNode list> =
        let ownedIds = collectOwnedIds graph packageRootId
        let refHeaderIds = collectRefHeaderIds graph ownedIds
        let residentIds = Set.union ownedIds refHeaderIds

        let projectNode (nodeId: NodeId) =
            match Map.tryFind nodeId graph.nodes with
            | None -> None
            | Some node ->
                let headerOnly =
                    Set.contains nodeId refHeaderIds
                    || isNamedWorkspaceBoundary packageRootId node

                if headerOnly then
                    Some(node, None)
                else
                    let children =
                        GraphChildren.get graph nodeId
                        |> List.filter (fun c -> Set.contains c.id residentIds)
                    Some(node, Some children)

        residentIds
        |> Set.toList
        |> List.fold
            (fun (nodes, childMap) id ->
                match projectNode id with
                | None -> nodes, childMap
                | Some (node, None) -> Map.add id node nodes, childMap
                | Some (node, Some kids) ->
                    Map.add id node nodes, Map.add id kids childMap)
            (Map.empty, Map.empty)

    [<RequireQualifiedAccess>]
    type LoadRefuse =
        | MultiWorkspace

    let private distinctOwningWorkspaces
        (graph: Graph)
        (targetIds: NodeId list)
        : NodeId list =
        targetIds
        |> List.choose (fun id ->
            if Map.containsKey id graph.nodes then
                GraphQuery.enclosingWorkspace graph id
            else
                None)
        |> List.distinct

    /// True when selected targets resolve to more than one owning Workspace.
    let selectionSpansMultipleWorkspaces
        (graph: Graph)
        (targetIds: NodeId list)
        : bool =
        distinctOwningWorkspaces graph targetIds
        |> List.length > 1

    let wantAnswerForTargets
        (graph: Graph)
        (targets: LoadTarget list)
        : Result<Map<NodeId, ChildNode list> * Node list, LoadRefuse> =
        let targetIds = targets |> List.map (fun target -> target.targetId)
        if selectionSpansMultipleWorkspaces graph targetIds then
            Error LoadRefuse.MultiWorkspace
        else
            wantAnswer graph targetIds
            |> Ok

    /// Capture LoadResponse fields at one EventId.
    let captureLoadResponse
        (eventId: EventId)
        (buildEpochSec: int)
        (pageBuildEpochSec: int)
        (isReady: bool)
        (events: Ev list)
        (graph: Graph)
        (targets: LoadTarget list)
        : Result<LoadResponse, LoadRefuse> =
        match wantAnswerForTargets graph targets with
        | Error refuse -> Error refuse
        | Ok (childMap, nodes) ->
            Ok
                { eventId = eventId
                  buildEpochSec = buildEpochSec
                  pageBuildEpochSec = pageBuildEpochSec
                  apiVersion = ApiVersion.current
                  isReady = isReady
                  events = events
                  nodes = nodes
                  childMap = childMap }

    /// Scoped resident graph for fresh-session bootstrap: complete ROOT Workspace,
    /// nested named Workspace headers Unloaded, reachable Ref headers without children.
    let rootBootstrapGraph (graph: Graph) : Graph =
        let nodes, childMap = projectWorkspaceSlice graph graph.root
        Graph.fromNodes graph.root nodes childMap

    let private outsideRootWorkspace (graph: Graph) (nodeId: NodeId) : bool =
        Map.containsKey nodeId graph.nodes
        && match GraphQuery.enclosingWorkspace graph nodeId with
           | Some wsId when wsId <> graph.root -> true
           | _ -> false

    /// Node id for `/state?zoom=` widen only (not UI zoom restore).
    /// Prefer zoomRoot when it already lies outside ROOT; otherwise use focus
    /// when the focused node identifies a named Workspace (Load without Zoom).
    let sessionBootstrapTarget
        (graph: Graph)
        (zoomRoot: NodeId)
        (focusId: NodeId option)
        : NodeId =
        if outsideRootWorkspace graph zoomRoot then
            zoomRoot
        else
            match focusId with
            | Some fid when outsideRootWorkspace graph fid -> fid
            | _ -> zoomRoot

    /// Persist zoom restore and bootstrap widen as separate ids.
    let sessionTargets
        (graph: Graph)
        (zoomRoot: NodeId)
        (focusId: NodeId option)
        : NodeId * NodeId =
        zoomRoot, sessionBootstrapTarget graph zoomRoot focusId

    /// Extra named Workspace to include when saved zoom lies outside ROOT.
    let private extraZoomWorkspace (graph: Graph) (savedZoom: NodeId option) : NodeId option =
        savedZoom
        |> Option.bind (fun zoomId ->
            if not (outsideRootWorkspace graph zoomId) then
                None
            else
                GraphQuery.enclosingWorkspace graph zoomId)

    /// Merge package nodes into an existing bootstrap graph (Loaded wins over Unloaded headers).
    let private mergePackageNodes
        (baseGraph: Graph)
        (extraNodes: Map<NodeId, Node>)
        (extraChildMap: Map<NodeId, ChildNode list>)
        : Graph =
        let mergedNodes, mergedChildMap =
            extraNodes
            |> Map.fold
                (fun (nodes, childMap) id node ->
                    let existingLoaded = Map.containsKey id childMap
                    let extraLoaded = Map.containsKey id extraChildMap
                    if existingLoaded && not extraLoaded then
                        nodes, childMap
                    else
                        let childMap' =
                            match Map.tryFind id extraChildMap with
                            | Some kids -> Map.add id kids childMap
                            | None -> Map.remove id childMap
                        Map.add id node nodes, childMap')
                (baseGraph.nodes, baseGraph.childMap)
        Graph.fromNodes baseGraph.root mergedNodes mergedChildMap

    let bootstrapGraph
        (scope: BootstrapScope)
        (savedZoom: NodeId option)
        (graph: Graph)
        : Graph =
        match scope with
        | BootstrapScope.FullGraph -> graph
        | BootstrapScope.RootClosure ->
            let rootScoped = rootBootstrapGraph graph
            match extraZoomWorkspace graph savedZoom with
            | None -> rootScoped
            | Some wsId ->
                let extraNodes, extraChildMap = projectWorkspaceSlice graph wsId
                mergePackageNodes rootScoped extraNodes extraChildMap
