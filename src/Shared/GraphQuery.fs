namespace Gambol.Shared

open System

/// Graph queries: name conflicts, insert placement, parent/child navigation.
module GraphQuery =

    let fileTreeInsertIndex (graph: Graph) (parentId: NodeId) : int =
        GraphChildren.get graph parentId |> List.length

    /// File, Directory, or named Workspace node (artifact on disk).
    let isArtifact (node: Node) : bool =
        NodeKind.artifact node.kind

    /// First node on the owner chain (including `nodeId`) matching `predicate`.
    let enclosing
        (graph: Graph)
        (predicate: Node -> bool)
        (nodeId: NodeId)
        : NodeId option =
        let rec walk (current: NodeId) (visited: Set<NodeId>) =
            if Set.contains current visited then
                None
            else
                match Map.tryFind current graph.nodes with
                | None -> None
                | Some node when predicate node -> Some current
                | Some _ ->
                    match Map.tryFind current graph.ownerParentByChild with
                    | None -> None
                    | Some parentId ->
                        walk parentId (Set.add current visited)

        walk nodeId Set.empty

    /// Nearest Workspace|Directory on owner chain from nodeId (inclusive).
    /// File before a container → None (same walk; File is not skipped).
    let enclosingContainer (graph: Graph) (nodeId: NodeId) : NodeId option =
        enclosing graph (fun node ->
            NodeKind.container node.kind
            || match node.kind with
               | Special File -> true
               | _ -> false) nodeId
        |> Option.bind (fun id ->
            match Map.tryFind id graph.nodes with
            | Some node when NodeKind.container node.kind -> Some id
            | _ -> None)

    /// Placement valid for owned File/Directory: owner chain from ownerId
    /// reaches Workspace|Directory before File.
    let containerOrDescendant (graph: Graph) (ownerId: NodeId) : bool =
        enclosingContainer graph ownerId |> Option.isSome

    /// Prefer canOwn when childId is known.
    let isValidOwnedFileDirectoryParent (graph: Graph) (parentId: NodeId) : bool =
        containerOrDescendant graph parentId

    /// Owned File/Directory/Workspace nodes in an artifact directory.
    /// Owner-subtree walk: recurse Normal|Workspaces; include artifacts;
    /// do not descend into nested Directory|Workspace containers.
    /// Do not replace with Map.toList over graph.nodes — graphs may be huge.
    let ownedArtifactsInDirectory
        (graph: Graph)
        (artifactDir: NodeId)
        (excludeParentId: NodeId option)
        (excludeId: NodeId option)
        : NodeId list
        =
        let rec walk (parentId: NodeId) (visited: Set<NodeId>) (acc: NodeId list) =
            if Set.contains parentId visited then
                acc
            else
                let visited = Set.add parentId visited
                match Map.tryFind parentId graph.nodes with
                | None -> acc
                | Some parent ->
                    GraphChildren.get graph parentId
                    |> List.fold
                        (fun acc child ->
                            if Node.childOwnership graph parentId child <> Ownership.Owner then
                                acc
                            elif Set.contains child.id visited then
                                acc
                            else
                                match Map.tryFind child.id graph.nodes with
                                | None -> acc
                                | Some node when isArtifact node ->
                                    if excludeId = Some child.id then acc
                                    elif excludeParentId = Some parentId then acc
                                    else child.id :: acc
                                | Some _ ->
                                    walk child.id visited acc)
                        acc

        walk artifactDir Set.empty []

    /// File|Directory among artifacts reachable via `ownedArtifactsInDirectory`
    /// walk from nodeId (not `enclosing` — that walks up, not down).
    let ownsFileOrDirectoryThroughSkippables (graph: Graph) (nodeId: NodeId) : bool =
        ownedArtifactsInDirectory graph nodeId None None
        |> List.exists (fun id ->
            match Map.tryFind id graph.nodes with
            | Some { kind = Special (File | Directory) } -> true
            | _ -> false)

    /// True when attaching these Owner children under parentId would place a
    /// File/Directory without a Workspace|Directory ancestor (Refs ignored).
    let invalidOwnedFileDirectoryPlacement
        (graph: Graph)
        (parentId: NodeId)
        (newChildren: ChildNode list)
        : bool
        =
        if containerOrDescendant graph parentId then
            false
        else
            newChildren
            |> List.exists (fun child ->
                match
                    Node.childOwnership graph parentId child,
                    Map.tryFind child.id graph.nodes
                with
                | Ownership.Owner, Some { kind = Special (File | Directory) }
                    when not (GraphBuild.isSystemDirectoryNode child.id) ->
                    true
                | Ownership.Owner, Some { kind = Normal | Special Workspaces } ->
                    ownsFileOrDirectoryThroughSkippables graph child.id
                | _ -> false)

    let private nameLowerOk (node: Node) : string option =
        match node.name with
        | Filename.Ok n -> Some(n.ToLowerInvariant())
        | _ -> None

    /// Lowercase Filename of a Node when Filename.Ok.
    let nodeNameLower (graph: Graph) (id: NodeId) : string option =
        Map.tryFind id graph.nodes |> Option.bind nameLowerOk

    /// Owned children in this list, as id and lowercase Filename.
    let ownedLowerNamesOf
        (graph: Graph)
        (parentId: NodeId)
        (children: ChildNode list)
        : (NodeId * string) list
        =
        children
        |> List.choose (fun child ->
            if Node.childOwnership graph parentId child <> Ownership.Owner then
                None
            else
                nodeNameLower graph child.id
                |> Option.map (fun lower -> child.id, lower))

    let childrenOf (graph: Graph) (parentId: NodeId) : ChildNode list =
        GraphChildren.get graph parentId

    let ownedNameLowers
        (graph: Graph)
        (parentId: NodeId)
        (children: ChildNode list)
        (excludeId: NodeId option)
        : string list
        =
        ownedLowerNamesOf graph parentId children
        |> List.choose (fun (id, lower) ->
            if excludeId = Some id then None else Some lower)

    /// Owned File/Directory/Workspace peers in the uniqueness directory for
    /// placements under parentId. Shared by rename/move checks and Insert listing.
    let ownedArtifactsInUniquenessScope
        (graph: Graph)
        (parentId: NodeId)
        (excludeId: NodeId option)
        : NodeId list
        =
        match enclosingContainer graph parentId with
        | None -> []
        | Some artifactDir ->
            ownedArtifactsInDirectory graph artifactDir None excludeId

    /// Artifact-directory uniqueness for File/Directory/Workspace names.
    let ownedNameTaken
        (graph: Graph)
        (parentId: NodeId)
        (excludeId: NodeId option)
        (nameLower: string)
        : bool
        =
        ownedArtifactsInUniquenessScope graph parentId excludeId
        |> List.exists (fun id ->
            match Map.tryFind id graph.nodes |> Option.bind nameLowerOk with
            | Some n -> n = nameLower
            | None -> false)

    let private numberedSiblingName (baseName: string) (i: int) : string =
        if i = 0 then
            baseName
        else
            let lastDot = baseName.LastIndexOf('.')
            if lastDot <= 0 then
                sprintf "%s%d" baseName i
            else
                sprintf "%s%d%s"
                    (baseName.Substring(0, lastDot))
                    i
                    (baseName.Substring(lastDot))

    /// Next unused owned name under parentId (artifact + sibling names).
    /// `reservedLowers` covers names claimed earlier in the same batch.
    let unusedOwnedName
        (graph: Graph)
        (parentId: NodeId)
        (baseName: string)
        (reservedLowers: Set<string>)
        : string =
        let siblingTaken (nameLower: string) =
            GraphChildren.get graph parentId
            |> List.exists (fun c ->
                Node.childOwnership graph parentId c = Ownership.Owner
                && match Map.tryFind c.id graph.nodes
                         |> Option.bind nameLowerOk with
                   | Some n -> n = nameLower
                   | None -> false)

        let rec loop (i: int) =
            let candidate = numberedSiblingName baseName i
            let lower = candidate.ToLowerInvariant()
            if Set.contains lower reservedLowers
               || ownedNameTaken graph parentId None lower
               || siblingTaken lower then
                loop (i + 1)
            else
                candidate

        loop 0

    let private nodeFilenameValue (graph: Graph) (id: NodeId) : string option =
        Map.tryFind id graph.nodes
        |> Option.bind (fun node -> Filename.tryValue node.name)

    let private firstDuplicateLower (items: (NodeId * string) list) : NodeId option =
        let rec walk seen remaining =
            match remaining with
            | [] -> None
            | (id, lower) :: rest ->
                if Set.contains lower seen then Some id
                else walk (Set.add lower seen) rest
        walk Set.empty items

    let private firstCollidingName
        (graph: Graph)
        (candidates: (NodeId * string) list)
        (buildOtherNames: Set<NodeId> -> Set<string>)
        : string option
        =
        if List.isEmpty candidates then
            None
        else
            match firstDuplicateLower candidates with
            | Some dupId ->
                Some (nodeFilenameValue graph dupId |> Option.defaultValue "?")
            | None ->
                let candidateIds = candidates |> List.map fst |> Set.ofList
                let otherNames = buildOtherNames candidateIds
                candidates
                |> List.tryPick (fun (id, lower) ->
                    if Set.contains lower otherNames then
                        Some (nodeFilenameValue graph id |> Option.defaultValue lower)
                    else
                        None)

    /// Owned artifacts introduced under parentId: direct artifacts plus
    /// artifacts owned through introduced Normal or Workspaces children.
    let introducedOwnedArtifacts
        (graph: Graph)
        (parentId: NodeId)
        (introduced: ChildNode list)
        : (NodeId * string) list
        =
        introduced
        |> List.collect (fun c ->
            if Node.childOwnership graph parentId c <> Ownership.Owner then
                []
            else
                match Map.tryFind c.id graph.nodes with
                | Some node when isArtifact node ->
                    nameLowerOk node
                    |> Option.map (fun lower -> [ c.id, lower ])
                    |> Option.defaultValue []
                | Some { kind = Normal | Special Workspaces } ->
                    if (GraphChildren.get graph c.id).IsEmpty then
                        []
                    else
                        ownedArtifactsInDirectory graph c.id None None
                        |> List.choose (fun id ->
                            nodeNameLower graph id
                            |> Option.map (fun lower -> id, lower))
                | _ -> [])

    /// First colliding filename when owned artifacts in `introduced` (direct or
    /// under an introduced Normal Node) duplicate a name in parentId's artifact dir.
    let tryArtifactNameConflict
        (graph: Graph)
        (parentId: NodeId)
        (introduced: ChildNode list)
        : string option
        =
        match introducedOwnedArtifacts graph parentId introduced with
        | [] -> None
        | introducedArtifacts ->
            match enclosingContainer graph parentId with
            | None -> None
            | Some _ ->
                firstCollidingName graph introducedArtifacts (fun introducedIds ->
                    ownedArtifactsInUniquenessScope graph parentId None
                    |> List.filter (fun id -> not (Set.contains id introducedIds))
                    |> List.choose (nodeNameLower graph)
                    |> Set.ofList)

    /// True when owned artifacts in `introduced` duplicate a File/Directory/Workspace
    /// name in parentId's artifact directory. Only names from `introduced` are gated;
    /// pre-existing foreign or sibling duplicates alone do not fail the op.
    let artifactNameConflict
        (graph: Graph)
        (parentId: NodeId)
        (introduced: ChildNode list)
        : bool
        =
        tryArtifactNameConflict graph parentId introduced |> Option.isSome

    /// Children in `candidates` whose `(id, ref)` occurrence is absent from `existing`.
    let excludeExistingChildren
        (existing: ChildNode list)
        (candidates: ChildNode list)
        : ChildNode list
        =
        if List.isEmpty existing || List.isEmpty candidates then
            candidates
        else
            let existingSet = Set.ofList existing
            candidates
            |> List.filter (fun child -> not (Set.contains child existingSet))

    /// Children a Replace introduces.
    /// A full list is index 0 and the old span is the whole current list.
    /// That list keeps children whose id and ref are already in the old list.
    /// A partial span treats every new child as introduced.
    let introducedReplaceChildren
        (index: int)
        (current: ChildNode list)
        (oldChildren: ChildNode list)
        (newChildren: ChildNode list)
        : ChildNode list
        =
        let fullList = index = 0 && oldChildren.Length = current.Length
        if fullList then
            excludeExistingChildren oldChildren newChildren
        else
            newChildren

    /// First colliding filename among direct sibling owned names introduced by `introduced`.
    let trySiblingOwnedNameConflict
        (graph: Graph)
        (parentId: NodeId)
        (updatedChildren: ChildNode list)
        (introduced: ChildNode list)
        : string option
        =
        let introducedNamed = ownedLowerNamesOf graph parentId introduced
        firstCollidingName graph introducedNamed (fun introducedIds ->
            ownedLowerNamesOf graph parentId updatedChildren
            |> List.choose (fun (id, lower) ->
                if Set.contains id introducedIds then None else Some lower)
            |> Set.ofList)

    /// Sibling owned-name uniqueness for names introduced by `introduced`.
    /// Pre-existing sibling dups among non-introduced children do not fail the op.
    let siblingOwnedNameConflict
        (graph: Graph)
        (parentId: NodeId)
        (updatedChildren: ChildNode list)
        (introduced: ChildNode list)
        : bool
        =
        trySiblingOwnedNameConflict graph parentId updatedChildren introduced
        |> Option.isSome

    /// Full-graph: first File/Directory/Workspace that duplicates a sibling
    /// artifact name in its artifact directory.
    let tryFindArtifactNameDuplicate (graph: Graph) : NodeId option =
        graph.nodes
        |> Map.toList
        |> List.choose (fun (id, node) ->
            if not (isArtifact node) then None
            else
                match Map.tryFind id graph.ownerParentByChild with
                | None -> None
                | Some parentId ->
                    match enclosingContainer graph parentId, nameLowerOk node with
                    | Some artifactDir, Some nameLower ->
                        Some(artifactDir, nameLower, id)
                    | _ -> None)
        |> List.groupBy (fun (dir, _, _) -> dir)
        |> List.tryPick (fun (_, triples) ->
            triples
            |> List.groupBy (fun (_, name, _) -> name)
            |> List.tryPick (fun (_, sameName) ->
                if sameName.Length > 1 then
                    let _, _, id = List.head sameName
                    Some id
                else
                    None))

    /// Full-graph: duplicate File/Directory/Workspace names in any artifact dir.
    let hasArtifactNameDuplicates (graph: Graph) : bool =
        tryFindArtifactNameDuplicate graph |> Option.isSome

    let tryFindParentAndIndex (targetId: NodeId) (graph: Graph) : (NodeId * int) option =
        Map.tryFind targetId graph.parentByChild

    /// The list runs root first, ending at the start id's parent. The start id stays off the list.
    let ancestorIds (startId: NodeId) (graph: Graph) : NodeId list =
        let rec loop acc id =
            match tryFindParentAndIndex id graph with
            | None -> acc
            | Some (parentId, _) -> loop (parentId :: acc) parentId
        loop [] startId

    /// Child under focus when valid; else sibling beside focus under its parent.
    let resolveOwnedFileDirectoryInsert
        (graph: Graph)
        (focusId: NodeId)
        : (NodeId * int) option =
        if containerOrDescendant graph focusId then
            Some(focusId, fileTreeInsertIndex graph focusId)
        else
            match tryFindParentAndIndex focusId graph with
            | Some(parentId, index) when containerOrDescendant graph parentId ->
                Some(parentId, index + 1)
            | _ -> None

    /// Parent along the canonical `Ownership.Owner` edge. `None` id -> `None`.
    let owner (graph: Graph) (id: NodeId option) : NodeId option =
        id |> Option.bind (fun nid -> Map.tryFind nid graph.ownerParentByChild)

    /// True for ROOT, Workspaces, SYSTEM, TRASH, a Special child of SYSTEM,
    /// or any Special Workspace node.
    let isWorkspaceOrSystemNode (graph: Graph) (nodeId: NodeId) : bool =
        nodeId = GraphBuild.rootId
        || GraphBuild.isSystemFolderNode nodeId
        || GraphBuild.isSpecialSystemDirectoryMember graph nodeId
        || match Map.tryFind nodeId graph.nodes with
           | Some { kind = Special Workspace } -> true
           | _ -> false

    let private isEnclosingWorkspaceNode (node: Node) : bool =
        match node.kind with
           | Special Workspace -> true
           | _ -> false

    /// Enclosing workspace on the owner chain (A named Workspace, or ROOT).
    let enclosingWorkspace (graph: Graph) (nodeId: NodeId) : NodeId option =
        enclosing graph isEnclosingWorkspaceNode nodeId

    /// Upload / reconcile root by DataDir label: named Workspace, `.` for ROOT, or SYSTEM / TRASH.
    let trySyncRootByLabel (graph: Graph) (label: string) : Result<NodeId, string> =
        if String.IsNullOrWhiteSpace label then
            Error "workspace label is empty"
        elif label = "." then
            Ok GraphBuild.rootId
        elif String.Equals(label, "SYSTEM", StringComparison.OrdinalIgnoreCase) then
            Ok GraphBuild.systemId
        elif String.Equals(label, "TRASH", StringComparison.OrdinalIgnoreCase) then
            Ok GraphBuild.trashId
        else
            match
                GraphChildren.get graph GraphBuild.workspacesId
                |> List.tryPick (fun child ->
                    if Node.childOwnership graph GraphBuild.workspacesId child
                       <> Ownership.Owner then
                        None
                    else
                        let node = graph.nodes.[child.id]

                        match node.kind, Filename.tryValue node.name with
                        | Special Workspace, Some n when
                            String.Equals(
                                n,
                                label,
                                StringComparison.OrdinalIgnoreCase) ->
                            Some node.id
                        | _ -> None)
            with
            | Some id -> Ok id
            | None -> Error $"workspace '{label}' not found"

    let nodeFirstChild (graph: Graph) (id: NodeId option) : NodeId option =
        id
        |> Option.bind (fun nid ->
            GraphChildren.get graph nid
            |> List.tryHead
            |> Option.map (fun c -> c.id))

    let nodeLastChild (graph: Graph) (id: NodeId option) : NodeId option =
        id
        |> Option.bind (fun nid ->
            GraphChildren.get graph nid
            |> List.tryLast
            |> Option.map (fun c -> c.id))

    /// Insert position as the last child of nodeId.
    let makeNodeRangeForInsertingUnder (nodeId: NodeId) (graph: Graph) : NodeRange option =
        match Map.tryFind nodeId graph.nodes with
        | None -> None
        | Some _ ->
            let childCount = GraphChildren.get graph nodeId |> List.length
            Some { pnode = nodeId; start = childCount; endd = childCount }
