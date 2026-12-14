namespace Gambol.Shared

[<RequireQualifiedAccess>]
type Op =
    | NewNode of nodeId: NodeId * text: string
    | SetText of nodeId: NodeId * oldText: string * newText: string
    | SetClasses of nodeId: NodeId * oldClasses: CssClasses * newClasses: CssClasses
    | Replace of
        parentId: NodeId *
        oldChildren: ChildNode list *
        newChildren: ChildNode list
    | NewSpecialNode of nodeId: NodeId * kind: SpecialKind * name: string
    | SetName of nodeId: NodeId * oldName: string * newName: string
    /// Server disk mtime after persist. `oldTime` is for undo; apply ignores mismatch.
    | SetUpdateTime of nodeId: NodeId * oldTime: System.DateTime * newTime: System.DateTime


type Authority = Authority of string

type ActorResult =
    | ActorSucceeded
    | ActorFailed of string
    | ActorReport of string
    | ActorCancelled
    | ActorQuery of ids: NodeId list

type ActorStart =
    { zoomId: NodeId
      focusId: NodeId
      runDefinitionId: NodeId
      graphIds: NodeId list
      eventId: EventId }

[<RequireQualifiedAccess>]
type LoadSavePath =
    | Git
    | Desk

[<RequireQualifiedAccess>]
type LoadSavePrePick =
    | Plain
    | Git
    | Desk

[<RequireQualifiedAccess>]
type LoadSaveOperation =
    | Load
    | Save

type LoadSaveCommandRequest =
    { operation: LoadSaveOperation
      prePick: LoadSavePrePick
      holdStack: bool
      start: ActorStart }

[<RequireQualifiedAccess>]
type Notice =
    | NodeParsed of nodeId: NodeId
    | NodePersisted of
        nodeId: NodeId *
        persistedVersion: EventId *
        updateTime: System.DateTime
    | NodeUnparsed of nodeId: NodeId
    | NodeUploading of nodeId: NodeId
    | NodeReceived of nodeId: NodeId
    | NodeParsing of nodeId: NodeId
    | NodePersisting of nodeId: NodeId
    | NodeUnpersisted of nodeId: NodeId
    | PersistFailed of nodeId: NodeId * message: string
    | ParseFailed of nodeId: NodeId * message: string
    | ActorStopped of focusId: NodeId * result: ActorResult

type PeerActorName = PeerActorName of string

[<RequireQualifiedAccess>]
type ChangeOrigin =
    | Edit
    | Parse

/// Graph carrier the Actor calls. The pool does not invoke this.
type GraphCarrier = unit -> Graph

type Credential = Credential of string

/// What a function-shaped Actor receives. No Graph or ids bag.
type FunctionRun =
    { getGraph: GraphCarrier
      secret: Credential }

type ActorFunction = FunctionRun -> ActorChanges -> Async<ActorResult>

and ActorChanges =
    { postChanges: Ev list -> Async<Result<unit, string>>
      graphAtEvent: unit -> Async<Result<GraphAtEvent, string>>
      loadNode: NodeId -> Async<Result<EventId, string>>
      postNotice: Notice -> unit
      eventsSince: EventId -> Async<Ev list>
      postGraphOnly: Ev -> Async<Result<unit, string>> }

and [<CustomEquality; NoComparison>] ActorOrder =
    { actor: ActorFunction
      actorNodeId: NodeId
      actorName: string }

    override this.Equals(other: obj) =
        match other with
        | :? ActorOrder as that ->
            this.actorNodeId = that.actorNodeId
            && this.actorName = that.actorName
        | _ -> false

    override this.GetHashCode() =
        hash (this.actorNodeId, this.actorName)

and [<RequireQualifiedAccess>] Order =
    | Change of ops: Op list * origin: ChangeOrigin
    | Undo of target: EventId * ops: Op list
    | Redo of target: EventId * ops: Op list
    | ClientRequestActor of ActorStart
    | StartActor of ActorOrder
    | Load of nodeId: NodeId
    | CancelActor of actorNodeId: NodeId

and [<RequireQualifiedAccess>] EventBody =
    | Order of Order
    | Notice of Notice

and Ev =
    { id: EventId
      submissionId: System.Guid
      authority: Authority
      commandName: string
      body: EventBody }

and GraphAtEvent =
    { graph: Graph
      eventId: EventId }

