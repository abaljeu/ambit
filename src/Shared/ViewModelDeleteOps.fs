namespace Gambol.Shared

module ViewModelDeleteOps =

    open ViewModel

    /// Classification for how a particular occurrence of a node should be deleted.
    type DeleteAction =
        | MoveToTrash
        | HardDeleteSubtreeInTrash
        | LocalDeleteWithPromotion
        | LocalDeleteRefOnly

    /// A single classified delete decision for an occurrence within a selection.
    type ClassifiedDelete =
        { parentId: NodeId
          index: int
          child: ChildNode
          otherOccurrences: (NodeId * int * ChildNode) list
          action: DeleteAction }

    /// Owned system folders and Workspace Nodes are not deleted. A Ref to them is.
    let private isBlockedOwnedDelete
        (graph: Graph)
        (parentId: NodeId)
        (child: ChildNode)
        =
        let isProtectedTarget =
            Graph.isSystemFolderNode child.id
            || match Map.tryFind child.id graph.nodes with
               | Some { kind = Special Workspace } -> true
               | _ -> false
        isProtectedTarget
        && Node.childOwnership graph parentId child = Ownership.Owner

    /// Classify each child in the selected span under the same parent into a delete action.
    let classifyDeleteForSelection
        (graph: Graph)
        (range: SiteNodeRange)
        : ClassifiedDelete list
        =
        let parentId = range.parent.nodeId
        let selectedChildren =
            GraphChildren.get graph parentId
            |> List.mapi (fun i child -> i, child)
            |> List.filter (fun (i, _) -> i >= range.start && i < range.endd)

        if selectedChildren |> List.exists (fun (_, c) ->
            isBlockedOwnedDelete graph parentId c) then []
        else

        selectedChildren
        |> List.map (fun (index, child) ->
            let nodeId = child.id
            let ownerOcc = getOwnerOccurrence graph nodeId
            let isOwnerHere =
                let (ownerParentId, ownerIndex, _) = ownerOcc
                ownerParentId = parentId && ownerIndex = index
            let ownerUnderTrash = isOwnerUnderTrash graph nodeId
            let others =
                occurrencesOutsideSelection graph range nodeId
                |> List.filter (fun (pid, _, _) -> pid <> nodeId)

            let action =
                match
                    Node.childOwnership graph parentId child,
                    isOwnerHere,
                    ownerUnderTrash,
                    others
                with
                | Ownership.Ref, _, _, _ ->
                    DeleteAction.LocalDeleteRefOnly
                | Ownership.Owner, false, _, _ ->
                    // Non-owner occurrence inside span (should not happen); treat as ref-only.
                    DeleteAction.LocalDeleteRefOnly
                | Ownership.Owner, true, true, [] ->
                    // Unique owner is under TRASH, no refs outside → hard delete subtree.
                    DeleteAction.HardDeleteSubtreeInTrash
                | Ownership.Owner, true, true, _::_ ->
                    // Owner under TRASH, refs elsewhere → local ref-only removal.
                    DeleteAction.LocalDeleteRefOnly
                | Ownership.Owner, true, false, [] ->
                    // Last non-TRASH owner → move subtree to TRASH.
                    DeleteAction.MoveToTrash
                | Ownership.Owner, true, false, _::_ ->
                    // Owner with other occurrences outside → promote a ref first.
                    DeleteAction.LocalDeleteWithPromotion

            { parentId = parentId
              index = index
              child = child
              otherOccurrences = others
              action = action })

    /// Plan hard-delete for an entire subtree whose owner is under TRASH and has no refs outside.
    /// Returns, for each parent, the sorted list of child indices to remove.
    let hardDeleteSubtreePlan (graph: Graph) (rootNodeId: NodeId) : Map<NodeId, int list> =
        let rec collectSubtree (pending: NodeId list) (visited: Set<NodeId>) : Set<NodeId> =
            match pending with
            | [] -> visited
            | nid :: rest ->
                if Set.contains nid visited then
                    collectSubtree rest visited
                else
                    let children =
                        graph.nodes
                        |> Map.tryFind nid
                        |> Option.map (fun _ ->
                            GraphChildren.get graph nid
                            |> List.map (fun c -> c.id))
                        |> Option.defaultValue []
                    collectSubtree (children @ rest) (Set.add nid visited)

        let subtreeNodes = collectSubtree [ rootNodeId ] Set.empty

        let parentToIndices =
            subtreeNodes
            |> Seq.collect (fun nid ->
                getAllOccurrences graph nid
                |> Seq.map (fun (parentId, index, _) -> parentId, index))
            |> Seq.fold
                (fun acc (parentId, index) ->
                    let existing = acc |> Map.tryFind parentId |> Option.defaultValue []
                    acc |> Map.add parentId (index :: existing))
                Map.empty

        parentToIndices
        |> Map.map (fun _ indices ->
            indices
            |> List.distinct
            |> List.sort)

    // -----------------------------------------------------------------------
    // Op planning
    // -----------------------------------------------------------------------

    /// Build promote ops: one single-item Replace per LocalDeleteWithPromotion item.
    /// Promote ops must run before the span remove (they target outside the selection slice).
    let private buildPromoteOps
        (graph: Graph)
        (classified: ClassifiedDelete list)
        : Op list
        =
        classified
        |> List.choose (fun item ->
            match item.action with
            | LocalDeleteWithPromotion ->
                item.otherOccurrences
                |> List.tryFind (fun (promoParentId, _, c) ->
                    promoParentId <> item.child.id
                    && Node.childOwnership graph promoParentId c = Ownership.Ref)
                |> Option.map (fun (promoParentId, promoIdx, oldChild) ->
                    let newChild = { oldChild with ref = Ownership.Owner }
                    let oldChildren = GraphChildren.get graph promoParentId
                    ChildListWire.updateChildAt promoParentId oldChildren promoIdx newChild)
            | _ -> None)

    /// Owned Nodes under TRASH whose Filename matches this lowercase name.
    let trashNodesWithName (graph: Graph) (nameLower: string) : NodeId list =
        let scoped =
            GraphQuery.ownedArtifactsInUniquenessScope graph Graph.trashId None
        let direct =
            GraphChildren.get graph Graph.trashId
            |> List.choose (fun child ->
                if Node.childOwnership graph Graph.trashId child <> Ownership.Owner then
                    None
                else
                    Some child.id)
        scoped @ direct
        |> List.distinct
        |> List.filter (fun id ->
            match Map.tryFind id graph.nodes with
            | Some node ->
                match node.name with
                | Filename.Ok name -> name.ToLowerInvariant() = nameLower
                | _ -> false
            | _ -> false)

    /// First Owned Node under TRASH whose Filename matches this lowercase name.
    let trashNodeWithName (graph: Graph) (nameLower: string) : NodeId option =
        trashNodesWithName graph nameLower |> List.tryHead

    /// Rename one MoveToTrash node when TRASH already uses its name.
    let private buildTrashRenameOps
        (graph: Graph)
        (nodeId: NodeId)
        (baseName: string)
        (reserved: Set<string>)
        : Op option * Set<string> =
        let newName =
            GraphQuery.unusedOwnedName graph Graph.trashId baseName reserved
        let reserved' = Set.add (newName.ToLowerInvariant()) reserved
        if newName = baseName then
            None, reserved'
        else
            Some (Op.SetName(nodeId, baseName, newName)), reserved'

    let private claimDirectNodeName
        (graph: Graph)
        (nodeId: NodeId)
        (node: Node)
        (reserved: Set<string>)
        : Op option * Set<string> * NodeId list =
        match Filename.tryValue node.name with
        | None -> None, reserved, []
        | Some baseName ->
            let lower = baseName.ToLowerInvariant()
            let occupants =
                if Set.contains lower reserved then
                    []
                else
                    trashNodesWithName graph lower
                    |> List.filter ((<>) nodeId)
            if not occupants.IsEmpty then
                None, Set.add lower reserved, occupants
            else
                let op, reserved' =
                    buildTrashRenameOps graph nodeId baseName reserved
                op, reserved', []

    let private claimDescendantArtifacts
        (graph: Graph)
        (nodeId: NodeId)
        (node: Node)
        (reserved: Set<string>)
        : Set<string> * NodeId list =
        match node.kind with
        | Normal | Special Workspaces ->
            GraphQuery.introducedOwnedArtifacts
                graph
                Graph.trashId
                [ ChildNode.owner nodeId ]
            |> List.fold
                (fun (res, rels) (artId, lower) ->
                    if Set.contains lower res then
                        res, rels
                    else
                        let occs =
                            trashNodesWithName graph lower
                            |> List.filter ((<>) artId)
                        Set.add lower res, (List.rev occs @ rels))
                (reserved, [])
            |> fun (res, rels) -> res, List.rev rels
        | _ -> reserved, []

    /// A named Node or Normal-owned artifact taken under TRASH keeps its name.
    /// Older TRASH twins of those names are released.
    /// A later Node in the same plan that claims the released name still uses the rename.
    let private claimTrashNodeName
        (graph: Graph)
        (item: ClassifiedDelete)
        (reserved: Set<string>)
        : Op option * Set<string> * NodeId list =
        match Map.tryFind item.child.id graph.nodes with
        | None -> None, reserved, []
        | Some node ->
            let op, reserved1, directReleases =
                claimDirectNodeName graph item.child.id node reserved
            let reserved2, nestedReleases =
                claimDescendantArtifacts graph item.child.id node reserved1
            op, reserved2, (directReleases @ nestedReleases |> List.distinct)

    let private buildTrashNamePlan
        (graph: Graph)
        (classified: ClassifiedDelete list)
        : Op list * NodeId list =
        let renames, _, releaseIds =
            classified
            |> List.fold
                (fun (ops, reserved, releases) item ->
                    match item.action with
                    | MoveToTrash ->
                        let op, reserved', release =
                            claimTrashNodeName graph item reserved
                        let ops' =
                            match op with
                            | Some rename -> rename :: ops
                            | None -> ops
                        ops', reserved', (List.rev release @ releases)
                    | _ -> ops, reserved, releases)
                ([], Set.empty, [])
        List.rev renames, (List.rev releaseIds |> List.distinct)

    /// A Replace inside an Unparsed or PullingFile document is refused by apply.
    let private releaseReplaceAllowed (graph: Graph) (parentId: NodeId) =
        match Map.tryFind parentId graph.nodes with
        | None -> false
        | Some node ->
            not (DocumentPartition.isDocumentRootNode graph parentId)
            || (Node.documentStateEnum node <> Unparsed
                && Node.documentStateEnum node <> PullingFile)

    /// Child-list removals for these TRASH subtrees. The TRASH list stays for the caller.
    let trashSubtreeRelease (graph: Graph) (rootIds: NodeId list) : Op list * Set<NodeId> =
        let indexed =
            rootIds
            |> List.collect (fun id ->
                hardDeleteSubtreePlan graph id |> Map.toList)
            |> List.groupBy fst
            |> List.map (fun (parentId, pairs) ->
                parentId,
                pairs |> List.collect snd |> List.distinct |> List.sort)
        let ops =
            indexed
            |> List.choose (fun (parentId, indices) ->
                if parentId = Graph.trashId
                   || not (releaseReplaceAllowed graph parentId) then
                    None
                else
                    let children = GraphChildren.get graph parentId
                    Some (
                        ChildListWire.removeIndices
                            parentId
                            children
                            (Set.ofList indices)))
        let dropIds =
            match List.tryFind (fun (pid, _) -> pid = Graph.trashId) indexed with
            | None -> Set.empty
            | Some (_, indices) ->
                let indexSet = Set.ofList indices
                GraphChildren.get graph Graph.trashId
                |> List.mapi (fun i child -> i, child.id)
                |> List.choose (fun (i, id) ->
                    if Set.contains i indexSet then Some id else None)
                |> Set.ofList
        ops, dropIds

    /// Subtree removals for a released TRASH Node. The TRASH child itself is separate
    /// so the append's old span is the list after that removal.
    let private subtreeReleaseOps (graph: Graph) (releaseIds: NodeId list) : Op list =
        let ops, _ = trashSubtreeRelease graph releaseIds
        ops

    let private trashListAfterRelease
        (graph: Graph)
        (releaseIds: NodeId list)
        : Op list * ChildNode list =
        let oldChildren = GraphChildren.get graph Graph.trashId
        let releaseSet = Set.ofList releaseIds
        let indices =
            oldChildren
            |> List.indexed
            |> List.choose (fun (index, child) ->
                if
                    Set.contains child.id releaseSet
                    && Node.childOwnership graph Graph.trashId child = Ownership.Owner
                then
                    Some index
                else
                    None)
            |> Set.ofList
        let remaining = ChildListWire.excludingIndices oldChildren indices
        if Set.isEmpty indices then
            [], oldChildren
        else
            [ ChildListWire.removeIndices Graph.trashId oldChildren indices ],
            remaining

    /// Build TRASH append op for all MoveToTrash items (one op, appended at end).
    let private buildTrashOp
        (oldChildren: ChildNode list)
        (classified: ClassifiedDelete list)
        : Op list =
        let newOwners =
            classified
            |> List.choose (fun item ->
                match item.action with
                | MoveToTrash -> Some (ChildNode.owner item.child.id)
                | _ -> None)
        match newOwners with
        | [] -> []
        | owners ->
            [ ChildListWire.append Graph.trashId oldChildren owners ]

    /// Renames, then permanent delete of the previous TRASH Node, then the append.
    let private trashPhaseOps (graph: Graph) (classified: ClassifiedDelete list) : Op list =
        let renames, releaseIds = buildTrashNamePlan graph classified
        let subtree = subtreeReleaseOps graph releaseIds
        let removal, remaining = trashListAfterRelease graph releaseIds
        renames @ subtree @ removal @ (buildTrashOp remaining classified)

    /// Build hard-delete ops for HardDeleteSubtreeInTrash items.
    /// selectionParentId is excluded from the plan because spanRemove already removes those entries.
    let private buildHardDeleteOps
        (graph: Graph)
        (selectionParentId: NodeId)
        (classified: ClassifiedDelete list)
        : Op list
        =
        classified
        |> List.choose (fun item ->
            match item.action with
            | HardDeleteSubtreeInTrash -> Some item.child.id
            | _ -> None)
        |> List.distinct
        |> List.collect (fun rootId ->
            hardDeleteSubtreePlan graph rootId
            |> Map.toList
            |> List.filter (fun (pid, _) -> pid <> selectionParentId)
            |> List.map (fun (pid, indices) ->
                let children = GraphChildren.get graph pid
                ChildListWire.removeIndices pid children (Set.ofList indices)))

    /// Build the complete ordered op list for a classified delete gesture.
    /// Precondition: classified is non-empty (caller checks classifyDeleteForSelection <> []).
    /// Op ordering: promote → span remove → trash renames → TRASH append → hard-delete.
    let planDeleteOps
        (graph: Graph)
        (range: SiteNodeRange)
        (classified: ClassifiedDelete list)
        : Op list
        =
        let parentId = range.parent.nodeId
        let parentChildren = GraphChildren.get graph parentId
        let promoteOps = buildPromoteOps graph classified
        let spanRemove =
            ChildListWire.removeRange
                parentId
                parentChildren
                range.start
                (range.endd - range.start)
        let hardDeleteOps = buildHardDeleteOps graph parentId classified
        promoteOps @ [ spanRemove ] @ trashPhaseOps graph classified @ hardDeleteOps

    let private occurrencesOutsideIndices
        (graph: Graph)
        (parentId: NodeId)
        (indices: Set<int>)
        (nodeId: NodeId)
        =
        getAllOccurrences graph nodeId
        |> List.filter (fun (pid, index, _) ->
            if pid <> parentId then true
            else not (Set.contains index indices))

    /// Classify Delete actions for specific child indices under one parent.
    let private classifyDeleteAtIndices
        (graph: Graph)
        (parentId: NodeId)
        (indices: int list)
        : ClassifiedDelete list
        =
        let selected =
            indices
            |> List.choose (fun index ->
                GraphChildren.get graph parentId
                |> List.tryItem index
                |> Option.map (fun child -> index, child))

        if selected |> List.exists (fun (_, c) ->
            isBlockedOwnedDelete graph parentId c) then
            []
        else
            let indexSet = Set.ofList indices

            selected
            |> List.map (fun (index, child) ->
                let nodeId = child.id
                let ownerParentId, ownerIndex, _ = getOwnerOccurrence graph nodeId
                let isOwnerHere =
                    ownerParentId = parentId && ownerIndex = index
                let ownerUnderTrash = isOwnerUnderTrash graph nodeId
                let others =
                    occurrencesOutsideIndices graph parentId indexSet nodeId
                    |> List.filter (fun (pid, _, _) -> pid <> nodeId)

                let action =
                    match
                        Node.childOwnership graph parentId child,
                        isOwnerHere,
                        ownerUnderTrash,
                        others
                    with
                    | Ownership.Ref, _, _, _ ->
                        DeleteAction.LocalDeleteRefOnly
                    | Ownership.Owner, false, _, _ ->
                        DeleteAction.LocalDeleteRefOnly
                    | Ownership.Owner, true, true, [] ->
                        DeleteAction.HardDeleteSubtreeInTrash
                    | Ownership.Owner, true, true, _ :: _ ->
                        DeleteAction.LocalDeleteRefOnly
                    | Ownership.Owner, true, false, [] ->
                        DeleteAction.MoveToTrash
                    | Ownership.Owner, true, false, _ :: _ ->
                        DeleteAction.LocalDeleteWithPromotion

                { parentId = parentId
                  index = index
                  child = child
                  otherOccurrences = others
                  action = action })

    let private buildHardDeleteOpsExcluding
        (graph: Graph)
        (excludedParents: Set<NodeId>)
        (classified: ClassifiedDelete list)
        : Op list
        =
        classified
        |> List.choose (fun item ->
            match item.action with
            | HardDeleteSubtreeInTrash -> Some item.child.id
            | _ -> None)
        |> List.distinct
        |> List.collect (fun rootId ->
            hardDeleteSubtreePlan graph rootId
            |> Map.toList
            |> List.filter (fun (pid, _) -> not (Set.contains pid excludedParents))
            |> List.map (fun (pid, indices) ->
                let children = GraphChildren.get graph pid
                ChildListWire.removeIndices pid children (Set.ofList indices)))

    let private planFromClassified
        (graph: Graph)
        (classified: ClassifiedDelete list)
        : Op list
        =
        match classified with
        | [] -> []
        | _ ->
            let promoteOps = buildPromoteOps graph classified
            let removeOps =
                classified
                |> List.groupBy (fun item -> item.parentId)
                |> List.map (fun (parentId, items) ->
                    let children = GraphChildren.get graph parentId
                    let indicesToRemove =
                        items |> List.map (fun item -> item.index) |> Set.ofList
                    ChildListWire.removeIndices parentId children indicesToRemove)
            let excluded =
                classified |> List.map (fun c -> c.parentId) |> Set.ofList
            let hardDeleteOps =
                buildHardDeleteOpsExcluding graph excluded classified
            promoteOps @ removeOps @ trashPhaseOps graph classified @ hardDeleteOps

    /// Delete-command disposal for owned children dropped under each parent
    /// (warm parse unmatched Owner rows). One shared TRASH append.
    let planDeleteDroppedOwnedMany
        (graph: Graph)
        (dropByParent: Map<NodeId, Set<NodeId>>)
        : Op list
        =
        let classified =
            dropByParent
            |> Map.toList
            |> List.collect (fun (parentId, dropIds) ->
                if Set.isEmpty dropIds then
                    []
                else
                    match Map.tryFind parentId graph.nodes with
                    | None -> []
                    | Some _ ->
                        let indices =
                            GraphChildren.get graph parentId
                            |> List.mapi (fun i c -> i, c)
                            |> List.choose (fun (i, c) ->
                                if
                                    Node.childOwnership graph parentId c
                                       = Ownership.Owner
                                    && Set.contains c.id dropIds
                                then
                                    Some i
                                else
                                    None)

                        if indices.IsEmpty then
                            []
                        else
                            classifyDeleteAtIndices graph parentId indices)

        planFromClassified graph classified

    /// Classify a child span from the graph Node. No SiteMap or SiteEntry required.
    let classifyDeleteForChildSpan
        (graph: Graph)
        (parentId: NodeId)
        (start: int)
        (endd: int)
        : ClassifiedDelete list
        =
        match Map.tryFind parentId graph.nodes with
        | None -> []
        | Some _ ->
            let lo = max 0 start
            let hi = min (GraphChildren.get graph parentId).Length endd
            if hi <= lo then
                []
            else
                classifyDeleteAtIndices graph parentId [ lo .. hi - 1 ]

    /// Plan Delete ops for a classified child span. No SiteEntry required.
    let planDeleteChildSpan
        (graph: Graph)
        (classified: ClassifiedDelete list)
        : Op list
        =
        planFromClassified graph classified
