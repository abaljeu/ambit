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

    [<Literal>]
    let private oldSpanOutOfBounds = "old span out of bounds"

    let private isSpanMismatch (message: string) =
        message = oldSpanMismatch || message = oldSpanOutOfBounds

    let private ambConflictClasses =
        CssClass.ofList [ ambConflictClass ]

    let private isRecoverableCas (message: string) =
        message = oldTextMismatch
        || message = oldNameMismatch
        || message = oldClassesMismatch
        || isSpanMismatch message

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

    type private ReplaceSpan =
        { parentId: NodeId
          anchor: ChildNode list
          newList: ChildNode list }

    let private hasUniqueNames (items: (NodeId * string) list) : bool =
        let names = items |> List.map snd
        names.Length = (names |> List.distinct).Length

    /// Older TRASH owners colliding with direct incoming names or incoming Normal-owned artifacts.
    let private incomingTrashOccupants
        (graph: Graph)
        (intentAdds: ChildNode list)
        : NodeId list
        =
        let direct = GraphQuery.ownedLowerNamesOf graph Graph.trashId intentAdds
        let artifacts =
            GraphQuery.introducedOwnedArtifacts graph Graph.trashId intentAdds
        if (List.isEmpty direct && List.isEmpty artifacts)
           || not (hasUniqueNames direct)
           || not (hasUniqueNames artifacts) then
            []
        else
            let excludedIds =
                (intentAdds |> List.map (fun c -> c.id))
                @ (direct |> List.map fst)
                @ (artifacts |> List.map fst)
                |> Set.ofList
            (direct @ artifacts)
            |> List.map snd
            |> List.distinct
            |> List.collect (ViewModelDeleteOps.trashNodesWithName graph)
            |> List.filter (fun occ -> not (Set.contains occ excludedIds))
            |> List.distinct

    /// Removal from server Children, then the incoming append.
    let private trashPurgeAndAppendOps
        (current: ChildNode list)
        (intentAdds: ChildNode list)
        (removeIds: Set<NodeId>)
        : Op list
        =
        let remaining =
            current
            |> List.filter (fun child -> not (Set.contains child.id removeIds))
        let freshAdds =
            intentAdds
            |> List.filter (fun add ->
                not (
                    remaining
                    |> List.exists (fun r -> r.id = add.id && r.ref = add.ref)))
        let kept = remaining @ freshAdds
        let removal =
            if remaining = current then []
            else [ ChildListWire.replace Graph.trashId current remaining ]
        let append =
            if kept = remaining then []
            else [ ChildListWire.replace Graph.trashId remaining kept ]
        removal @ append

    let private resolveSpanMerge
        (graph: Graph)
        (span: ReplaceSpan)
        : Result<Op list, string>
        =
        match Map.tryFind span.parentId graph.nodes with
        | None -> Error "node not found"
        | Some _ ->
            let current = GraphChildren.get graph span.parentId
            let target = ChildListMerge.resolve span.anchor current span.newList
            if target = current then
                Ok []
            else
                Ok [ ChildListWire.replace span.parentId current target ]

    type private TrashReplacePlan =
        { current: ChildNode list
          intentRemoves: ChildNode list
          intentAdds: ChildNode list
          occupants: NodeId list }

    let private trashReleaseAndAppend
        (graph: Graph)
        (plan: TrashReplacePlan)
        (message: string)
        : Result<Op list, string>
        =
        let prior, dropIds =
            ViewModelDeleteOps.trashSubtreeRelease graph plan.occupants
        let removeIds =
            plan.intentRemoves
            |> List.map (fun c -> c.id)
            |> Set.ofList
            |> Set.union dropIds
        let replaceOps =
            trashPurgeAndAppendOps plan.current plan.intentAdds removeIds
        if List.isEmpty prior && List.isEmpty replaceOps then
            Error message
        else
            Ok (prior @ replaceOps)

    /// Drop colliding older TRASH Nodes against server Children, or merge non-colliding spans.
    let private tryAmendTrashReplace
        (graph: Graph)
        (span: ReplaceSpan)
        (message: string)
        : Result<Op list, string>
        =
        match Map.tryFind Graph.trashId graph.nodes with
        | None -> Error "node not found"
        | Some _ ->
            let current = GraphChildren.get graph Graph.trashId
            let intentRemoves, intentAdds =
                ChildListMerge.diff span.anchor span.newList
            let occupants = incomingTrashOccupants graph intentAdds
            if List.isEmpty occupants then
                if span.anchor <> current then resolveSpanMerge graph span
                else Error message
            else
                let plan =
                    { current = current
                      intentRemoves = intentRemoves
                      intentAdds = intentAdds
                      occupants = occupants }
                trashReleaseAndAppend graph plan message

    let private tryAmendReplace
        (graph: Graph)
        (span: ReplaceSpan)
        (message: string)
        =
        if span.parentId = Graph.trashId
           && (isNameConflict message || isSpanMismatch message) then
            tryAmendTrashReplace graph span message
        elif isSpanMismatch message then
            resolveSpanMerge graph span
        else
            Error message

    let private tryAmendOp (graph: Graph) (op: Op) (message: string) : Result<Op list, string> =
        match op with
        | Op.SetText(nodeId, _, newText) ->
            tryAmendSetText graph nodeId message newText
        | Op.SetName(nodeId, _, newName) ->
            tryAmendSetName graph nodeId message newName
        | Op.SetClasses(nodeId, prior, postedNew) ->
            tryAmendSetClasses graph nodeId prior postedNew message
        | Op.Replace(parentId, anchor, newList) ->
            let span =
                { parentId = parentId
                  anchor = anchor
                  newList = newList }
            tryAmendReplace graph span message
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