[<RequireQualifiedAccess>]
module EventBody =
    let Change (ops: Op list) : EventBody =
        EventBody.Order(Order.Change(ops, ChangeOrigin.Edit))

    let (|Change|_|) (body: EventBody) =
        match body with
        | EventBody.Order (Order.Change (ops, _)) -> Some ops
        | _ -> None

    let Undo (target: EventId, ops: Op list) : EventBody =
        EventBody.Order(Order.Undo(target, ops))

    let (|Undo|_|) (body: EventBody) =
        match body with
        | EventBody.Order (Order.Undo (target, ops)) ->
            Some(target, ops)
        | _ -> None

    let Redo (target: EventId, ops: Op list) : EventBody =
        EventBody.Order(Order.Redo(target, ops))

    let (|Redo|_|) (body: EventBody) =
        match body with
        | EventBody.Order (Order.Redo (target, ops)) ->
            Some(target, ops)
        | _ -> None

    let Load (nodeId: NodeId) : EventBody =
        EventBody.Order(Order.Load nodeId)

    let (|Load|_|) (body: EventBody) =
        match body with
        | EventBody.Order (Order.Load nodeId) -> Some nodeId
        | _ -> None

    let ActorStart (request: ActorStart) : EventBody =
        EventBody.Order(Order.ClientRequestActor request)

    let (|ActorStart|_|) (body: EventBody) =
        match body with
        | EventBody.Order (Order.ClientRequestActor request) ->
            Some request
        | _ -> None

    let Cancel (focusId: NodeId) : EventBody =
        EventBody.Order(Order.CancelActor focusId)

    let (|Cancel|_|) (body: EventBody) =
        match body with
        | EventBody.Order (Order.CancelActor focusId) -> Some focusId
        | _ -> None

    let ActorStop (focusId: NodeId, result: ActorResult) : EventBody =
        EventBody.Notice(Notice.ActorStopped(focusId, result))

    let (|ActorStop|_|) (body: EventBody) =
        match body with
        | EventBody.Notice (Notice.ActorStopped (focusId, result)) ->
            Some(focusId, result)
        | _ -> None

[<RequireQualifiedAccess>]
type ApplyResult =
    | Changed of GraphAtEvent
    | Unchanged of GraphAtEvent
    | Invalid of GraphAtEvent * string


