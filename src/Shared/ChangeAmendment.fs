namespace Gambol.Shared

/// Server-side amendment for recoverable field compare-and-swap collisions.
[<RequireQualifiedAccess>]
module ChangeAmendment =

    [<Literal>]
    let private ambConflictClass = "amb-conflict"

    [<Literal>]
    let private oldTextMismatch = "old text does not match"

    [<Literal>]
    let private oldNameMismatch = "old name does not match"

    [<Literal>]
    let private oldClassesMismatch = "old classes do not match"

    [<Literal>]
    let private oldSpanMismatch = "old span does not match"

    let private ambConflictClasses =
        CssClass.ofList [ ambConflictClass ]

    let private isRecoverableCas (message: string) =
        message = oldTextMismatch
        || message = oldNameMismatch
        || message = oldClassesMismatch
        || message = oldSpanMismatch

    let private isNameConflict (message: string) =
        message.StartsWith "name conflict:"

    let private classSet (classes: CssClasses) =
        classes |> CssClass.toList |> Set.ofList

    let private classesFromSet (items: Set<string>) =
        items |> Set.toList |> CssClass.ofList

    /// Merge class edits against the Actor's common prior when another Change landed first.
    let private mergeClassesFromPrior
        (prior: CssClasses)
        (current: CssClasses)
        (postedNew: CssClasses)
        : CssClasses
        =
        let priorSet = classSet prior
        let postedNewSet = classSet postedNew
        let currentSet = classSet current
        let removes = Set.difference priorSet postedNewSet
        let adds = Set.difference postedNewSet priorSet
        Set.union adds (Set.difference currentSet removes) |> classesFromSet

    let private ambConflictChildOps (graph: Graph) (parentId: NodeId) (conflictText: string) =
        let childId = NodeId.New()
        let current =
            match Map.tryFind parentId graph.nodes with
            | None -> []
            | Some _ -> GraphChildren.get graph parentId
        [ Op.NewNode(childId, conflictText)
          Op.SetClasses(childId, CssClass.empty, ambConflictClasses)
          ChildListWire.replace parentId current [ ChildNode.owner childId ] ]

    let private tryAmendSetText (graph: Graph) (nodeId: NodeId) (message: string) (newText: string) =
        if message <> oldTextMismatch then
            Error message
        else
            match Map.tryFind nodeId graph.nodes with
            | None -> Error "node not found"
            | Some node when node.text = newText -> Ok []
            | Some _ -> Ok (ambConflictChildOps graph nodeId newText)

    let private tryAmendSetName
        (graph: Graph)
        (nodeId: NodeId)
        (message: string)
        (newName: string)
        =
        if message <> oldNameMismatch then
            Error message
        else
            match Map.tryFind nodeId graph.nodes with
            | None -> Error "node not found"
            | Some node ->
                match Filename.tryValue node.name with
                | Some current when current = newName -> Ok []
                | _ -> Ok (ambConflictChildOps graph nodeId newName)

    let private tryAmendSetClasses
        (graph: Graph)
        (nodeId: NodeId)
        (prior: CssClasses)
        (postedNew: CssClasses)
        (message: string)
        =
        if message <> oldClassesMismatch then
            Error message
        else
            match Map.tryFind nodeId graph.nodes with
            | None -> Error "node not found"
            | Some node ->
                let merged =
                    mergeClassesFromPrior prior node.cssClasses postedNew
                if merged = node.cssClasses then
                    Ok []
                else
                    Ok [ Op.SetClasses(nodeId, node.cssClasses, merged) ]

    let private nameLowerOf (node: Node) =
        match node.name with
        | Filename.Ok name -> Some (name.ToLowerInvariant())
        | _ -> None

    /// Owned names this Replace introduces. A partial span treats every new child as new.
    let private introducedOwnedNames
        (graph: Graph)
        (parentId: NodeId)
        (oldChildren: ChildNode list)
        (newChildren: ChildNode list)
        : (NodeId * string) list
        =
        let current = GraphChildren.get graph parentId
        let fullList = oldChildren.Length = current.Length
        let introduced =
            if fullList then
                newChildren
                |> List.filter (fun child ->
                    oldChildren
                    |> List.exists (fun old ->
                        old.id = child.id && old.ref = child.ref)
                    |> not)
            else
                newChildren
        introduced
        |> List.choose (fun child ->
            if Node.childOwnership graph parentId child <> Ownership.Owner then
                None
            else
                Map.tryFind child.id graph.nodes
                |> Option.bind nameLowerOf
                |> Option.map (fun lower -> child.id, lower))

    /// Older TRASH owners of the introduced names. Duplicate introduced names stay a conflict.
    let private trashOccupantIds
        (graph: Graph)
        (incoming: (NodeId * string) list)
        : NodeId list
        =
        let names = incoming |> List.map snd
        if List.isEmpty incoming || names.Length <> (names |> List.distinct).Length then
            []
        else
            incoming
            |> List.choose (fun (id, lower) ->
                match ViewModelDeleteOps.trashNodeWithName graph lower with
                | Some occ when occ <> id -> Some occ
                | _ -> None)
            |> List.distinct

    /// Removal, then the posted append. The append runs after the older Node has left TRASH.
    let private trashNameReplaceOps
        (parentId: NodeId)
        (oldChildren: ChildNode list)
        (newChildren: ChildNode list)
        (incomingIds: Set<NodeId>)
        (dropIds: Set<NodeId>)
        : Op list
        =
        let remaining =
            oldChildren
            |> List.filter (fun child -> not (Set.contains child.id dropIds))
        let kept =
            newChildren
            |> List.filter (fun child ->
                Set.contains child.id incomingIds
                || not (Set.contains child.id dropIds))
        let removal =
            if remaining = oldChildren then []
            else [ ChildListWire.replace parentId oldChildren remaining ]
        let append =
            if kept = remaining then []
            else [ ChildListWire.replace parentId remaining kept ]
        removal @ append

    /// Drop the older TRASH Node, then accept the posted TRASH append.
    let private tryAmendTrashName
        (graph: Graph)
        (parentId: NodeId)
        (oldChildren: ChildNode list)
        (newChildren: ChildNode list)
        (message: string)
        : Result<Op list, string>
        =
        if parentId <> Graph.trashId then
            Error message
        else
            let incoming =
                introducedOwnedNames graph parentId oldChildren newChildren
            let occupants = trashOccupantIds graph incoming
            if List.isEmpty occupants then
                Error message
            else
                let prior, dropIds =
                    ViewModelDeleteOps.trashSubtreeRelease graph occupants
                let replaceOps =
                    trashNameReplaceOps
                        parentId
                        oldChildren
                        newChildren
                        (incoming |> List.map fst |> Set.ofList)
                        dropIds
                if List.isEmpty prior && List.isEmpty replaceOps then
                    Error message
                else
                    Ok (prior @ replaceOps)

    let private tryAmendReplace
        (graph: Graph)
        (parentId: NodeId)
        (anchor: ChildNode list)
        (newList: ChildNode list)
        (message: string)
        =
        if isNameConflict message then
            tryAmendTrashName graph parentId anchor newList message
        elif message <> oldSpanMismatch then
            Error message
        else
            match Map.tryFind parentId graph.nodes with
            | None -> Error "node not found"
            | Some _ ->
                let current = GraphChildren.get graph parentId
                let target = ChildListMerge.resolve anchor current newList
                if target = current then
                    Ok []
                else
                    Ok [ ChildListWire.replace parentId current target ]

    let private tryAmendOp (graph: Graph) (op: Op) (message: string) : Result<Op list, string> =
        match op with
        | Op.SetText(nodeId, _, newText) ->
            tryAmendSetText graph nodeId message newText
        | Op.SetName(nodeId, _, newName) ->
            tryAmendSetName graph nodeId message newName
        | Op.SetClasses(nodeId, prior, postedNew) ->
            tryAmendSetClasses graph nodeId prior postedNew message
        | Op.Replace(parentId, anchor, newList) ->
            tryAmendReplace graph parentId anchor newList message
        | _ -> Error message

    let private buildAmendedOps (ops: Op list) (state: GraphAtEvent) : Result<Op list, string> =
        let rec applyReplacement replacement current acc rest =
            match replacement with
            | [] -> foldOps rest current acc
            | op :: tail ->
                match Op.apply op current with
                | ApplyResult.Invalid (_, msg) -> Error msg
                | ApplyResult.Unchanged next -> applyReplacement tail next acc rest
                | ApplyResult.Changed next -> applyReplacement tail next (acc @ [ op ]) rest

        and foldOps remaining current acc =
            match remaining with
            | [] -> Ok acc
            | op :: rest ->
                match Op.apply op current with
                | ApplyResult.Invalid (_, msg)
                    when isRecoverableCas msg || isNameConflict msg ->
                    match tryAmendOp current.graph op msg with
                    | Error err -> Error err
                    | Ok [] -> foldOps rest current acc
                    | Ok replacement -> applyReplacement replacement current acc rest
                | ApplyResult.Invalid (_, msg) -> Error msg
                | ApplyResult.Unchanged next -> foldOps rest next (acc @ [ op ])
                | ApplyResult.Changed next -> foldOps rest next (acc @ [ op ])

        foldOps ops state []

    let private createdSpecialIds (ops: Op list) =
        ops
        |> List.choose (function
            | Op.NewSpecialNode(id, _, _) -> Some id
            | _ -> None)

    /// A detected file's new node starts Current from NewSpecialNode.
    /// Parse apply marks it Unparsed so the outline parse is not skipped.
    let private writeCreatedUnparsed (ops: Op list) (state: GraphAtEvent) =
        createdSpecialIds ops
        |> List.fold (fun (current: GraphAtEvent) id ->
            match NoticeGraph.writeGraph (Notice.NodeUnparsed id) current.graph with
            | Ok graph -> { current with graph = graph }
            | Error _ -> current)
            state

    let private markCreatedUnparsed
        (commandName: string)
        (ops: Op list)
        (result: ApplyResult)
        =
        match commandName, result with
        | "Parse", ApplyResult.Changed state ->
            ApplyResult.Changed (writeCreatedUnparsed ops state)
        | "Parse", ApplyResult.Unchanged state
            when not (List.isEmpty (createdSpecialIds ops)) ->
            ApplyResult.Changed (writeCreatedUnparsed ops state)
        | _ -> result

    /// Client replay of a forward Parse Change. Undo and Redo skip the mark.
    /// Server applyPosted still keys only on commandName.
    let markForwardParseCreatedUnparsed
        (event: Ev)
        (ops: Op list)
        (result: ApplyResult)
        : ApplyResult =
        match event.body with
        | EventBody.Change _ ->
            markCreatedUnparsed event.commandName ops result
        | _ -> result

    let private applyMarked
        (guardUnparsed: bool)
        (changedVersion: EventId option)
        (ops: Op list)
        (state: GraphAtEvent)
        : ApplyResult * bool * Op list
        =
        match
            ChangeValidation.applyOpsAllowing
                guardUnparsed changedVersion ops state
        with
        | (ApplyResult.Changed _ | ApplyResult.Unchanged _) as ok ->
            ok, false, ops
        | ApplyResult.Invalid (_, msg)
            when isRecoverableCas msg || isNameConflict msg ->
            match buildAmendedOps ops state with
            | Error err -> ApplyResult.Invalid(state, err), false, ops
            | Ok amended when amended = ops ->
                ApplyResult.Invalid(state, msg), false, ops
            | Ok amended ->
                match
                    ChangeValidation.applyOpsAllowing
                        guardUnparsed changedVersion amended state
                with
                | ApplyResult.Invalid _ as err -> err, false, ops
                | ApplyResult.Unchanged _ as unchanged ->
                    unchanged, true, amended
                | ApplyResult.Changed _ as changed -> changed, true, amended
        | ApplyResult.Invalid _ as err ->
            err, false, ops

    /// Apply Ops, amending recoverable field CAS failures instead of rejecting.
    let applyOps (ops: Op list) (state: GraphAtEvent) : ApplyResult * bool * Op list =
        applyMarked true (Some EventId.zero) ops state

    /// Disk parse (`commandName` Parse) applies without writing PersistState.
    /// The normal-change unparsed gate still applies. Mailbox postGraphOnly
    /// uses applyForGraphOnly.
    let applyForCommand
        (changedVersion: EventId)
        (commandName: string)
        (ops: Op list)
        (state: GraphAtEvent)
        : ApplyResult * bool * Op list
        =
        applyMarked
            true
            (Op.persistMarkVersion commandName changedVersion)
            ops
            state

    /// Mailbox postGraphOnly. guardUnparsed is false, so outline ops may
    /// edit an Unparsed document. NodeParsed sets Current after the post.
    let applyForGraphOnly
        (changedVersion: EventId)
        (commandName: string)
        (ops: Op list)
        (state: GraphAtEvent)
        : ApplyResult * bool * Op list
        =
        let result, amended, applied =
            applyMarked
                false
                (Op.persistMarkVersion commandName changedVersion)
                ops
                state
        markCreatedUnparsed commandName ops result, amended, applied

    /// One apply for FileAgent and DbAgent. Pass the posted event id.
    /// Undo and Redo mark at that id the same way a Change does.
    let applyPosted
        (graphOnly: bool)
        (eventId: EventId)
        (event: Ev)
        (ops: Op list)
        (state: GraphAtEvent)
        : ApplyResult * bool * Op list =
        let guard =
            Op.guardsUnparsedForBody (not graphOnly) event.body
        let result, amended, applied =
            applyMarked
                guard
                (Op.persistMarkVersion event.commandName eventId)
                ops
                state
        markCreatedUnparsed event.commandName ops result, amended, applied
