namespace Gambol.Shared

[<RequireQualifiedAccess>]
module DocumentOpImpact =

    let private ownedChildIds (graph: Graph) (parentId: NodeId) children =
        children
        |> List.choose (fun child ->
            if Node.childOwnership graph parentId child = Ownership.Owner then
                Some child.id
            else
                None)

    let private introducedChildren
        (oldChildren: ChildNode list)
        (newChildren: ChildNode list)
        =
        GraphQuery.excludeExistingChildren oldChildren newChildren

    let private removedChildren
        (oldChildren: ChildNode list)
        (newChildren: ChildNode list)
        =
        GraphQuery.excludeExistingChildren newChildren oldChildren

    let private childListDelta (oldChildren: ChildNode list) (newChildren: ChildNode list) =
        (removedChildren oldChildren newChildren)
        @ (introducedChildren oldChildren newChildren)

    /// Node id an op names, when the op names one.
    let opAnchor (op: Op) : NodeId option =
        match op with
        | Op.NewNode(id, _)
        | Op.SetText(id, _, _)
        | Op.SetClasses(id, _, _)
        | Op.NewSpecialNode(id, _, _)
        | Op.SetName(id, _, _)
        | Op.Replace(id, _, _) -> Some id
        | Op.SetUpdateTime _ -> None

    let private ownerOf (graph: Graph) (op: Op) : NodeId option =
        opAnchor op
        |> Option.bind (
            GraphQuery.enclosing graph Node.carriesStateAxes)

    /// Owning special nodes for these ops, nearest axis carrier first.
    let owningSpecials (graph: Graph) (ops: Op list) : NodeId list =
        ops
        |> List.choose (ownerOf graph)
        |> List.distinct

    let private touchedNodeIds (graph: Graph) op =
        match op with
        | Op.NewNode(nodeId, _)
        | Op.SetText(nodeId, _, _)
        | Op.SetClasses(nodeId, _, _)
        | Op.NewSpecialNode(nodeId, _, _)
        | Op.SetName(nodeId, _, _) -> [ nodeId ]
        | Op.Replace(parentId, oldChildren, newChildren) ->
            parentId
            :: (childListDelta oldChildren newChildren
                |> ownedChildIds graph parentId)
        | Op.SetUpdateTime _ -> []

    /// Current writable document roots dirtied by accepted operations and path moves.
    let documentRootsAffectedByOps
        (preGraph: Graph)
        (postGraph: Graph)
        (ops: Op list)
        (pathMoveNodeIds: NodeId list)
        : Set<NodeId> =
        let touchedIds = ops |> List.collect (touchedNodeIds preGraph)
        DocumentPartition.documentRootsAffectedByNodeIds
            preGraph
            postGraph
            touchedIds
            pathMoveNodeIds
