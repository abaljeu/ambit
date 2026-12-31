namespace Gambol.Shared

/// Included descendant id list — Zoom-rooted Included context, honoring Fold.
/// Client produces Command graphIds with this walk. Server does not Zoom-expand.
[<RequireQualifiedAccess>]
module IncludedDescendantIds =

    let private startSite (siteMap: SiteMap) (startId: NodeId) : SiteId option =
        match Map.tryFind siteMap.rootId siteMap.entries with
        | Some root when root.nodeId = startId -> Some siteMap.rootId
        | _ ->
            siteMap.entries
            |> Map.tryPick (fun sid e ->
                if e.nodeId = startId then Some sid else None)

    /// Flat NodeId list starting at Zoom root. Recurse unfolded child lists;
    /// stop at folded children; do not filter ownership; ids only.
    let throughChildrenOfExpandedNodes
        (graph: Graph)
        (siteMap: SiteMap)
        (startId: NodeId)
        : NodeId list =
        let rec walk (acc: NodeId list) (nodeId: NodeId) (siteId: SiteId) =
            let acc = nodeId :: acc
            match Map.tryFind siteId siteMap.entries with
            | Some entry when entry.expanded ->
                let rec addChildren
                    (acc: NodeId list)
                    (children: ChildNode list)
                    (siteIds: SiteId list)
                    =
                    match children, siteIds with
                    | [], _ -> acc
                    | child :: rest, sid :: sids ->
                        addChildren (walk acc child.id sid) rest sids
                    | child :: rest, [] ->
                        addChildren (child.id :: acc) rest []
                addChildren acc (GraphChildren.get graph nodeId) entry.children
            | _ -> acc
        match startSite siteMap startId with
        | None -> [ startId ]
        | Some sid -> List.rev (walk [] startId sid)

    let private directChildrenNotIn
        (graph: Graph)
        (seen: Set<NodeId>)
        (parents: NodeId list)
        : NodeId list * Set<NodeId> =
        let extrasRev, seen' =
            parents
            |> List.fold
                (fun (acc, seenAcc) parentId ->
                    match GraphChildren.tryGet graph parentId with
                    | None -> acc, seenAcc
                    | Some children ->
                        children
                        |> List.fold
                            (fun (childAcc, childSeen) child ->
                                if Set.contains child.id childSeen then
                                    childAcc, childSeen
                                else
                                    child.id :: childAcc,
                                    Set.add child.id childSeen)
                            (acc, seenAcc))
                ([], seen)
        List.rev extrasRev, seen'

    /// `found` in order, then each node's direct children that are not
    /// already listed. One rank. An absent childMap adds no children.
    let plusChildrenOfEach (graph: Graph) (found: NodeId list) : NodeId list =
        let extras, _ = directChildrenNotIn graph (Set.ofList found) found
        found @ extras

    /// Up to `levels` breadth-first child ranks below `seed` (excluding `seed`),
    /// skipping ids already in `seen`. Each parent is visited at most once.
    let breadthFirstChildLevels
        (levels: int)
        (graph: Graph)
        (seen: Set<NodeId>)
        (seed: NodeId list)
        : NodeId list =
        let rec loop remaining frontier seenAcc levelsRev =
            if remaining <= 0 || List.isEmpty frontier then
                levelsRev |> List.rev |> List.concat
            else
                let next, seen' = directChildrenNotIn graph seenAcc frontier
                loop (remaining - 1) next seen' (next :: levelsRev)
        loop levels seed seen []
