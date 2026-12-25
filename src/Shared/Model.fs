namespace Gambol.Shared

open System

[<Struct>]
type NodeId =
    | NodeId of Guid

    member this.Value =
        let (NodeId value) = this
        value

    /// Last 8 chars of `Guid.ToString()` (compact id suffix for messages).
    static member GuidTail8 (guid: Guid) : string =
        let s = guid.ToString()
        if s.Length >= 8 then s.Substring(s.Length - 8) else s

    static member New() = NodeId(Guid.NewGuid())

type Ownership =
    | Ref
    | Owner

// For each id:NodeId exactly one will have ref: Owner.
type ChildNode =
    { ref: Ownership
      id: NodeId }

    static member owner (id: NodeId) : ChildNode =
        { ref = Ownership.Owner; id = id }

    static member reference (id: NodeId) : ChildNode =
        { ref = Ownership.Ref; id = id }

    static member ofOwnership (ownership: Ownership) (id: NodeId) : ChildNode =
        { ref = ownership; id = id }

    static member owners (ids: NodeId list) : ChildNode list =
        ids |> List.map ChildNode.owner

    static member New() : ChildNode =
        ChildNode.owner (NodeId.New())


type SpecialKind =
    | Workspaces
    | Workspace
    | Directory
    | File

type NodeKind =
    | Normal
    | Special of SpecialKind

[<RequireQualifiedAccess>]
module NodeKind =
    /// File, Directory, or named Workspace (artifact on disk).
    let artifact (kind: NodeKind) : bool =
        match kind with
        | Special (File | Directory | Workspace) -> true
        | _ -> false

    /// Workspace or Directory (can own nested artifacts).
    let container (kind: NodeKind) : bool =
        match kind with
        | Special (Workspace | Directory) -> true
        | _ -> false


type DocumentStateEnum =
    | Current
    | Unparsed
    | PullingFile

/// Disk object converted to Graph. Independent of Persisted | Unpersisted.
[<RequireQualifiedAccess>]
type ParseState =
    | Parsed
    | Unparsed

/// Graph converted to disk. Independent of Parsed | Unparsed.
[<RequireQualifiedAccess>]
type PersistState =
    | Persisted
    | Unpersisted

type DocumentState =
    { parseState: ParseState
      persistState: PersistState
      pullingFile: bool 
      persistedVersion: EventId
      changedVersion: EventId }

[<RequireQualifiedAccess>]
module DocumentState =
    let fromParts
        (parseState: ParseState)
        (persistState: PersistState)
        (legacy: DocumentStateEnum)
        : DocumentState =
        { parseState = parseState
          persistState = persistState
          pullingFile = legacy = PullingFile 
          persistedVersion = EventId.zero
          changedVersion = EventId.zero }

    let toLegacy (state: DocumentState) : DocumentStateEnum =
        if state.pullingFile then PullingFile
        elif state.parseState = ParseState.Unparsed then Unparsed
        else Current

    /// Persisted when already Persisted, or when the written version
    /// has reached changedVersion. An older write stays Unpersisted.
    let persistStateForWritten
        (document: DocumentState)
        (written: EventId)
        : PersistState =
        let caughtUp =
            EventId.value written
            >= EventId.value document.changedVersion
        match document.persistState with
        | PersistState.Persisted -> PersistState.Persisted
        | PersistState.Unpersisted when caughtUp ->
            PersistState.Persisted
        | PersistState.Unpersisted -> PersistState.Unpersisted

type DocumentState with
    member this.AsEnum = DocumentState.toLegacy this

[<RequireQualifiedAccess>]
module ParseState =
    /// Mikado mirror of DocumentState. PullingFile has no Parsed pole.
    let ofDocumentState (state: DocumentStateEnum) : ParseState =
        match state with
        | Current -> ParseState.Parsed
        | Unparsed
        | PullingFile -> ParseState.Unparsed

    /// Inverse of the Current | Unparsed poles. PullingFile stays on DocumentState.
    let toDocumentState (state: ParseState) : DocumentStateEnum =
        match state with
        | ParseState.Parsed -> Current
        | ParseState.Unparsed -> Unparsed

/// Derived from `Graph.childMap`: absent key = Unloaded; present key = Loaded.
type ChildrenStatus =
    | Unloaded
    | Loaded

type Node =
    { id         : NodeId
      text       : string
      name       : Filename
      cssClasses : CssClasses
      owner      : NodeId
      kind       : NodeKind
      documentState : DocumentState
      /// Mutation time via `touch`; after server persist, artifact disk mtime.
      updateTime : DateTime
      /// Live lock-present. History and SQL omit this field.
      lockPresent : bool }


