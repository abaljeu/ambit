namespace Gambol.Shared

/// Split graph-only ops so each DbAgent applyBatch stays under 8s.
[<RequireQualifiedAccess>]
module GraphOnlyChangeChunks =

    /// Max ops per postGraphOnlyChange. DbAgent wraps apply in 8000ms.
    [<Literal>]
    let maxOps = 80

    let split (ops: Op list) : Op list list =
        match ops with
        | [] -> []
        | _ -> List.chunkBySize maxOps ops

    let private applyParse (graph: Graph) (ops: Op list) : Result<Graph, string> =
        if List.isEmpty ops then
            Ok graph
        else
            let state: GraphAtEvent =
                { graph = graph; eventId = EventId.zero }
            match
                ChangeAmendment.applyForGraphOnly
                    EventId.zero
                    "Parse"
                    ops
                    state
            with
            | ApplyResult.Changed next, _, _
            | ApplyResult.Unchanged next, _, _ -> Ok next.graph
            | ApplyResult.Invalid(_, msg), _, _ -> Error msg

    let private createdId = function
        | Op.NewNode(nodeId, _)
        | Op.NewSpecialNode(nodeId, _, _) -> Some nodeId
        | _ -> None

    let private fieldId = function
        | Op.SetText(nodeId, _, _)
        | Op.SetClasses(nodeId, _, _)
        | Op.SetName(nodeId, _, _) -> Some nodeId
        | _ -> None

    let private isStamp = function
        | Op.SetUpdateTime _ -> true
        | _ -> false

    let private mentionsNew (newIds: Set<NodeId>) = function
        | Op.Replace(parentId, oldChildren, newChildren) ->
            Set.contains parentId newIds
            || oldChildren |> List.exists (fun c -> Set.contains c.id newIds)
            || newChildren |> List.exists (fun c -> Set.contains c.id newIds)
        | _ -> false

    let private detachedCreated (created: Set<NodeId>) (graph: Graph) =
        created
        |> Seq.exists (fun nodeId ->
            Map.containsKey nodeId graph.nodes
            && nodeId <> graph.root
            && not (Map.containsKey nodeId graph.parentByChild))

    let private takeCreateBundle
        (nodeId: NodeId)
        (ops: Op list)
        : Op list * Op list =
        let rec take acc rest =
            match rest with
            | op :: tail when fieldId op = Some nodeId ->
                take (op :: acc) tail
            | _ -> List.rev acc, rest
        match ops with
        | op :: tail when createdId op = Some nodeId ->
            let fields, rest = take [ op ] tail
            fields, rest
        | _ -> [], ops

    let rec private collectCreates
        (bundles: Map<NodeId, Op list>)
        (kept: Op list)
        (ops: Op list)
        =
        match ops with
        | [] -> bundles, List.rev kept
        | op :: tail ->
            match createdId op with
            | Some nodeId ->
                let bundle, rest = takeCreateBundle nodeId (op :: tail)
                collectCreates (Map.add nodeId bundle bundles) kept rest
            | None -> collectCreates bundles (op :: kept) tail

    let private applyOrSame (graph: Graph) (ops: Op list) : Graph =
        match applyParse graph ops with
        | Ok next -> next
        | Error _ -> graph

    let private childrenOf (graph: Graph) (parentId: NodeId) =
        Graph.children graph parentId

    let private existingInTarget
        (graph: Graph)
        (target: ChildNode list)
        =
        target
        |> List.filter (fun child -> Map.containsKey child.id graph.nodes)

    let private insertChild
        (working: ChildNode list)
        (target: ChildNode list)
        (child: ChildNode)
        =
        let beforeIds =
            target
            |> List.takeWhile (fun item -> item.id <> child.id)
            |> List.map (fun item -> item.id)
            |> Set.ofList
        let prefix, suffix =
            working
            |> List.partition (fun item -> Set.contains item.id beforeIds)
        prefix @ [ child ] @ suffix

    let private replaceTo
        (parentId: NodeId)
        (graph: Graph)
        (nextChildren: ChildNode list)
        =
        let current = childrenOf graph parentId
        if current = nextChildren then
            graph, []
        else
            let op = Op.Replace(parentId, current, nextChildren)
            applyOrSame graph [ op ], [ op ]

    let private prependOps (emittedRev: Op list) (ops: Op list) =
        ops |> List.fold (fun acc op -> op :: acc) emittedRev

    let rec private packComplete
        (created: Set<NodeId>)
        (graph: Graph)
        (chunkRev: Op list)
        (chunks: Op list list)
        (ops: Op list)
        =
        match ops with
        | [] ->
            match chunkRev with
            | [] -> List.rev chunks
            | _ -> List.rev (List.rev chunkRev :: chunks)
        | op :: rest ->
            match applyParse graph [ op ] with
            | Error _ -> split (List.rev chunkRev @ ops)
            | Ok nextGraph ->
                let chunkRev' = op :: chunkRev
                let created' =
                    match createdId op with
                    | Some nodeId -> Set.add nodeId created
                    | None -> created
                let complete = not (detachedCreated created' nextGraph)
                if chunkRev'.Length >= maxOps && complete then
                    packComplete
                        created'
                        nextGraph
                        []
                        (List.rev chunkRev' :: chunks)
                        rest
                else
                    packComplete created' nextGraph chunkRev' chunks rest

    let rec private attachNewChildren
        (bundles: Map<NodeId, Op list>)
        (parentId: NodeId)
        (target: ChildNode list)
        (graph: Graph)
        (emittedRev: Op list)
        =
        let pendingNew =
            target
            |> List.filter (fun child ->
                Map.containsKey child.id bundles
                && not (Map.containsKey child.id graph.parentByChild))
        match pendingNew with
        | [] -> graph, emittedRev
        | child :: _ ->
            let bundle =
                Map.tryFind child.id bundles
                |> Option.defaultValue []
            let graph1 = applyOrSame graph bundle
            let working =
                insertChild (childrenOf graph1 parentId) target child
            let graph2, replaceOps = replaceTo parentId graph1 working
            let emittedRev' =
                prependOps (prependOps emittedRev bundle) replaceOps
            attachNewChildren bundles parentId target graph2 emittedRev'

    let rec private walkParent
        (bundles: Map<NodeId, Op list>)
        (targets: Map<NodeId, ChildNode list>)
        (parentId: NodeId)
        (graph: Graph)
        (emittedRev: Op list)
        =
        let graph1, emittedRev1 =
            match Map.tryFind parentId targets with
            | None -> graph, emittedRev
            | Some target ->
                let existing = existingInTarget graph target
                let graphA, reorderOps = replaceTo parentId graph existing
                attachNewChildren
                    bundles
                    parentId
                    target
                    graphA
                    (prependOps emittedRev reorderOps)
        childrenOf graph1 parentId
        |> List.fold
            (fun (g, e) child ->
                if child.ref = Ownership.Owner then
                    walkParent bundles targets child.id g e
                else
                    g, e)
            (graph1, emittedRev1)

    let private startParents
        (graph: Graph)
        (targets: Map<NodeId, ChildNode list>)
        =
        let parents = targets |> Map.toList |> List.map fst |> Set.ofList
        parents
        |> Set.filter (fun parentId ->
            Map.containsKey parentId graph.nodes
            && match Map.tryFind parentId graph.ownerParentByChild with
               | Some ownerId -> not (Set.contains ownerId parents)
               | None -> true)
        |> Set.toList

    let private targetMap (childReplaces: Op list) =
        childReplaces
        |> List.choose (function
            | Op.Replace(parentId, _, newChildren) ->
                Some(parentId, newChildren)
            | _ -> None)
        |> Map.ofList

    let private rewrite (graph: Graph) (ops: Op list) : Result<Op list, string> =
        let stamps, rest = ops |> List.partition isStamp
        let bundles, others = collectCreates Map.empty [] rest
        let newIds = bundles |> Map.toList |> List.map fst |> Set.ofList
        let childReplaces, prelude =
            others
            |> List.partition (function
                | Op.Replace _ as op -> mentionsNew newIds op
                | _ -> false)
        match applyParse graph prelude with
        | Error err -> Error err
        | Ok afterPrelude ->
            let targets = targetMap childReplaces
            let starts = startParents afterPrelude targets
            let _, attachedRev =
                starts
                |> List.fold
                    (fun (g, e) parentId ->
                        walkParent bundles targets parentId g e)
                    (afterPrelude, [])
            Ok(prelude @ List.rev attachedRev @ stamps)

    /// Ownership-complete chunks: every prefix attaches created nodes.
    let splitOwnershipComplete
        (graph: Graph)
        (ops: Op list)
        : Op list list =
        match ops with
        | [] -> []
        | _ ->
            match rewrite graph ops with
            | Error _ -> split ops
            | Ok rewritten ->
                packComplete Set.empty graph [] [] rewritten
