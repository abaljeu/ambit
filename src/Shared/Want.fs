namespace Gambol.Shared

/// Auto-want for one Poll. No durable state. Empty list is allowed.
/// Absent ids on the Included walk, then three ranks of children,
/// including children of folded members. No reserved or Zoom tier.
/// Each Poll Want keeps at most 100 ids in that walk order.
/// When the Server is ready, a Parsed Header Loaded with no Children
/// follows the Absent ids.
[<RequireQualifiedAccess>]
module Want =

    let private headerIsAbsent (graph: Graph) (id: NodeId) : bool =
        match Map.tryFind id graph.nodes with
        | None -> true
        | Some _ -> false

    /// Present Header that is Parsed or PullingFile and Loaded with [].
    let private parsedWithoutChildren (graph: Graph) (id: NodeId) : bool =
        match Map.tryFind id graph.nodes with
        | None -> false
        | Some node -> Node.isParsedWithoutChildren graph node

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
        IncludedDescendantIds.plusChildrenOfEach graph included
        |> IncludedDescendantIds.plusChildrenOfEach graph
        |> IncludedDescendantIds.plusChildrenOfEach graph

    /// Ids on that walk whose Header is absent. Fold stops the Included
    /// walk. The three child ranks still run. The list keeps at most 100.
    let compose
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomRoot: NodeId)
        : NodeId list =
        walkIds graph siteMap zoomRoot
        |> List.filter (headerIsAbsent graph)
        |> List.truncate 100

    /// Absent ids, then Parsed Headers Loaded with no Children, in walk
    /// order. At most 100.
    let composeWhenServerReady
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomRoot: NodeId)
        : NodeId list =
        let ids = walkIds graph siteMap zoomRoot
        let absent = List.filter (headerIsAbsent graph) ids
        let parsedEmpty = List.filter (parsedWithoutChildren graph) ids
        absent @ parsedEmpty |> List.truncate 100