[<RequireQualifiedAccess>]
module NodeUpdateTime =
    /// Canonical nodes and JSON without `updateTime`.
    /// UTC kind so `toDbPrecision` does not shift through PostgreSQL `timestamptz`.
    let missing = DateTime(0L, DateTimeKind.Utc)

    /// PostgreSQL `timestamptz` stores microseconds; align before DB round-trip.
    let private ticksPerMicrosecond = 10L

    let toDbPrecision (time: DateTime) : DateTime =
        let utc =
            match time.Kind with
            | DateTimeKind.Utc -> time
            | DateTimeKind.Local -> time.ToUniversalTime()
            | DateTimeKind.Unspecified ->
                // PostgreSQL `timestamptz` via Npgsql/Dapper: UTC clock, Unspecified kind.
                DateTime.SpecifyKind(time, DateTimeKind.Utc)
            | _ -> time.ToUniversalTime()
        DateTime(utc.Ticks - utc.Ticks % ticksPerMicrosecond, DateTimeKind.Utc)

    let now () = DateTime.UtcNow |> toDbPrecision

    let touch (node: Node) : Node = { node with updateTime = now () }

    /// After server persist, artifact `updateTime` is the DataDir file mtime.
    /// Between edits, `touch` sets mutation time (FileSyncIndicator "edited").
    let withStamp (time: DateTime) (node: Node) : Node =
        { node with updateTime = toDbPrecision time }


type Node with
    member this.parseState = this.documentState.parseState
    member this.persistState = this.documentState.persistState

    /// Build a node; omit fields to use defaults (empty text/name/classes,
    /// owner = root Guid.Empty, kind = Normal, updateTime = missing,
    /// lockPresent = false). Child lists live on `Graph.childMap`.
    static member Create
        (
            id: NodeId,
            ?text: string,
            ?name: Filename,
            ?cssClasses: CssClasses,
            ?owner: NodeId,
            ?kind: NodeKind,
            ?documentState: DocumentStateEnum,
            ?parseState: ParseState,
            ?persistState: PersistState,
            ?updateTime: DateTime,
            ?lockPresent: bool
        ) : Node =
        let legacy = defaultArg documentState Current
        let parseState =
            defaultArg parseState (ParseState.ofDocumentState legacy)
        let persistState = defaultArg persistState PersistState.Persisted
        { id = id
          text = defaultArg text ""
          name = defaultArg name Filename.Empty
          cssClasses = defaultArg cssClasses CssClass.empty
          owner = defaultArg owner (NodeId Guid.Empty)
          kind = defaultArg kind Normal
          documentState =
            DocumentState.fromParts parseState persistState legacy
          updateTime = defaultArg updateTime NodeUpdateTime.missing
          lockPresent = defaultArg lockPresent false }


// Span of child indices [start, endd) under graph node `pnode` (parent NodeId).
type NodeRange =
    { pnode: NodeId
      start: int
      endd : int }

/// One row from node search (Ctrl+F); shared by ViewModelSearch and SearchDialog onPick.
type NodeSearchResult =
    { nodeId: NodeId
      text: string
      name: Filename }

type Graph =
    { root: NodeId
      nodes: Map<NodeId, Node>
      /// Parent id -> authoritative child list. Absent key = Unloaded.
      /// Present key (including []) = Loaded.
      childMap: Map<NodeId, ChildNode list>
      /// Child id -> structural parent and index (min parent NodeId wins when shared).
      parentByChild: Map<NodeId, NodeId * int>
      /// Child id -> every structural parent and that parent's first index of the child.
      parentsByChild: Map<NodeId, Map<NodeId, int>>
      /// Child id -> one Owner parent (highest parent id when several exist).
      ownerParentByChild: Map<NodeId, NodeId>
      /// Child id -> every Owner parent. A repeated parent stays listed.
      /// No key means that child has no Owner edge.
      ownerParentsByChild: Map<NodeId, NodeId list>
      /// Ephemeral extract-pack Focus. JSON and History omit this field.
      focus: NodeId option }

/// Child-list lookup. Absent `childMap` key = Unloaded (not an empty leaf).
[<RequireQualifiedAccess>]
module GraphChildren =
    let tryGet (graph: Graph) (id: NodeId) : ChildNode list option =
        Map.tryFind id graph.childMap

    let get (graph: Graph) (id: NodeId) : ChildNode list =
        Map.tryFind id graph.childMap |> Option.defaultValue []

    let isLoaded (graph: Graph) (id: NodeId) : bool =
        Map.containsKey id graph.childMap

    let status (graph: Graph) (id: NodeId) : ChildrenStatus =
        if Map.containsKey id graph.childMap then Loaded else Unloaded

