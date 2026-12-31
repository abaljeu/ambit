namespace Gambol.Shared

open System

/// Auto-want for one Poll. No durable state. Empty list is allowed.
/// Walk order: visible Included Nodes, transitive zoomRoot owners up to ROOT,
/// then four breadth-first child levels below Included (including under folded
/// members). Each Poll Want keeps at most 100 Absent ids in that order.
/// A held Header, including a Parsed leaf, stays off the list.
[<RequireQualifiedAccess>]
module Want =

    let private emptyId = NodeId Guid.Empty

    let private headerIsAbsent (graph: Graph) (id: NodeId) : bool =
        not (Map.containsKey id graph.nodes)

    let private ownerParentOf (graph: Graph) (id: NodeId) : NodeId option =
        match Map.tryFind id graph.ownerParentByChild with
        | Some parentId -> Some parentId
        | None ->
            Map.tryFind id graph.nodes
            |> Option.bind (fun node ->
                if node.owner = id then None else Some node.owner)

    let private ownerChainIds (graph: Graph) (zoomRoot: NodeId) : NodeId list =
        let rec loop current visited acc =
            if current = graph.root || current = emptyId then
                List.rev acc
            else
                match ownerParentOf graph current with
                | None -> List.rev acc
                | Some parentId
                    when parentId = graph.root
                         || parentId = emptyId
                         || Set.contains parentId visited ->
                    List.rev acc
                | Some parentId ->
                    let nextAcc = parentId :: acc
                    if Map.containsKey parentId graph.nodes then
                        loop parentId (Set.add parentId visited) nextAcc
                    else
                        List.rev nextAcc
        loop zoomRoot (Set.singleton zoomRoot) []

    let private walkIds
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomRoot: NodeId)
        : NodeId list =
        let included =
            IncludedDescendantIds.throughChildrenOfExpandedNodes
                graph
                siteMap
                zoomRoot
            |> List.distinct
        let includedSet = Set.ofList included
        let owners =
            ownerChainIds graph zoomRoot
            |> List.filter (fun id -> not (Set.contains id includedSet))
        let seen =
            owners |> List.fold (fun acc id -> Set.add id acc) includedSet
        let levels =
            IncludedDescendantIds.breadthFirstChildLevels
                4
                graph
                seen
                included
        included @ owners @ levels

    /// Ids on the Want walk whose Header is absent and not in `excluded`.
    /// Capped at 100 ids in walk order.
    let composeExcluding
        (excluded: Set<NodeId>)
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomRoot: NodeId)
        : NodeId list =
        walkIds graph siteMap zoomRoot
        |> List.filter (fun id ->
            headerIsAbsent graph id && not (Set.contains id excluded))
        |> List.truncate 100

    /// Ids on the Want walk whose Header is absent. Capped at 100 ids.
    let compose
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomRoot: NodeId)
        : NodeId list =
        composeExcluding Set.empty graph siteMap zoomRoot