[<RequireQualifiedAccess>]
module Op =
    [<Literal>]
    let private unparsedDocumentError =
        "operation cannot modify an unparsed document; parse it first"

    [<Literal>]
    let private reservedPathError =
        "owned artifact path contains a reserved system name"

    let private fromGraphResult (state: GraphAtEvent) (result: Result<Graph, string>) : ApplyResult =
        match result with
        | Ok graph -> ApplyResult.Changed { state with graph = graph }
        | Error msg -> ApplyResult.Invalid(state, msg)

    let private fromGraphResultUnchanged (state: GraphAtEvent) (result: Result<Graph, string>) : ApplyResult =
        match result with
        | Ok graph -> ApplyResult.Changed { state with graph = graph }
        | Error msg -> ApplyResult.Invalid(state, msg)

    let private ownedChildIds (graph: Graph) (parentId: NodeId) children =
        children
        |> List.choose (fun child ->
            if Node.childOwnership graph parentId child = Ownership.Owner then
                Some child.id
            else
                None)

    /// Node ids whose ownership facts this op can flip (Owner edges added/removed,
    /// or a newly introduced node). Replace parent is excluded: being the edit site
    /// does not change the parent's own owner-occurrence / chain; placement and
    /// artifact-name checks for that parent run separately in validateOwnershipForOps.
    let involvedNodeIds (graph: Graph) (op: Op) : NodeId list =
        match op with
        | Op.NewNode(nodeId, _)
        | Op.NewSpecialNode(nodeId, _, _) ->
            if Map.containsKey nodeId graph.nodes then [ nodeId ] else []
        | Op.SetText(nodeId, _, _)
        | Op.SetClasses(nodeId, _, _)
        | Op.SetName(nodeId, _, _)
        | Op.SetUpdateTime(nodeId, _, _) -> [ nodeId ]
        | Op.Replace(parentId, oldChildren, newChildren) ->
            ownedChildIds graph parentId (oldChildren @ newChildren)

    let private isCurrentDocumentRoot (graph: Graph) (nodeId: NodeId) : bool =
        match Map.tryFind nodeId graph.nodes with
        | Some node ->
            DocumentPartition.isDocumentRootNode graph nodeId
            && Node.documentStateEnum node = Current
        | None -> false

    let private ownedAreDocumentRoots graph parentId children =
        children
        |> List.forall (fun child ->
            Node.childOwnership graph parentId child <> Ownership.Owner
            || DocumentPartition.isDocumentRootNode graph child.id)

    let private replaceIsBlocked graph parentId oldChildren newChildren =
        let blocked id =
            DocumentPartition.isMemberOfInaccessibleDocument graph id
        let shell =
            match Map.tryFind parentId graph.nodes with
            | Some { kind = Special(Directory | Workspace); documentState = ds }
                when DocumentState.toLegacy ds = Unparsed -> true
            | _ -> false
        let stub =
            shell
            && ownedAreDocumentRoots graph parentId oldChildren
            && ownedAreDocumentRoots graph parentId newChildren
        let parentBlocked =
            not (isCurrentDocumentRoot graph parentId)
            && not stub
            && blocked parentId
        let touched =
            oldChildren @ newChildren
            |> List.exists (fun child ->
                Node.childOwnership graph parentId child = Ownership.Owner
                && blocked child.id
                && not (DocumentPartition.isDocumentRootNode graph child.id))
        parentBlocked || touched

    /// Inaccessible document membership blocks content edits. Structural Replace is allowed
    /// when relocating an inaccessible document root as an opaque unit under a
    /// Current parent (Move Up/Down, Move Selection to Start/End, indent).
    /// Replace that mutates inside an Unparsed document remains blocked, with
    /// two exceptions: Replace under a Current document root (nested parse while
    /// an enclosing Directory/Workspace is Unparsed), and attaching/detaching
    /// document-root stubs under an Unparsed Directory/Workspace shell.
    let private isBlockedByInaccessibleDocument (op: Op) (graph: Graph) : bool =
        match op with
        | Op.SetUpdateTime _ ->
            // Download stamp alignment and persist tails only touch mtime metadata;
            // they must not require the document to be parsed first.
            false
        | Op.NewSpecialNode _ ->
            // Create and undo introduce or remove the special node. They are not
            // an edit inside an Unparsed document.
            false
        | Op.Replace(parentId, oldChildren, newChildren) ->
            replaceIsBlocked graph parentId oldChildren newChildren
        | _ ->
            involvedNodeIds graph op
            |> List.distinct
            |> List.exists (fun id ->
                DocumentPartition.isMemberOfInaccessibleDocument graph id)

    /// `makeNode` runs only when the id is absent. `Node.Create` stamps
    /// `updateTime` inside that call.
    let private addDetachedWhenAbsent
        (nodeId: NodeId)
        (makeNode: unit -> Node)
        (state: GraphAtEvent)
        : ApplyResult
        =
        if Map.containsKey nodeId state.graph.nodes then
            ApplyResult.Unchanged state
        else
            ApplyResult.Changed
                { state with
                      graph = Graph.addDetachedNode (makeNode ()) state.graph }

    let private applyNewNode
        (nodeId: NodeId)
        (text: string)
        (state: GraphAtEvent)
        : ApplyResult
        =
        if nodeId = Graph.rootId then
            ApplyResult.Invalid(state, "cannot NewNode with canonical root id")
        else
            addDetachedWhenAbsent
                nodeId
                (fun () ->
                    Node.Create(nodeId, text = text, updateTime = NodeUpdateTime.now ()))
                state

    let private applyNewSpecialNode
        (nodeId: NodeId)
        (kind: SpecialKind)
        (name: string)
        (state: GraphAtEvent)
        : ApplyResult
        =
        if Graph.isCanonicalNode nodeId then
            ApplyResult.Invalid(state, "cannot NewSpecialNode with canonical id")
        elif kind = Workspaces then
            ApplyResult.Invalid(state, "cannot NewSpecialNode with system-only kind")
        elif Filename.isReservedSystemName name then
            ApplyResult.Invalid(state, "reserved system name for NewSpecialNode")
        else
            match Filename.create name with
            | Filename.Empty | Filename.Invalid _ ->
                ApplyResult.Invalid(state, "invalid filename for NewSpecialNode")
            | Filename.Ok _ ->
                addDetachedWhenAbsent
                    nodeId
                    (fun () ->
                        Node.Create(
                            nodeId,
                            text = name,
                            name = Filename.Ok name,
                            kind = Special kind,
                            documentState = Current,
                            updateTime = NodeUpdateTime.now ()))
                    state

    let private applyReplace
        (changedVersion: EventId option)
        (parentId: NodeId)
        (oldChildren: ChildNode list)
        (newChildren: ChildNode list)
        (state: GraphAtEvent)
        : ApplyResult
        =
        match
            GraphMutate.replace
                changedVersion parentId 0 oldChildren newChildren state.graph
        with
        | Error msg -> ApplyResult.Invalid(state, msg)
        | Ok graph ->
            let isInvalidOwner child =
                Node.childOwnership graph parentId child = Ownership.Owner
                && DocumentPartition.ownedSubtreeHasReservedArtifactPath
                    graph Set.empty child.id
            if List.exists isInvalidOwner newChildren then
                ApplyResult.Invalid(state, reservedPathError)
            else
                ApplyResult.Changed { state with graph = graph }

    let private applySetUpdateTime
        (nodeId: NodeId)
        (newTime: System.DateTime)
        (state: GraphAtEvent)
        : ApplyResult
        =
        match Map.tryFind nodeId state.graph.nodes with
        | None -> ApplyResult.Invalid(state, "node not found")
        | Some node ->
            let stamped = NodeUpdateTime.withStamp newTime node
            if stamped.updateTime = node.updateTime then
                ApplyResult.Unchanged state
            else
                ApplyResult.Changed
                    { state with
                        graph =
                            { state.graph with
                                nodes = Map.add nodeId stamped state.graph.nodes } }

    let private applyAllowed
        (changedVersion: EventId option)
        (op: Op)
        (state: GraphAtEvent)
        : ApplyResult
        =
        match op with
        | Op.NewNode(nodeId, text) ->
            applyNewNode nodeId text state
        | Op.SetText(nodeId, oldText, newText) ->
            GraphMutate.setText changedVersion nodeId oldText newText state.graph
            |> fromGraphResult state
        | Op.SetClasses(nodeId, oldClasses, newClasses) ->
            GraphMutate.setClasses
                changedVersion nodeId oldClasses newClasses state.graph
            |> fromGraphResult state
        | Op.Replace(parentId, oldChildren, newChildren) ->
            applyReplace changedVersion parentId oldChildren newChildren state
        | Op.NewSpecialNode(nodeId, kind, name) ->
            applyNewSpecialNode nodeId kind name state
        | Op.SetName(nodeId, oldName, newName) ->
            GraphMutate.setName changedVersion nodeId oldName newName state.graph
            |> fromGraphResult state
        | Op.SetUpdateTime(nodeId, _oldTime, newTime) ->
            applySetUpdateTime nodeId newTime state

    /// Disk parse posts commandName "Parse" and must not write PersistState.
    let internal marksOwningPersist (commandName: string) =
        commandName <> "Parse"
    let internal persistMarkVersion
        (commandName: string)
        (eventId: EventId)
        : EventId option =
        if marksOwningPersist commandName then Some eventId else None
    let internal guardsUnparsedDocument (commandName: string) =
        commandName <> "Parse"

    /// Undo and Redo stay open in an Unparsed or PullingFile document.
    /// Other bodies keep baseGate.
    let internal guardsUnparsedForBody
        (baseGate: bool)
        (body: EventBody)
        : bool =
        match body with
        | EventBody.Undo _
        | EventBody.Redo _ -> false
        | _ -> baseGate

    /// Command-name gate, with Undo and Redo left open.
    let internal guardsUnparsedForEvent (event: Ev) : bool =
        guardsUnparsedForBody
            (guardsUnparsedDocument event.commandName)
            event.body

    /// Graph-only post passes guardUnparsed false. Outline ops may edit an
    /// Unparsed document. Every other apply keeps the strict gate.
    let private blockedForApply guardUnparsed op graph =
        guardUnparsed && isBlockedByInaccessibleDocument op graph

    let private inaccessibleOwnerWord (node: Node) =
        match node.kind with
        | Special Directory -> Some "directory"
        | Special Workspace -> Some "workspace"
        | _ -> None

    let private isInaccessibleDocument (node: Node) =
        match Node.documentStateEnum node with
        | Unparsed | PullingFile -> true
        | _ -> false

    let private owningDocumentMessage (graph: Graph) (rootId: NodeId) =
        match Map.tryFind rootId graph.nodes with
        | Some node when isInaccessibleDocument node ->
            match inaccessibleOwnerWord node, Filename.tryValue node.name with
            | Some word, Some name ->
                Some $"the owning {word} {name} is unparsed; parse it first"
            | _ -> None
        | _ -> None

    /// Every containing document root for the op sites. Distinct from
    /// DocumentPartition.containingDocumentRootIds, which takes one Node id.
    let private containingDocumentRootIdsForOp (graph: Graph) (op: Op) =
        let siteIds =
            match op with
            | Op.Replace(parentId, oldChildren, newChildren) ->
                parentId :: ownedChildIds graph parentId (oldChildren @ newChildren)
            | _ -> involvedNodeIds graph op
        siteIds
        |> List.collect (DocumentPartition.containingDocumentRootIds graph)
        |> List.distinct

    let private unparsedBlockMessage (graph: Graph) (op: Op) =
        let preferred =
            match op with
            | Op.Replace(parentId, _, _) ->
                owningDocumentMessage graph parentId
            | _ -> None
        match preferred with
        | Some message -> message
        | None ->
            containingDocumentRootIdsForOp graph op
            |> List.tryPick (owningDocumentMessage graph)
            |> Option.defaultValue unparsedDocumentError

    let internal applyAllowing guardUnparsed changedVersion op state =
        if blockedForApply guardUnparsed op state.graph then
            ApplyResult.Invalid(state, unparsedBlockMessage state.graph op)
        else
            applyAllowed changedVersion op state

    let apply (op: Op) (state: GraphAtEvent) : ApplyResult =
        applyAllowing true (Some EventId.zero) op state

    let internal applyAllAllowing guardUnparsed changedVersion ops state =
        let step (accState, hasChanged) op =
            match applyAllowing guardUnparsed changedVersion op accState with
            | ApplyResult.Invalid _ as err -> Error err
            | ApplyResult.Unchanged s' -> Ok(s', hasChanged)
            | ApplyResult.Changed s' -> Ok(s', true)

        let result =
            ops
            |> List.fold
                (fun acc op ->
                    match acc with
                    | Error err -> Error err
                    | Ok(s, changed) -> step (s, changed) op)
                (Ok(state, false))

        match result with
        | Error(ApplyResult.Invalid(_, message)) ->
            ApplyResult.Invalid(state, message)
        | Error err -> err
        | Ok(s, false) -> ApplyResult.Unchanged s
        | Ok(s, true) -> ApplyResult.Changed s

    let applyAll (ops: Op list) (state: GraphAtEvent) : ApplyResult =
        applyAllAllowing true (Some EventId.zero) ops state

    let invert (op: Op) : Op =
        match op with
        | Op.NewNode(id, text) -> Op.NewNode(id, text)
        | Op.SetText(id, old, new_) -> Op.SetText(id, new_, old)
        | Op.SetClasses(id, old, new_) -> Op.SetClasses(id, new_, old)
        | Op.Replace(parentId, oldChildren, newChildren) ->
            Op.Replace(parentId, newChildren, oldChildren)
        | Op.NewSpecialNode(id, kind, name) -> Op.NewSpecialNode(id, kind, name)
        | Op.SetName(id, old, new_) -> Op.SetName(id, new_, old)
        | Op.SetUpdateTime(id, old, new_) -> Op.SetUpdateTime(id, new_, old)

    let invertAll (ops: Op list) : Op list =
        let retainReversible =
            function
            | Op.NewNode _
            | Op.NewSpecialNode _ -> None
            | op -> Some(invert op)

        ops |> List.rev |> List.choose retainReversible

    let private undoAllowed (op: Op) (state: GraphAtEvent) : ApplyResult =
        match op with
        | Op.NewNode(nodeId, _) ->
            let nodes = state.graph.nodes |> Map.remove nodeId
            let childMap = state.graph.childMap |> Map.remove nodeId
            ApplyResult.Changed
                { state with
                    graph = Graph.fromNodes state.graph.root nodes childMap }
        | Op.SetText(nodeId, oldText, newText) ->
            Graph.setText nodeId newText oldText state.graph
            |> fromGraphResult state
        | Op.SetClasses(nodeId, oldClasses, newClasses) ->
            Graph.setClasses nodeId newClasses oldClasses state.graph
            |> fromGraphResult state
        | Op.Replace(parentId, oldChildren, newChildren) ->
            // Inverse: swap old/new to restore
            Graph.replace parentId 0 newChildren oldChildren state.graph
            |> fromGraphResult state
        | Op.NewSpecialNode(nodeId, _, _) ->
            let nodes = state.graph.nodes |> Map.remove nodeId
            let childMap = state.graph.childMap |> Map.remove nodeId
            ApplyResult.Changed
                { state with
                    graph = Graph.fromNodes state.graph.root nodes childMap }
        | Op.SetName(nodeId, oldName, newName) ->
            Graph.setName nodeId newName oldName state.graph
            |> fromGraphResult state
        | Op.SetUpdateTime(nodeId, oldTime, _newTime) ->
            match Map.tryFind nodeId state.graph.nodes with
            | None -> ApplyResult.Invalid(state, "node not found")
            | Some node ->
                let restored = NodeUpdateTime.withStamp oldTime node
                if restored.updateTime = node.updateTime then
                    ApplyResult.Unchanged state
                else
                    ApplyResult.Changed
                        { state with
                            graph =
                                { state.graph with
                                    nodes = Map.add nodeId restored state.graph.nodes } }

    /// Restore the prior value in any document state.
    let undo (op: Op) (state: GraphAtEvent) : ApplyResult =
        undoAllowed op state

