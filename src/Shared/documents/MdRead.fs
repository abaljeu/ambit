namespace Gambol.Shared

/// RQA: keeps `nodes` off the unqualified field pool so it does not clash with `Graph.nodes`.
[<RequireQualifiedAccess>]
type MdReadResult = {
    documentRootId: NodeId
    nodes: Map<NodeId, Node>
    childMap: Map<NodeId, ChildNode list>
    complement: MdComplement
}

[<RequireQualifiedAccess>]
module MdRead =

    let private headingLevelName (depth: int) = "md-level-" + string depth

    let private structuralNames =
        set [
            "md-head"
            "md-h1"
            "md-level-1"
            "md-level-2"
            "md-level-3"
            "md-level-4"
            "md-level-5"
            "md-level-6"
            "md-list"
            "md-list-star"
            "md-number"
            "md-table"
        ]

    let private hasCssClasses (classes: CssClasses) =
        not (List.isEmpty (CssClass.toList classes))

    let private cssForKind kind writeDepth topHeading =
        match kind with
        | MdLineKind.Head ->
            let level = headingLevelName writeDepth
            let names =
                if topHeading then [ "md-head"; "md-h1"; level ]
                else [ "md-head"; level ]
            CssClass.ofList names
        | MdLineKind.ListItem -> CssClass.ofList [ "md-list" ]
        | MdLineKind.StarItem -> CssClass.ofList [ "md-list-star" ]
        | MdLineKind.NumberItem -> CssClass.ofList [ "md-number" ]
        | MdLineKind.Table -> CssClass.ofList [ "md-table" ]
        | MdLineKind.Plain | MdLineKind.Blank -> CssClass.empty

    let private withStructural kind writeDepth topHeading existing =
        let user =
            CssClass.toList existing
            |> List.filter (fun c -> not (Set.contains c structuralNames))

        let structural = CssClass.toList (cssForKind kind writeDepth topHeading)
        CssClass.ofList (user @ structural)

    let private buildComplement (contextGraph: Graph) (documentRootId: NodeId) =
        let cssClassesByNodeId =
            DocumentPartition.memberNodeIds contextGraph documentRootId
            |> Set.toSeq
            |> Seq.choose (fun nodeId ->
                match Map.tryFind nodeId contextGraph.nodes with
                | Some node when hasCssClasses node.cssClasses -> Some(nodeId, node.cssClasses)
                | _ -> None)
            |> Map.ofSeq

        { cssClassesByNodeId = cssClassesByNodeId }

    let private applyCssClasses
        (complement: MdComplement)
        (nodes: Map<NodeId, Node>)
        (contextGraph: Graph)
        =
        nodes
        |> Map.map (fun nodeId node ->
            let structural =
                CssClass.toList node.cssClasses
                |> List.filter (fun c -> Set.contains c structuralNames)

            let userFrom =
                match Map.tryFind nodeId complement.cssClassesByNodeId with
                | Some classes -> classes
                | None ->
                    match Map.tryFind nodeId contextGraph.nodes with
                    | Some contextNode -> contextNode.cssClasses
                    | None -> CssClass.empty

            let user =
                CssClass.toList userFrom
                |> List.filter (fun c -> not (Set.contains c structuralNames))

            { node with cssClasses = CssClass.ofList (user @ structural) })

    let complementForWrite (graph: Graph) (documentRootId: NodeId) : MdComplement =
        buildComplement graph documentRootId

    let private mergeOwnerNode
        (nodeId: NodeId)
        (text: string)
        (kind: MdLineKind)
        (writeDepth: int)
        (topHeading: bool)
        (parentId: NodeId)
        (nodes: Map<NodeId, Node>)
        (contextGraph: Graph)
        =
        let baseNode =
            match Map.tryFind nodeId nodes, Map.tryFind nodeId contextGraph.nodes with
            | Some node, _ -> node
            | None, Some node -> node
            | None, None ->
                Node.Create(
                    nodeId,
                    text = text,
                    owner = parentId,
                    updateTime = NodeUpdateTime.now ())

        let merged =
            NodeUpdateTime.touch {
                baseNode with
                    text = text
                    owner = parentId
                    cssClasses =
                        withStructural
                            kind
                            writeDepth
                            topHeading
                            baseNode.cssClasses
            }

        Map.add nodeId merged nodes

    let private lacksStructural (node: Node) =
        CssClass.toList node.cssClasses
        |> List.forall (fun name -> not (Set.contains name structuralNames))

    let private tryReusePlain
        (contextGraph: Graph)
        (used: Set<NodeId>)
        (parentId: NodeId)
        (text: string)
        =
        GraphChildren.get contextGraph parentId
        |> List.tryFind (fun child ->
            not (Set.contains child.id used)
            && match Map.tryFind child.id contextGraph.nodes with
               | Some node -> node.text = text && lacksStructural node
               | None -> false)
        |> Option.map (fun child -> child.id)

    type private FoldState = {
        nodes: Map<NodeId, Node>
        childMap: Map<NodeId, ChildNode list>
        stack: (int * NodeId) list
        used: Set<NodeId>
    }

    let private pushNode
        (contextGraph: Graph)
        (state: FoldState)
        (depth: int)
        (kind: MdLineKind)
        (text: string)
        (nodeId: NodeId)
        (writeDepth: int)
        (topHeading: bool)
        =
        let stack' = DocumentOutlineOps.popStack depth state.stack
        let parentId = snd stack'.Head

        let nodes =
            mergeOwnerNode
                nodeId
                text
                kind
                writeDepth
                topHeading
                parentId
                state.nodes
                contextGraph

        let childMap =
            DocumentOutlineOps.prependChild
                parentId
                (ChildNode.owner nodeId)
                state.childMap

        {
            nodes = nodes
            childMap = childMap
            stack = (depth, nodeId) :: stack'
            used = Set.add nodeId state.used
        }

    let private addSentenceTails
        (contextGraph: Graph)
        (state: FoldState)
        (depth: int)
        (tails: string list)
        =
        let rec loop state tails =
            match tails with
            | [] -> state
            | text :: rest ->
                let parentId =
                    snd (DocumentOutlineOps.popStack depth state.stack).Head
                let id =
                    match tryReusePlain contextGraph state.used parentId text with
                    | Some id -> id
                    | None -> NodeId.New()

                let state' =
                    pushNode
                        contextGraph
                        state
                        depth
                        MdLineKind.Plain
                        text
                        id
                        0
                        false

                loop state' rest

        loop state tails

    let private placeFileLine
        (contextGraph: Graph)
        (state: FoldState)
        (line: MdOutline.OutlineLine)
        (nodeId: NodeId)
        =
        let parts = MdOutline.splitLineSentences line.kind line.text |> List.map fst

        let first, tails =
            match parts with
            | head :: rest -> head, rest
            | [] -> line.text, []

        let placed =
            pushNode
                contextGraph
                state
                line.depth
                line.kind
                first
                nodeId
                line.headWriteDepth
                line.topHeading

        let tailDepth =
            if line.topHeading then line.depth else line.depth + 1

        let withTails =
            addSentenceTails contextGraph placed tailDepth tails

        if line.topHeading then
            {
                withTails with
                    stack =
                        withTails.stack
                        |> List.filter (fun (_, id) -> id <> nodeId)
            }
        else
            withTails

    let private placeTableHeader
        (contextGraph: Graph)
        (state: FoldState)
        (line: MdOutline.OutlineLine)
        (nodeId: NodeId)
        =
        let carrierDepth = line.depth - 1
        let opened = DocumentOutlineOps.popStack (carrierDepth + 1) state.stack

        match opened with
        | (depth, _) :: _ when depth = carrierDepth ->
            placeFileLine contextGraph { state with stack = opened } line nodeId
        | _ ->
            let parentId = snd opened.Head

            let carrierId =
                match tryReusePlain contextGraph state.used parentId "" with
                | Some id -> id
                | None -> NodeId.New()

            let withCarrier =
                pushNode
                    contextGraph
                    { state with stack = opened }
                    carrierDepth
                    MdLineKind.Plain
                    ""
                    carrierId
                    0
                    false

            placeFileLine contextGraph withCarrier line nodeId

    let private foldOutline
        (contextGraph: Graph)
        (documentRootId: NodeId)
        (rows: (MdOutline.OutlineLine * NodeId) list)
        =
        let state0 = {
            nodes = contextGraph.nodes
            childMap = contextGraph.nodes |> Map.map (fun _ _ -> [])
            stack = [ (-1, documentRootId) ]
            used = Set.empty
        }

        let rec loop state rows =
            match rows with
            | [] -> state
            | (line: MdOutline.OutlineLine, nodeId) :: rest ->
                let state' =
                    if line.kind = MdLineKind.Table && line.tableHeader then
                        placeTableHeader contextGraph state line nodeId
                    else
                        placeFileLine contextGraph state line nodeId

                loop state' rest

        let state = loop state0 rows
        state.nodes, DocumentOutlineOps.finalizeChildMap state.childMap

    /// Rebuild from aligned rows; kinds come from re-parsing editedText.
    let rebuildFromAligned
        (editedText: string)
        (documentRootId: NodeId)
        (contextGraph: Graph)
        (aligned: (int * string * NodeId option) list)
        : Result<Map<NodeId, Node> * Map<NodeId, ChildNode list>, string> =
        match Map.tryFind documentRootId contextGraph.nodes with
        | None -> Error "document root not found in context graph"
        | Some _ ->
            let outline = MdOutline.parseOutlineLines editedText

            if List.length outline <> List.length aligned then
                Error "aligned row count does not match edited outline"
            else
                let rows =
                    List.map2
                        (fun line (_, _, nodeIdOpt) ->
                            let nodeId =
                                match nodeIdOpt with
                                | Some id -> id
                                | None -> NodeId.New()

                            line, nodeId)
                        outline
                        aligned

                Ok(foldOutline contextGraph documentRootId rows)

    let finishRead
        (documentRootId: NodeId)
        (contextGraph: Graph)
        (nodes: Map<NodeId, Node>)
        (childMap: Map<NodeId, ChildNode list>)
        : MdReadResult =
        let complement = buildComplement contextGraph documentRootId

        {
            MdReadResult.documentRootId = documentRootId
            MdReadResult.nodes = applyCssClasses complement nodes contextGraph
            MdReadResult.childMap = childMap
            MdReadResult.complement = complement
        }

    let private parseCold
        (text: string)
        (documentRootId: NodeId)
        (contextGraph: Graph)
        : Result<Map<NodeId, Node> * Map<NodeId, ChildNode list>, string> =
        match Map.tryFind documentRootId contextGraph.nodes with
        | None -> Error "document root not found in context graph"
        | Some _ ->
            let rows =
                MdOutline.parseOutlineLines text
                |> List.map (fun line -> line, NodeId.New())

            Ok(foldOutline contextGraph documentRootId rows)

    let read
        (text: string)
        (documentRootId: NodeId)
        (contextGraph: Graph)
        : Result<MdReadResult, string> =
        match parseCold text documentRootId contextGraph with
        | Error msg -> Error msg
        | Ok (nodes, childMap) ->
            Ok(finishRead documentRootId contextGraph nodes childMap)

    let writeArtifact
        (graph: Graph)
        (documentRootId: NodeId)
        (previousText: string option)
        : Result<string, string> =
        MdWrite.write
            graph
            documentRootId
            (complementForWrite graph documentRootId)
            previousText

    let writeArtifactWarm
        (diffTexts: OutlineDiffTexts)
        (graph: Graph)
        (documentRootId: NodeId)
        (previousText: string)
        : Result<string, string> =
        MdWrite.writeWarm
            diffTexts
            graph
            documentRootId
            (complementForWrite graph documentRootId)
            previousText