/// Carries a fixed `Graph` and current `NodeId`; steps compose like `SiteNav`.
type NodeNav = NodeNav of Graph * NodeId option

[<RequireQualifiedAccess>]
module Node =
    /// Workspace, Directory, or File content node.
    /// A Directory File (exact `.amb` name) does not carry these axes.
    let carriesStateAxes (node: Node) : bool =
        NodeKind.artifact node.kind
        && not (Filename.isDirectoryFileFilename node.name)

    /// Derived Current | Unparsed | PullingFile from the record.
    let documentStateEnum (node: Node) : DocumentStateEnum =
        DocumentState.toLegacy node.documentState

    /// Parsed or PullingFile, and Loaded with no Children.
    let isParsedWithoutChildren (graph: Graph) (node: Node) : bool =
        let state = documentStateEnum node
        (state = Current || state = PullingFile)
        && GraphChildren.tryGet graph node.id = Some []

    /// Set parseState and pullingFile from the wire enum.
    let withDocumentState (state: DocumentStateEnum) (node: Node) : Node =
        { node with
            documentState =
                { node.documentState with
                    parseState = ParseState.ofDocumentState state
                    pullingFile = state = PullingFile } }

    /// Set the parse axis. Clears pullingFile.
    let withParseState (state: ParseState) (node: Node) : Node =
        { node with
            documentState =
                { node.documentState with
                    parseState = state
                    pullingFile = false } }

    /// Set the persist axis inside the record.
    let withPersistState (state: PersistState) (node: Node) : Node =
        { node with
            documentState =
                { node.documentState with persistState = state } }

    /// Mark Unpersisted and keep the newer changedVersion.
    let withUnpersistedAt (version: EventId) (node: Node) : Node =
        { node with
            documentState =
                { node.documentState with
                    persistState = PersistState.Unpersisted
                    changedVersion =
                        EventId.max node.documentState.changedVersion version } }

    /// Owner vs Ref for the parent→child edge.
    /// Edge.ref is authoritative while it exists: same-parent Refs (Duplicate link)
    /// must stay Ref even when `Node.owner` matches the parent. Node.owner remains
    /// the structural owner claim for navigation/indexes.
    let childOwnership
        (_graph: Graph)
        (_parentId: NodeId)
        (child: ChildNode)
        : Ownership =
        child.ref

    let at (graph: Graph) (id: NodeId option) : NodeNav = NodeNav(graph, id)
    let current (NodeNav(_, id)) : NodeId option = id

    let private step f (NodeNav(g, id)) = NodeNav(g, f g id)

    /// Parent along the canonical `Ownership.Owner` edge. `None` id -> `None`.
    let owner =
        step (fun graph id ->
            id |> Option.bind (fun nid -> Map.tryFind nid graph.ownerParentByChild))

    let firstChild =
        step (fun graph id ->
            id
            |> Option.bind (fun nid ->
                GraphChildren.get graph nid
                |> List.tryHead
                |> Option.map (fun c -> c.id)))

    let lastChild =
        step (fun graph id ->
            id
            |> Option.bind (fun nid ->
                GraphChildren.get graph nid
                |> List.tryLast
                |> Option.map (fun c -> c.id)))

    let childNth (n: int) =
        step (fun graph id ->
            id
            |> Option.bind (fun nid ->
                GraphChildren.get graph nid
                |> List.tryItem n
                |> Option.map (fun c -> c.id)))

    let childIds (NodeNav(graph, id)) : NodeId list =
        id
        |> Option.map (fun nid ->
            GraphChildren.get graph nid |> List.map (fun c -> c.id))
        |> Option.defaultValue []

    /// Index of the current id's Owned appearance among the Owned parent's Children.
    let childIndex (nav: NodeNav) : int option =
        let (NodeNav (graph, id)) = nav
        match nav |> owner |> current, id with
        | Some pid, Some cid ->
            GraphChildren.get graph pid
            |> List.tryFindIndex (fun c ->
                c.id = cid && c.ref = Ownership.Owner)
        | _ -> None

    let siblingNth (n: int) (nav: NodeNav) : NodeNav =
        match childIndex nav with
        | None ->
            let (NodeNav (graph, _)) = nav
            NodeNav(graph, None)
        | Some i -> nav |> owner |> childNth (i + n)

    let next nav = siblingNth 1 nav
    let prev nav = siblingNth -1 nav