[<RequireQualifiedAccess>]
module Ev =
    let id (event: Ev) : EventId = event.id

    let authority (event: Ev) : Authority = event.authority

    let ops (event: Ev) : Op list option =
        match event.body with
        | EventBody.Undo(_, ops)
        | EventBody.Redo(_, ops) -> Some ops
        | EventBody.Notice _ -> None
        | EventBody.Change ops -> Some ops
        | EventBody.Order _ -> None

    let withOps (event: Ev) (ops: Op list) : Ev =
        match event.body with
        | EventBody.Order (Order.Change(_, origin)) ->
            { event with
                body = EventBody.Order(Order.Change(ops, origin)) }
        | EventBody.Undo(target, _) ->
            { event with body = EventBody.Undo(target, ops) }
        | EventBody.Redo(target, _) ->
            { event with body = EventBody.Redo(target, ops) }
        | EventBody.Notice _ -> event
        | EventBody.Order _ -> event

    let isAction (event: Ev) : bool = ops event |> Option.isSome

    /// An append with no ops sets the live event id. Ops keep the id from apply.
    let withLiveIdWhenNoOps (state: GraphAtEvent) (event: Ev) : GraphAtEvent =
        match ops event with
        | None -> { state with eventId = event.id }
        | Some _ -> state

    let target (event: Ev) : EventId option =
        match event.body with
        | EventBody.Undo(target, _)
        | EventBody.Redo(target, _) -> Some target
        | EventBody.Notice _ -> None
        | EventBody.Order _ -> None

    let inverseOps (event: Ev) : Op list option =
        ops event |> Option.map Op.invertAll

    let fromJson
        eventId
        submissionId
        authority
        commandName
        body
        : Ev =
        { id = EventId.fromJson eventId
          submissionId = submissionId
          authority = authority
          commandName = commandName
          body = body }

    let toJson (event: Ev) =
        EventId.toJson event.id,
        event.submissionId,
        event.authority,
        event.commandName,
        event.body

    /// Enum a Notice writes. Graph.setDocumentState applies it.
    let internal documentStateFromNotice (notice: Notice) =
        match notice with
        | Notice.NodeUploading nodeId -> Some(nodeId, PullingFile)
        | Notice.NodeReceived nodeId
        | Notice.NodeUnparsed nodeId -> Some(nodeId, Unparsed)
        | Notice.NodeParsed nodeId -> Some(nodeId, Current)
        | Notice.NodeParsing _
        | Notice.NodePersisting _
        | Notice.NodeUnpersisted _
        | Notice.PersistFailed _
        | Notice.ParseFailed _
        | Notice.NodePersisted _
        | Notice.ActorStopped _ -> None

    let private applyNotice (notice: Notice) (state: GraphAtEvent) : ApplyResult =
        match documentStateFromNotice notice with
        | None -> ApplyResult.Unchanged state
        | Some(nodeId, newState) ->
            match Graph.setDocumentState nodeId newState state.graph with
            | Ok graph -> ApplyResult.Changed { state with graph = graph }
            | Error msg -> ApplyResult.Invalid(state, msg)

    let apply (event: Ev) (state: GraphAtEvent) : ApplyResult =
        match event.body with
        | EventBody.Notice notice -> applyNotice notice state
        | _ ->
            match ops event with
            | None -> ApplyResult.Unchanged state
            | Some opList ->
                Op.applyAllAllowing
                    (Op.guardsUnparsedForEvent event)
                    (Op.persistMarkVersion event.commandName event.id)
                    opList
                    state
