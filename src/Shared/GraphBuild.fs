namespace Gambol.Shared

open System

/// Graph construction: canonical ids, ensure*, fromNodes, create.
module GraphBuild =

    /// Canonical document root; stable across snapshot load and replay (not stored in outline).
    let rootId: NodeId = NodeId Guid.Empty

    /// Canonical trash node id; stable across snapshot load and replay.
    let trashId: NodeId = NodeId(Guid.Parse "00000000-0000-0000-0000-000000000001")

    /// Canonical workspaces node id; stable across snapshot load and replay.
    let workspacesId: NodeId = NodeId(Guid.Parse "00000000-0000-0000-0000-000000000002")

    /// Canonical system node id; stable across snapshot load and replay.
    let systemId: NodeId = NodeId(Guid.Parse "00000000-0000-0000-0000-000000000003")

    /// Workspaces, SYSTEM, and TRASH — fixed system folder nodes under ROOT (id, error label).
    let systemFolderNodes: (NodeId * string) list =
        [ trashId, "trash"
          workspacesId, "workspaces"
          systemId, "system" ]

    /// True for Workspaces, SYSTEM, or TRASH.
    let isSystemFolderNode (nodeId: NodeId) : bool =
        systemFolderNodes |> List.exists (fun (id, _) -> id = nodeId)

    /// TRASH and SYSTEM — Directory-kind system folders (excludes the Workspaces container).
    let isSystemDirectoryNode (nodeId: NodeId) : bool =
        nodeId = trashId || nodeId = systemId

    /// True when a Special node is an owned child of SYSTEM (not SYSTEM itself).
    let isSpecialSystemDirectoryMember (graph: Graph) (nodeId: NodeId) : bool =
        Map.tryFind nodeId graph.ownerParentByChild = Some systemId
        && match Map.tryFind nodeId graph.nodes with
           | Some { kind = Special _ } -> true
           | _ -> false

    /// ROOT, TRASH, and SYSTEM — fixed document roots under the shared data directory
    /// (not named-workspace folders; Workspaces is excluded).
    let isCanonicalDataRoot (nodeId: NodeId) : bool =
        nodeId = rootId || isSystemDirectoryNode nodeId

    /// Any fixed bootstrap id: ROOT or a system folder node.
    let isCanonicalNode (nodeId: NodeId) : bool =
        nodeId = rootId || isSystemFolderNode nodeId

    /// Initial root node: fixed label, no user-editable fields on root.
    let rootPlaceholder: Node =
        Node.Create(rootId, text = "ROOT", kind = Special Workspace)

    let tryGetChildren (graph: Graph) (id: NodeId) =
        GraphChildren.tryGet graph id

    let getChildren (graph: Graph) (id: NodeId) = GraphChildren.get graph id

    let isLoaded (graph: Graph) (id: NodeId) = GraphChildren.isLoaded graph id

    let childrenStatus (graph: Graph) (id: NodeId) =
        GraphChildren.status graph id

    let private kidsOf
        (childMap: Map<NodeId, ChildNode list>)
        (parentId: NodeId)
        : ChildNode list =
        Map.tryFind parentId childMap |> Option.defaultValue []

    let private addStructuralEdges parentId (kids: ChildNode list) acc =
        kids
        |> List.mapi (fun i c -> i, c.id)
        |> List.fold
            (fun a (i, cid) ->
                if Map.containsKey cid a then a else Map.add cid (parentId, i) a)
            acc

    /// Records every structural parent of each child, and that parent's first
    /// index of the child. A parent already listed for a child keeps that index.
    let private addParentEdgesFrom
        (parentId: NodeId)
        (startIndex: int)
        (kids: ChildNode list)
        (parentsByChild: Map<NodeId, Map<NodeId, int>>)
        =
        kids
        |> List.indexed
        |> List.fold
            (fun acc (i, child) ->
                let parents =
                    Map.tryFind child.id acc |> Option.defaultValue Map.empty
                if Map.containsKey parentId parents then
                    acc
                else
                    Map.add child.id (Map.add parentId (startIndex + i) parents) acc)
            parentsByChild

    let private consOwnerParent
        (parentId: NodeId)
        (childId: NodeId)
        (owners: Map<NodeId, NodeId list>)
        =
        let parents =
            match Map.tryFind childId owners with
            | Some existing -> parentId :: existing
            | None -> [ parentId ]
        Map.add childId parents owners

    let private addAppendedOwnerParents
        (parentId: NodeId)
        (appended: ChildNode list)
        (owners: Map<NodeId, NodeId list>)
        =
        appended
        |> List.fold
            (fun acc child ->
                match child.ref with
                | Ownership.Ref -> acc
                | Ownership.Owner -> consOwnerParent parentId child.id acc)
            owners

    let private addOwnerEdges parentId (kids: ChildNode list) (one, many) =
        // Edge.ref is the write-side source until ChildNode is removed (Phase C).
        // Do not use Node.childOwnership here: fromNodes applies owner fields after
        // these maps are built. Map.fold visits parents in id order, so the last
        // write is the highest parent id, matching ownerParentByChild.
        kids
        |> List.fold
            (fun (oneAcc, manyAcc) child ->
                match child.ref with
                | Ownership.Owner ->
                    Map.add child.id parentId oneAcc,
                    consOwnerParent parentId child.id manyAcc
                | Ownership.Ref -> oneAcc, manyAcc)
            (one, many)

    let private buildParentMaps (childMap: Map<NodeId, ChildNode list>) =
        let structural =
            childMap
            |> Map.fold (fun acc pid kids -> addStructuralEdges pid kids acc) Map.empty
        let allStructural =
            childMap
            |> Map.fold
                (fun acc pid kids -> addParentEdgesFrom pid 0 kids acc)
                Map.empty
        let owners, allOwners =
            childMap
            |> Map.fold
                (fun acc pid kids -> addOwnerEdges pid kids acc)
                (Map.empty, Map.empty)
        structural, allStructural, owners, allOwners

    let private withLoadedEmpty
        (id: NodeId)
        (childMap: Map<NodeId, ChildNode list>)
        =
        if Map.containsKey id childMap then
            childMap
        else
            Map.add id [] childMap

    let private hasOwnerChild parentId childId childMap =
        kidsOf childMap parentId
        |> List.exists (fun c -> c.id = childId && c.ref = Ownership.Owner)

    let private insertOwnerBeforeTrash parentId childId childMap =
        let child = ChildNode.owner childId
        let without =
            kidsOf childMap parentId |> List.filter (fun c -> c.id <> childId)
        let beforeTrash, afterTrash =
            match without |> List.tryFindIndex (fun c -> c.id = trashId) with
            | Some i -> List.take i without, List.skip i without
            | None -> without, []
        Map.add parentId (beforeTrash @ [ child ] @ afterTrash) childMap

    let private appendOwnerChild parentId childId childMap =
        let child = ChildNode.owner childId
        let kids = kidsOf childMap parentId
        if kids |> List.exists (fun c -> c.id = childId) then
            Map.add parentId kids childMap
        else
            Map.add parentId (kids @ [ child ]) childMap

    let private ensureTrashNode nodes childMap =
        let trashNode =
            Node.Create(
                trashId,
                text = "Trash",
                name = Filename.Ok "TRASH",
                kind = Special Directory)
        let nodes, childMap =
            if Map.containsKey trashId nodes then
                nodes, childMap
            else
                nodes |> Map.add trashId trashNode,
                childMap
                |> withLoadedEmpty trashId
                |> appendOwnerChild rootId trashId
        let childMap =
            if hasOwnerChild rootId trashId childMap then
                childMap
            else
                let without =
                    kidsOf childMap rootId
                    |> List.filter (fun c -> c.id <> trashId)
                Map.add
                    rootId
                    (without @ [ ChildNode.owner trashId ])
                    childMap
        match Map.tryFind trashId nodes with
        | None -> nodes, childMap
        | Some trash ->
            nodes
            |> Map.add
                trashId
                { trash with
                    kind = Special Directory
                    name = Filename.Ok "TRASH" },
            childMap

    let private ensureWorkspacesNode nodes childMap =
        let workspacesNode =
            Node.Create(
                workspacesId,
                text = "Workspaces",
                kind = Special Workspaces)
        let nodes, childMap =
            if Map.containsKey workspacesId nodes then
                nodes, childMap
            else
                nodes |> Map.add workspacesId workspacesNode,
                childMap
                |> withLoadedEmpty workspacesId
                |> appendOwnerChild rootId workspacesId
        if hasOwnerChild rootId workspacesId childMap then
            nodes, childMap
        else
            nodes, insertOwnerBeforeTrash rootId workspacesId childMap

    let private ensureSystemNode nodes childMap =
        let systemNode =
            Node.Create(
                systemId,
                text = "System",
                name = Filename.Ok "SYSTEM",
                kind = Special Directory)
        let nodes, childMap =
            if Map.containsKey systemId nodes then
                nodes, childMap
            else
                nodes |> Map.add systemId systemNode,
                childMap
                |> withLoadedEmpty systemId
                |> appendOwnerChild rootId systemId
        let childMap =
            if hasOwnerChild rootId systemId childMap then
                childMap
            else
                insertOwnerBeforeTrash rootId systemId childMap
        match Map.tryFind systemId nodes with
        | None -> nodes, childMap
        | Some system ->
            nodes
            |> Map.add
                systemId
                { system with
                    kind = Special Directory
                    name = Filename.Ok "SYSTEM" },
            childMap

    let private ensureRootKind (nodes: Map<NodeId, Node>) : Map<NodeId, Node> =
        match Map.tryFind rootId nodes with
        | None -> nodes
        | Some rootNode ->
            match rootNode.kind with
            | Special Workspace -> nodes
            | _ -> nodes |> Map.add rootId { rootNode with kind = Special Workspace }

    let private applyOwnerField
        (root: NodeId)
        (ownerParentByChild: Map<NodeId, NodeId>)
        (nodes: Map<NodeId, Node>)
        : Map<NodeId, Node>
        =
        nodes
        |> Map.map (fun nid node ->
            if nid = root then
                { node with owner = root }
            else
                let ownerParent =
                    ownerParentByChild
                    |> Map.tryFind nid
                    |> Option.defaultValue node.owner
                { node with owner = ownerParent })

    let private graphWithParentMaps
        (root: NodeId)
        (nodes: Map<NodeId, Node>)
        (childMap: Map<NodeId, ChildNode list>)
        : Graph =
        let parentByChild, parentsByChild, ownerParentByChild, ownerParentsByChild =
            buildParentMaps childMap
        { root = root
          nodes = applyOwnerField root ownerParentByChild nodes
          childMap = childMap
          parentByChild = parentByChild
          parentsByChild = parentsByChild
          ownerParentByChild = ownerParentByChild
          ownerParentsByChild = ownerParentsByChild
          focus = None }

    /// Build a graph with recomputed parent indexes (use for decode, snapshots, tests).
    /// `childMap` keys are Loaded lists; absent parent ids stay Unloaded.
    let fromNodes
        (root: NodeId)
        (nodes: Map<NodeId, Node>)
        (childMap: Map<NodeId, ChildNode list>)
        : Graph =
        let nodesWithRoot = ensureRootKind nodes
        let nodesW, childW = ensureWorkspacesNode nodesWithRoot childMap
        let nodesS, childS = ensureSystemNode nodesW childW
        let nodesT, childT = ensureTrashNode nodesS childS
        graphWithParentMaps root nodesT childT

    /// Rebuild indexes from an existing graph's nodes and childMap.
    let reindex (graph: Graph) : Graph =
        fromNodes graph.root graph.nodes graph.childMap

    /// Build a Graph from an extracted node set without injecting canonical folders.
    let fromExtracted
        (root: NodeId)
        (nodes: Map<NodeId, Node>)
        (childMap: Map<NodeId, ChildNode list>)
        : Graph =
        graphWithParentMaps root nodes childMap

    /// Insert a fresh, childless, not-yet-attached node. Such a node contributes no
    /// parent edges, so the indexes are unchanged and bulk inserts (a parse tail is
    /// thousands of NewNode ops) avoid a whole-graph rebuild per op.
    /// New nodes are Loaded empty (`childMap` key present with []).
    /// An id already present keeps the supplied node, including `owner`.
    /// A rebuild would reapply the ROOT owner edge and drop that owner link.
    let addDetachedNode (node: Node) (graph: Graph) : Graph =
        if Map.containsKey node.id graph.nodes then
            { graph with nodes = graph.nodes |> Map.add node.id node }
        else
            { graph with
                nodes =
                    graph.nodes
                    |> Map.add node.id { node with owner = graph.root }
                childMap = graph.childMap |> Map.add node.id [] }

    let private dropParentEdges
        (parentId: NodeId)
        (kids: ChildNode list)
        (parentsByChild: Map<NodeId, Map<NodeId, int>>)
        =
        kids
        |> List.fold
            (fun acc child ->
                match Map.tryFind child.id acc with
                | None -> acc
                | Some parents ->
                    let next = Map.remove parentId parents
                    if Map.isEmpty next then
                        Map.remove child.id acc
                    else
                        Map.add child.id next acc)
            parentsByChild

    let private lowestStructuralParent
        (childId: NodeId)
        (parentsByChild: Map<NodeId, Map<NodeId, int>>)
        : (NodeId * int) option =
        match Map.tryFind childId parentsByChild with
        | None -> None
        | Some parents -> parents |> Map.toList |> List.tryHead

    let private refreshParentByChild
        (affected: Set<NodeId>)
        (parentsByChild: Map<NodeId, Map<NodeId, int>>)
        (parentByChild: Map<NodeId, NodeId * int>)
        =
        affected
        |> Set.fold
            (fun acc childId ->
                match lowestStructuralParent childId parentsByChild with
                | Some entry -> Map.add childId entry acc
                | None -> Map.remove childId acc)
            parentByChild

    /// `parentByChild` keeps the lowest-keyed parent, matching `fromNodes`.
    let private appendStructuralParents
        (parentId: NodeId)
        (firstIndex: int)
        (appended: ChildNode list)
        (parentByChild: Map<NodeId, NodeId * int>)
        =
        appended
        |> List.indexed
        |> List.fold
            (fun acc (i, child) ->
                match Map.tryFind child.id acc with
                | Some(existing, _) when existing <= parentId -> acc
                | _ -> Map.add child.id (parentId, firstIndex + i) acc)
            parentByChild

    /// `ownerParentByChild` keeps the highest-keyed owner, matching `fromNodes`.
    let private appendHighestOwner
        (parentId: NodeId)
        (appended: ChildNode list)
        (owners: Map<NodeId, NodeId>)
        =
        appended
        |> List.fold
            (fun acc child ->
                match child.ref with
                | Ownership.Ref -> acc
                | Ownership.Owner ->
                    match Map.tryFind child.id acc with
                    | Some existing when existing >= parentId -> acc
                    | _ -> Map.add child.id parentId acc)
            owners

    let private setAppendedOwners
        (root: NodeId)
        (ownerParentByChild: Map<NodeId, NodeId>)
        (appended: ChildNode list)
        (nodes: Map<NodeId, Node>)
        =
        appended
        |> List.fold
            (fun (acc: Map<NodeId, Node>) child ->
                let owner =
                    Map.tryFind child.id ownerParentByChild
                    |> Option.defaultValue root
                match Map.tryFind child.id acc with
                | Some node when node.owner <> owner ->
                    Map.add child.id { node with owner = owner } acc
                | _ -> acc)
            nodes

    /// Index update for children appended at the end of a parent's list. Nothing is
    /// removed and no sibling index shifts, so every existing edge stays valid and only
    /// the appended children need entries — a parse tail is a long run of such appends,
    /// and rebuilding the whole graph for each one is quadratic.
    /// `parentByChild` keeps the lowest-keyed parent and `ownerParentByChild` the
    /// highest-keyed owner, matching the fold order `fromNodes` uses.
    /// `ownerParentsByChild` records every appended Owner parent.
    let appendChildren
        (parentId: NodeId)
        (appended: ChildNode list)
        (updatedChildren: ChildNode list)
        (updatedParent: Node)
        (graph: Graph)
        : Graph =
        let firstIndex = updatedChildren.Length - appended.Length
        let parentByChild =
            appendStructuralParents
                parentId firstIndex appended graph.parentByChild
        let parentsByChild =
            addParentEdgesFrom
                parentId firstIndex appended graph.parentsByChild
        let ownerParentByChild =
            appendHighestOwner parentId appended graph.ownerParentByChild
        let ownerParentsByChild =
            addAppendedOwnerParents parentId appended graph.ownerParentsByChild
        let nodes =
            graph.nodes
            |> Map.add parentId updatedParent
            |> setAppendedOwners graph.root ownerParentByChild appended
        { root = graph.root
          nodes = nodes
          childMap = Map.add parentId updatedChildren graph.childMap
          parentByChild = parentByChild
          parentsByChild = parentsByChild
          ownerParentByChild = ownerParentByChild
          ownerParentsByChild = ownerParentsByChild
          focus = graph.focus }

    let private idsOf (kids: ChildNode list) : Set<NodeId> =
        kids |> List.fold (fun acc child -> Set.add child.id acc) Set.empty

    let private incrementCount
        (id: NodeId)
        (counts: Map<NodeId, int>)
        : Map<NodeId, int> =
        let n = Map.tryFind id counts |> Option.defaultValue 0
        Map.add id (n + 1) counts

    let private ownerEdgeCounts (kids: ChildNode list) : Map<NodeId, int> =
        kids
        |> List.fold
            (fun acc child ->
                match child.ref with
                | Ownership.Ref -> acc
                | Ownership.Owner -> incrementCount child.id acc)
            Map.empty

    let private countsOfOwners (parents: NodeId list) : Map<NodeId, int> =
        parents
        |> List.fold (fun acc parentId -> incrementCount parentId acc) Map.empty

    /// `fromNodes` folds parents in ascending id and prepends each Owner edge,
    /// so the stored list is parent-id descending with each parent repeated.
    let private ownerListFromCounts (counts: Map<NodeId, int>) : NodeId list =
        counts
        |> Map.toList
        |> List.rev
        |> List.collect (fun (parentId, n) -> List.replicate n parentId)

    /// `ownerParentByChild` and `ownerParentsByChild` travel together.
    type private OwnerMaps =
        { ownerParentByChild: Map<NodeId, NodeId>
          ownerParentsByChild: Map<NodeId, NodeId list> }

    let private writeOwnerMaps
        (childId: NodeId)
        (counts: Map<NodeId, int>)
        (maps: OwnerMaps)
        : OwnerMaps =
        if Map.isEmpty counts then
            { ownerParentByChild = Map.remove childId maps.ownerParentByChild
              ownerParentsByChild = Map.remove childId maps.ownerParentsByChild }
        else
            let parents = ownerListFromCounts counts
            { ownerParentByChild =
                Map.add childId (List.max parents) maps.ownerParentByChild
              ownerParentsByChild =
                Map.add childId parents maps.ownerParentsByChild }

    let private updateChildOwners
        (parentId: NodeId)
        (ownerCounts: Map<NodeId, int>)
        (childId: NodeId)
        (maps: OwnerMaps)
        : OwnerMaps =
        let newCount = Map.tryFind childId ownerCounts |> Option.defaultValue 0
        let current =
            Map.tryFind childId maps.ownerParentsByChild
            |> Option.defaultValue []
        let counts =
            let prior = countsOfOwners current
            if newCount = 0 then
                Map.remove parentId prior
            else
                Map.add parentId newCount prior
        writeOwnerMaps childId counts maps

    let private setOwnerField
        (root: NodeId)
        (ownerParentByChild: Map<NodeId, NodeId>)
        (nodeId: NodeId)
        (nodes: Map<NodeId, Node>)
        =
        match Map.tryFind nodeId nodes with
        | None -> nodes
        | Some node ->
            let owner =
                if nodeId = root then
                    root
                else
                    Map.tryFind nodeId ownerParentByChild
                    |> Option.defaultValue node.owner
            if node.owner = owner then
                nodes
            else
                Map.add nodeId { node with owner = owner } nodes

    let private setReplacedOwners
        (root: NodeId)
        (ownerParentByChild: Map<NodeId, NodeId>)
        (affected: Set<NodeId>)
        (nodes: Map<NodeId, Node>)
        =
        affected
        |> Set.fold
            (fun acc nodeId -> setOwnerField root ownerParentByChild nodeId acc)
            nodes

    let private replaceOwnerMaps
        (parentId: NodeId)
        (updatedChildren: ChildNode list)
        (affected: Set<NodeId>)
        (graph: Graph)
        =
        let ownerCounts = ownerEdgeCounts updatedChildren
        let maps =
            affected
            |> Set.fold
                (fun acc childId ->
                    updateChildOwners parentId ownerCounts childId acc)
                { ownerParentByChild = graph.ownerParentByChild
                  ownerParentsByChild = graph.ownerParentsByChild }
        maps.ownerParentByChild, maps.ownerParentsByChild

    /// Index update for a Replace that is not an append. Sibling indexes and
    /// removed edges change, so the children named by the old list and the new
    /// list are rewritten. Other nodes keep their index entries.
    /// The maps match `fromNodes`: lowest structural parent, highest Owner
    /// parent, and every Owner parent in parent-id descending order.
    let replaceChildren
        (parentId: NodeId)
        (updatedChildren: ChildNode list)
        (updatedParent: Node)
        (graph: Graph)
        : Graph =
        let oldChildren = kidsOf graph.childMap parentId
        let childMap = Map.add parentId updatedChildren graph.childMap
        let affected = Set.union (idsOf oldChildren) (idsOf updatedChildren)
        let parentsByChild =
            graph.parentsByChild
            |> dropParentEdges parentId oldChildren
            |> addParentEdgesFrom parentId 0 updatedChildren
        let parentByChild =
            refreshParentByChild affected parentsByChild graph.parentByChild
        let ownerParentByChild, ownerParentsByChild =
            replaceOwnerMaps parentId updatedChildren affected graph
        let nodes =
            graph.nodes
            |> Map.add parentId updatedParent
            |> setReplacedOwners
                graph.root
                ownerParentByChild
                (Set.add parentId affected)
        { root = graph.root
          nodes = nodes
          childMap = childMap
          parentByChild = parentByChild
          parentsByChild = parentsByChild
          ownerParentByChild = ownerParentByChild
          ownerParentsByChild = ownerParentsByChild
          focus = graph.focus }

    let nodeCount (graph: Graph) =
        graph.nodes.Count

    let contains (nodeId: NodeId) (graph: Graph) =
        graph.nodes.ContainsKey nodeId

    let newNode (text: string) (graph: Graph) : Graph * NodeId =
        let nodeId = NodeId.New()
        let node =
            Node.Create(nodeId, text = text, updateTime = NodeUpdateTime.now ())
        { graph with
            nodes = graph.nodes |> Map.add nodeId node
            childMap = graph.childMap |> Map.add nodeId [] },
        nodeId

    let create () : Graph =
        fromNodes
            rootId
            (Map.ofList [ rootId, rootPlaceholder ])
            (Map.ofList [ rootId, [] ])
