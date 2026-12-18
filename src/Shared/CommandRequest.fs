namespace Gambol.Shared

/// Browser Run Command request. Product Focus / Command / Zoom may differ.
[<RequireQualifiedAccess>]
module CommandRequest =

    /// Program is the first word after `>`. Arguments are the rest of the line.
    type CommandLine =
        { program: string
          arguments: string }

    /// Literal `?` at the start of text selects an Actor by name.
    let isCommandText (text: string) =
        text.StartsWith("?")

    /// First character is `>`. Leading whitespace is not a command line.
    let isCommandLineText (text: string) =
        text.Length > 0 && text.[0] = '>'

    /// Owner-scan stop: `?` command, `>` command line, or an Amble `=` line.
    let isScanStopText (text: string) =
        isCommandText text
        || isCommandLineText text
        || text.Contains("=")

    /// Query line: text contains `=`. A `?` command or a `>` line is not a query.
    let isQueryText (text: string) =
        text.Contains("=")
        && not (isCommandText text)
        && not (isCommandLineText text)

    let private afterQuestion (text: string) =
        if text.Length <= 1 then ""
        else text.Substring(1).Trim()

    let private firstToken (rest: string) =
        let space = rest.IndexOf(' ')
        if space < 0 then rest
        else rest.Substring(0, space)

    let private afterFirstToken (rest: string) =
        let space = rest.IndexOf(' ')
        if space < 0 then ""
        else rest.Substring(space + 1).Trim()

    /// Actor select from `?test hello` → `test`. Not the hello behavior.
    let actorNameFromText (text: string) =
        if not (isCommandText text) then None
        else
            let name = firstToken (afterQuestion text)
            if name = "" then None
            else Some (name.ToLowerInvariant())

    /// Behavior from `?test hello` → `hello`, or the whole trimmed text.
    let behaviorFromText (text: string) =
        if not (isCommandText text) then
            text.Trim().ToLowerInvariant()
        else
            afterFirstToken (afterQuestion text)
            |> fun rest -> rest.ToLowerInvariant()

    let private noRunnableActor =
        "No command found"

    let private ownerPathToZoom
        (graph: Graph)
        (focusId: NodeId)
        (zoomId: NodeId)
        : NodeId list option =
        let rec collect acc current visited =
            if Set.contains current visited then
                None
            elif current = zoomId then
                Some (List.rev (current :: acc))
            else
                match Map.tryFind current graph.ownerParentByChild with
                | None -> None
                | Some parentId ->
                    collect (current :: acc) parentId (Set.add current visited)

        collect [] focusId Set.empty

    let private firstScanStop (graph: Graph) (path: NodeId list) =
        path
        |> List.tryFind (fun id ->
            match Map.tryFind id graph.nodes with
            | Some node -> isScanStopText node.text
            | None -> false)

    let private nodeText (graph: Graph) (id: NodeId) =
        Map.tryFind id graph.nodes |> Option.map (fun node -> node.text)

    /// First `?`, `>`, or `=` owner from Focus toward Zoom, inclusive of both.
    let scanStopOnOwnerPath
        (graph: Graph)
        (focusId: NodeId)
        (zoomId: NodeId)
        : NodeId option =
        ownerPathToZoom graph focusId zoomId
        |> Option.bind (firstScanStop graph)

    [<Literal>]
    let private refusedRunTarget =
        "cannot run on a workspace or system folder"

    /// False for ROOT, Workspaces, SYSTEM, TRASH, a Special child of SYSTEM,
    /// or any Workspace Node.
    let isAllowedRunTarget (graph: Graph) (nodeId: NodeId) : bool =
        not (GraphQuery.isWorkspaceOrSystemNode graph nodeId)

    /// Error when `nodeId` is a Workspace Node or system folder.
    let runTargetError (graph: Graph) (nodeId: NodeId) : Result<unit, string> =
        if isAllowedRunTarget graph nodeId then
            Ok ()
        else
            Error refusedRunTarget

    /// Actor node id: scan-stop whose text starts with `?`. `=` is not one.
    let actorNodeOnOwnerPath
        (graph: Graph)
        (focusId: NodeId)
        (zoomId: NodeId)
        : NodeId option =
        match scanStopOnOwnerPath graph focusId zoomId with
        | Some id ->
            match nodeText graph id with
            | Some text when isCommandText text -> Some id
            | _ -> None
        | None -> None

    /// Command-line node id: Focus when it starts with `>`, else a `>` stop.
    let commandLineNodeOnOwnerPath
        (graph: Graph)
        (focusId: NodeId)
        (zoomId: NodeId)
        : NodeId option =
        match nodeText graph focusId with
        | Some text when isCommandLineText text -> Some focusId
        | _ ->
            match scanStopOnOwnerPath graph focusId zoomId with
            | Some id ->
                match nodeText graph id with
                | Some text when isCommandLineText text -> Some id
                | _ -> None
            | None -> None

    /// Scan-stop is an Amble `=` line, not a `?` command or a `>` command line.
    let isAmbleScanStop
        (graph: Graph)
        (focusId: NodeId)
        (zoomId: NodeId)
        : bool =
        match scanStopOnOwnerPath graph focusId zoomId with
        | None -> false
        | Some id ->
            match nodeText graph id with
            | Some text -> isQueryText text
            | None -> false

    /// ActorStart. graphIds are the Included expand of Zoom.
    let actorStart
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomId: NodeId)
        (focusId: NodeId)
        (runDefinitionId: NodeId)
        (eventId: EventId)
        : ActorStart =
        { zoomId = zoomId
          focusId = focusId
          runDefinitionId = runDefinitionId
          graphIds = IncludedDescendantIds.throughChildrenOfExpandedNodes graph siteMap zoomId
          eventId = eventId }

    /// Product ActorStart. Zoom is the Included extract root. `=` is not Actor.
    /// `test` and `ai` queue. Every other `?` name is `unknown actor`.
    let tryStart
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomId: NodeId)
        (focusId: NodeId)
        (eventId: EventId)
        : Result<ActorStart, string> =
        match runTargetError graph focusId with
        | Error err -> Error err
        | Ok () ->
            match actorNodeOnOwnerPath graph focusId zoomId with
            | None -> Error noRunnableActor
            | Some runDefinitionId ->
                match runTargetError graph runDefinitionId with
                | Error err -> Error err
                | Ok () ->
                    match
                        nodeText graph runDefinitionId
                        |> Option.bind actorNameFromText
                    with
                    | Some "test"
                    | Some "ai" ->
                        Ok
                            (actorStart
                                graph
                                siteMap
                                zoomId
                                focusId
                                runDefinitionId
                                eventId)
                    | _ -> Error "unknown actor"

    /// Run on a query line. `focusId` and `runDefinitionId` are that line.
    let tryQueryStart
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomId: NodeId)
        (focusId: NodeId)
        (eventId: EventId)
        : ActorStart option =
        if not (isAllowedRunTarget graph focusId) then
            None
        else
            match Map.tryFind focusId graph.nodes with
            | Some node when isQueryText node.text ->
                Some
                    (actorStart
                        graph siteMap zoomId focusId focusId eventId)
            | _ -> None

    let private firstWord (body: string) =
        let length =
            body
            |> Seq.takeWhile (fun c -> not (System.Char.IsWhiteSpace c))
            |> Seq.length
        body.Substring(0, length)

    /// Program and arguments after `>`. None when there is no program.
    let tryCommandLine (text: string) : CommandLine option =
        if not (isCommandLineText text) then
            None
        else
            let body = text.Substring(1).TrimStart()
            if body.Length = 0 then
                None
            else
                let program = firstWord body
                let arguments = body.Substring(program.Length).TrimStart()
                Some { program = program; arguments = arguments }

    /// Run on a command line. `focusId` and `runDefinitionId` are that line.
    /// None when that line has no program or target is refused.
    let tryCommandLineStart
        (graph: Graph)
        (siteMap: SiteMap)
        (zoomId: NodeId)
        (focusId: NodeId)
        (eventId: EventId)
        : ActorStart option =
        if not (isAllowedRunTarget graph focusId) then
            None
        else
            match Map.tryFind focusId graph.nodes with
            | Some node when Option.isSome (tryCommandLine node.text) ->
                Some
                    (actorStart
                        graph siteMap zoomId focusId focusId eventId)
            | _ -> None

    /// True when `id` has no Header. Copy, Cut, Edit classes, and Exec need that text.
    let nodeHeaderIsAbsent (graph: Graph) (id: NodeId) : bool =
        match Map.tryFind id graph.nodes with
        | None -> true
        | Some _ -> false

    /// True when any id in `ids` has no Header.
    let anyNodeHeaderIsAbsent (graph: Graph) (ids: NodeId list) : bool =
        List.exists (nodeHeaderIsAbsent graph) ids

    /// One-Node ActorStart. Client supplies unfolded Included `graphIds`.
    let oneNodeStart
        (graph: Graph)
        (siteMap: SiteMap)
        (nodeId: NodeId)
        (eventId: EventId)
        : ActorStart =
        actorStart graph siteMap nodeId nodeId nodeId eventId
