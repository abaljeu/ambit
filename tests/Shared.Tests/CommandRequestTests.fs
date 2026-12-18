module CommandRequestTests

open Gambol.Shared
open Gambol.Shared.ViewModel
open Xunit

let private owned = ChildNode.owners

let private requireOk label r =
    match r with
    | Ok v -> v
    | Error e -> failwith $"{label}: {e}"

let private zoomWithChildren
    (childTexts: string list)
    : Graph * SiteMap * NodeId * NodeId list =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "?test hello" ] g0
    let zoomId = zoomIds.[0]
    let g2, childIds = ModelBuilder.createNodes childTexts g1
    let g3 =
        Graph.replace g2.root 0 [] (owned [ zoomId ]) g2
        |> requireOk "zoomWithChildren.root"
    let graph =
        Graph.replace zoomId 0 [] (owned childIds) g3
        |> requireOk "zoomWithChildren.zoom"
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    graph, siteMap, zoomId, childIds

/// Root owns texts[0] owns texts[1] … SiteMap Zoom is texts[0].
let private ownerChain
    (texts: string list)
    : Graph * SiteMap * NodeId list =
    let g0 = Graph.create ()
    let g1, ids = ModelBuilder.createNodes texts g0
    let graph =
        ids
        |> List.fold
            (fun (graph, parentId) childId ->
                let next =
                    Graph.replace parentId 0 [] (owned [ childId ]) graph
                    |> requireOk "ownerChain"
                next, childId)
            (g1, g1.root)
        |> fst
    let zoomId = ids.[0]
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    graph, siteMap, ids

[<Fact>]
let ``isCommandText is true when text starts with literal ?`` () =
    Assert.True(CommandRequest.isCommandText "?test hello")
    Assert.True(CommandRequest.isCommandText "?")

[<Fact>]
let ``isCommandText is false when text does not start with ?`` () =
    Assert.False(CommandRequest.isCommandText "hello")
    Assert.False(CommandRequest.isCommandText " ?test hello")
    Assert.False(CommandRequest.isCommandText "")

[<Fact>]
let ``oneNodeStart uses the current Node as Command Zoom and Focus`` () =
    let graph, siteMap, nodeId, _ = zoomWithChildren [ "a" ]
    let request =
        CommandRequest.oneNodeStart graph siteMap nodeId EventId.zero
    Assert.Equal(nodeId, request.zoomId)
    Assert.Equal(nodeId, request.focusId)
    Assert.Equal(nodeId, request.runDefinitionId)
    Assert.Equal(EventId.zero, request.eventId)

[<Fact>]
let ``oneNodeStart graphIds are the unfolded Included descendant ids`` () =
    let graph, siteMap, nodeId, childIds = zoomWithChildren [ "a"; "b" ]
    let request =
        CommandRequest.oneNodeStart graph siteMap nodeId EventId.zero
    let expected = IncludedDescendantIds.throughChildrenOfExpandedNodes graph siteMap nodeId
    Assert.Equal<NodeId list>(expected, request.graphIds)
    Assert.Equal<NodeId list>([ nodeId; childIds.[0]; childIds.[1] ], request.graphIds)

[<Fact>]
let ``actorNameFromText selects test from ?test hello`` () =
    Assert.Equal(Some "test", CommandRequest.actorNameFromText "?test hello")
    Assert.Equal(Some "test", CommandRequest.actorNameFromText "?TEST hello")
    Assert.Equal(Some "ai", CommandRequest.actorNameFromText "?ai later")
    Assert.Equal(Some "test", CommandRequest.actorNameFromText "?test")

[<Fact>]
let ``actorNameFromText is none when text is not a ? Command`` () =
    Assert.Equal(None, CommandRequest.actorNameFromText "hello")
    Assert.Equal(None, CommandRequest.actorNameFromText "test")
    Assert.Equal(None, CommandRequest.actorNameFromText "")
    Assert.Equal(None, CommandRequest.actorNameFromText "?")

[<Fact>]
let ``behaviorFromText interprets hello from ?test hello`` () =
    Assert.Equal("hello", CommandRequest.behaviorFromText "?test hello")
    Assert.Equal("hello", CommandRequest.behaviorFromText "?TEST HELLO")
    Assert.Equal("hello", CommandRequest.behaviorFromText "hello")
    Assert.Equal("hello", CommandRequest.behaviorFromText "HELLO")
    Assert.Equal("", CommandRequest.behaviorFromText "?test")

[<Fact>]
let ``actorNameFromText extracts any first token after ?`` () =
    Assert.Equal(Some "unknown", CommandRequest.actorNameFromText "?unknown")
    Assert.Equal(Some "nope", CommandRequest.actorNameFromText "?nope hello")

[<Fact>]
let ``behaviorFromText extracts any command text after the Actor name`` () =
    Assert.Equal("unknown", CommandRequest.behaviorFromText "?test unknown")
    Assert.Equal("nope", CommandRequest.behaviorFromText "?test nope")

[<Fact>]
let ``isScanStopText is true for ? prefix or equals in text`` () =
    Assert.True(CommandRequest.isScanStopText "?ai cursor")
    Assert.True(CommandRequest.isScanStopText "?test hello")
    Assert.True(CommandRequest.isScanStopText "count=1+2")
    Assert.True(CommandRequest.isScanStopText "x = 1")
    Assert.True(CommandRequest.isScanStopText "=")
    Assert.False(CommandRequest.isScanStopText "What time is it?")
    Assert.False(CommandRequest.isScanStopText "hello")
    Assert.False(CommandRequest.isScanStopText "")

[<Fact>]
let ``actorNodeOnOwnerPath finds ? ancestor and keeps Focus distinct`` () =
    let graph, _, ids =
        ownerChain [ "?ai cursor"; "What time is it?" ]
    let runDefinitionId, focusId = ids.[0], ids.[1]
    Assert.Equal(
        Some runDefinitionId,
        CommandRequest.actorNodeOnOwnerPath graph focusId runDefinitionId)
    Assert.Equal(
        Some runDefinitionId,
        CommandRequest.actorNodeOnOwnerPath graph runDefinitionId runDefinitionId)

[<Fact>]
let ``scan stops at first equals and does not skip to ?`` () =
    let graph, _, ids =
        ownerChain [ "?ai cursor"; "count=1+2"; "What time is it?" ]
    let question = ids.[2]
    Assert.Equal(
        Some ids.[1],
        CommandRequest.scanStopOnOwnerPath graph question ids.[0])
    Assert.Equal(
        None,
        CommandRequest.actorNodeOnOwnerPath graph question ids.[0])
    Assert.True(CommandRequest.isAmbleScanStop graph question ids.[0])

[<Fact>]
let ``actorNodeOnOwnerPath is none when Zoom is below the Command`` () =
    let graph, _, ids =
        ownerChain [ "?ai cursor"; "plain"; "What time is it?" ]
    Assert.Equal(
        None,
        CommandRequest.actorNodeOnOwnerPath graph ids.[2] ids.[1])

[<Fact>]
let ``tryStart encodes distinct Focus Command and Zoom from owner-scan`` () =
    let graph, siteMap, ids =
        ownerChain [ "?test hello"; "What time is it?" ]
    let runDefinitionId, focusId = ids.[0], ids.[1]
    match
        CommandRequest.tryStart
            graph siteMap runDefinitionId focusId EventId.zero with
    | Error err -> failwith err
    | Ok request ->
        Assert.Equal(runDefinitionId, request.zoomId)
        Assert.Equal(focusId, request.focusId)
        Assert.Equal(runDefinitionId, request.runDefinitionId)
        Assert.NotEqual(request.runDefinitionId, request.focusId)
        Assert.Equal<NodeId list>(
            IncludedDescendantIds.throughChildrenOfExpandedNodes graph siteMap runDefinitionId,
            request.graphIds)

[<Fact>]
let ``oneNodeStart is actorStart with zoom focus and command equal`` () =
    let graph, siteMap, nodeId, _ = zoomWithChildren [ "a" ]
    let viaOne =
        CommandRequest.oneNodeStart graph siteMap nodeId EventId.zero
    let viaFactory =
        CommandRequest.actorStart
            graph siteMap nodeId nodeId nodeId EventId.zero
    Assert.Equal(viaFactory, viaOne)

[<Fact>]
let ``tryStart one-Node when Focus is the Command`` () =
    let graph, siteMap, nodeId, _ = zoomWithChildren [ "a" ]
    match
        CommandRequest.tryStart
            graph siteMap nodeId nodeId EventId.zero with
    | Error err -> failwith err
    | Ok request ->
        let expected =
            CommandRequest.oneNodeStart graph siteMap nodeId EventId.zero
        Assert.Equal(expected.zoomId, request.zoomId)
        Assert.Equal(expected.focusId, request.focusId)
        Assert.Equal(expected.runDefinitionId, request.runDefinitionId)
        Assert.Equal<NodeId list>(expected.graphIds, request.graphIds)

[<Fact>]
let ``tryStart returns unknown actor for ?nope`` () =
    let graph, siteMap, ids = ownerChain [ "?nope" ]
    let focusId = ids.[0]
    match
        CommandRequest.tryStart
            graph siteMap focusId focusId EventId.zero with
    | Ok _ -> failwith "expected unknown actor"
    | Error msg -> Assert.Equal("unknown actor", msg)

[<Fact>]
let ``tryStart returns Ok for ?ai`` () =
    let graph, siteMap, ids = ownerChain [ "?ai" ]
    let focusId = ids.[0]
    match
        CommandRequest.tryStart
            graph siteMap focusId focusId EventId.zero with
    | Error err -> failwith err
    | Ok request ->
        Assert.Equal(focusId, request.zoomId)
        Assert.Equal(focusId, request.focusId)
        Assert.Equal(focusId, request.runDefinitionId)

[<Fact>]
let ``tryStart errors when no runnable Command is on the path`` () =
    let graph, siteMap, ids =
        ownerChain [ "plain"; "What time is it?" ]
    match
        CommandRequest.tryStart
            graph siteMap ids.[0] ids.[1] EventId.zero with
    | Ok _ -> failwith "expected Error"
    | Error msg ->
        Assert.Equal("No command found", msg)

[<Fact>]
let ``count equals Amble stop does not ActorStart`` () =
    let graph, siteMap, ids =
        ownerChain [ "count=1+2" ]
    let focusId = ids.[0]
    Assert.True(CommandRequest.isAmbleScanStop graph focusId focusId)
    Assert.Equal(None, CommandRequest.actorNodeOnOwnerPath graph focusId focusId)
    match
        CommandRequest.tryStart
            graph siteMap focusId focusId EventId.zero with
    | Ok _ -> failwith "equals line must not ActorStart"
    | Error _ -> ()

[<Fact>]
let ``Focus under count equals takes Amble path not ActorStart`` () =
    let graph, siteMap, ids =
        ownerChain [ "count=1+2"; "child" ]
    let zoomId, focusId = ids.[0], ids.[1]
    Assert.True(CommandRequest.isAmbleScanStop graph focusId zoomId)
    Assert.Equal(None, CommandRequest.actorNodeOnOwnerPath graph focusId zoomId)
    match
        CommandRequest.tryStart
            graph siteMap zoomId focusId EventId.zero with
    | Ok _ -> failwith "equals ancestor must not ActorStart"
    | Error _ -> ()
    Assert.Equal(
        None,
        CommandRequest.tryQueryStart
            graph siteMap zoomId focusId EventId.zero)

[<Fact>]
let ``tryQueryStart uses the equals line as focus and command`` () =
    let graph, siteMap, ids =
        ownerChain [ "= root descendant named \"Bob\"" ]
    let lineId = ids.[0]
    Assert.True(CommandRequest.isQueryText "= root descendant named \"Bob\"")
    Assert.False(CommandRequest.isQueryText "?test a=b")
    let request =
        match
            CommandRequest.tryQueryStart
                graph siteMap lineId lineId EventId.zero with
        | Some request -> request
        | None -> failwith "expected query start"
    Assert.Equal(lineId, request.zoomId)
    Assert.Equal(lineId, request.focusId)
    Assert.Equal(lineId, request.runDefinitionId)
    Assert.Contains(lineId, request.graphIds)
    Assert.Equal(EventId.zero, request.eventId)
    match
        CommandRequest.tryStart
            graph siteMap lineId lineId EventId.zero with
    | Ok _ -> failwith "equals line must not select an actor name"
    | Error _ -> ()

let private commandStart
    (graph: Graph)
    (siteMap: SiteMap)
    (zoomId: NodeId)
    (focusId: NodeId)
    =
    CommandRequest.tryCommandLineStart
        graph siteMap zoomId focusId EventId.zero

[<Fact>]
let ``command line start follows the first character and the program word`` () =
    let git: CommandRequest.CommandLine option =
        Some { program = "git"; arguments = "" }
    Assert.Equal(git, CommandRequest.tryCommandLine ">git")
    Assert.Equal(git, CommandRequest.tryCommandLine "> git")
    Assert.Equal(git, CommandRequest.tryCommandLine ">  git")
    let status: CommandRequest.CommandLine option =
        Some { program = "git"; arguments = "status  -s" }
    Assert.Equal(status, CommandRequest.tryCommandLine "> git status  -s")
    let equalsArg: CommandRequest.CommandLine option =
        Some { program = "x"; arguments = "=y" }
    Assert.Equal(equalsArg, CommandRequest.tryCommandLine "> x =y")
    Assert.Equal(None, CommandRequest.tryCommandLine "git")
    Assert.Equal(None, CommandRequest.tryCommandLine " >git")
    Assert.Equal(None, CommandRequest.tryCommandLine ">")
    Assert.Equal(None, CommandRequest.tryCommandLine ">   ")
    Assert.False(CommandRequest.isCommandLineText " >git")
    Assert.True(CommandRequest.isCommandLineText ">")

    let graph, siteMap, ids = ownerChain [ ">git" ]
    let lineId = ids.[0]
    match commandStart graph siteMap lineId lineId with
    | None -> failwith "expected command start"
    | Some request ->
        Assert.Equal(lineId, request.zoomId)
        Assert.Equal(lineId, request.focusId)
        Assert.Equal(lineId, request.runDefinitionId)
        Assert.Equal(EventId.zero, request.eventId)
        Assert.Contains(lineId, request.graphIds)

    let equalsGraph, equalsMap, equalsIds = ownerChain [ "> x =y" ]
    let equalsId = equalsIds.[0]
    Assert.False(CommandRequest.isQueryText "> x =y")
    match commandStart equalsGraph equalsMap equalsId equalsId with
    | None -> failwith "expected command start for > x =y"
    | Some request ->
        Assert.Equal(equalsId, request.focusId)
        Assert.Equal(equalsId, request.runDefinitionId)
    Assert.Equal(
        None,
        CommandRequest.tryQueryStart
            equalsGraph equalsMap equalsId equalsId EventId.zero)

    for text in [ "git"; " >git"; ">"; ">   " ] do
        let g, site, nodeIds = ownerChain [ text ]
        let id = nodeIds.[0]
        Assert.Equal(None, commandStart g site id id)

[<Fact>]
let ``owner scan stops at a > line and that line starts the command`` () =
    let graph, siteMap, ids = ownerChain [ "> git status"; "child" ]
    let commandId, focusId = ids.[0], ids.[1]
    Assert.True(CommandRequest.isScanStopText "> git status")
    Assert.True(CommandRequest.isScanStopText ">")
    Assert.False(CommandRequest.isScanStopText " > git")
    Assert.Equal(
        Some commandId,
        CommandRequest.scanStopOnOwnerPath graph focusId commandId)
    Assert.False(CommandRequest.isAmbleScanStop graph focusId commandId)
    Assert.Equal(None, commandStart graph siteMap commandId focusId)
    match commandStart graph siteMap commandId commandId with
    | None -> failwith "expected command start"
    | Some request ->
        Assert.Equal(commandId, request.focusId)
        Assert.Equal(commandId, request.runDefinitionId)
        Assert.Equal(commandId, request.zoomId)

    let equalsGraph, _, equalsIds = ownerChain [ "> x =y"; "child" ]
    Assert.Equal(
        Some equalsIds.[0],
        CommandRequest.scanStopOnOwnerPath
            equalsGraph equalsIds.[1] equalsIds.[0])
    Assert.False(
        CommandRequest.isAmbleScanStop
            equalsGraph equalsIds.[1] equalsIds.[0])

    let bareGraph, bareMap, bareIds = ownerChain [ ">"; "child" ]
    Assert.Equal(
        Some bareIds.[0],
        CommandRequest.scanStopOnOwnerPath bareGraph bareIds.[1] bareIds.[0])
    Assert.Equal(None, commandStart bareGraph bareMap bareIds.[0] bareIds.[0])

    Assert.Equal(
        Some commandId,
        CommandRequest.commandLineNodeOnOwnerPath graph focusId commandId)

    for kind in [ File; Directory ] do
        let node = graph.nodes.[commandId]
        let special =
            { graph with
                nodes =
                    graph.nodes
                    |> Map.add commandId { node with kind = Special kind } }
        Assert.Equal(Special kind, special.nodes.[commandId].kind)
        Assert.True(CommandRequest.isAllowedRunTarget special commandId)
        Assert.Equal(Ok (), CommandRequest.runTargetError special commandId)
        match commandStart special siteMap commandId commandId with
        | None -> failwith "expected command start on a special node"
        | Some request ->
            Assert.Equal(commandId, request.runDefinitionId)
        Assert.Equal(
            Some commandId,
            CommandRequest.scanStopOnOwnerPath special focusId commandId)

    let wsNode = graph.nodes.[commandId]
    let workspaceGraph =
        { graph with
            nodes =
                graph.nodes
                |> Map.add commandId { wsNode with kind = Special Workspace } }
    Assert.False(CommandRequest.isAllowedRunTarget workspaceGraph commandId)
    Assert.Equal(
        Error "cannot run on a workspace or system folder",
        CommandRequest.runTargetError workspaceGraph commandId)
    Assert.Equal(None, commandStart workspaceGraph siteMap commandId commandId)
    Assert.Equal(
        Some commandId,
        CommandRequest.scanStopOnOwnerPath workspaceGraph focusId commandId)

[<Fact>]
let ``runTargetError refuses Workspace and system folders and allows Normal, File, and Directory``
    ()
    =
    let g0 = Graph.create ()
    let sysFileId = NodeId.New()
    let wsId = NodeId.New()
    let dirId = NodeId.New()
    let fileId = NodeId.New()
    let sysFile =
        Node.Create(
            sysFileId,
            text = "> git",
            name = Filename.Ok "sys.md",
            owner = Graph.systemId,
            kind = Special File)
    let wsNode =
        Node.Create(
            wsId,
            text = "> git",
            name = Filename.Ok "home",
            owner = Graph.workspacesId,
            kind = Special Workspace)
    let dirNode =
        Node.Create(
            dirId,
            text = "> git",
            name = Filename.Ok "docs",
            owner = wsId,
            kind = Special Directory)
    let fileNode =
        Node.Create(
            fileId,
            text = "> git",
            name = Filename.Ok "note.md",
            owner = dirId,
            kind = Special File)
    let g1 =
        g0
        |> Graph.addDetachedNode sysFile
        |> Graph.addDetachedNode wsNode
        |> Graph.addDetachedNode dirNode
        |> Graph.addDetachedNode fileNode
    let g2, rootNormalId = Graph.newNode "> git" g1
    let g3, wsNormalId = Graph.newNode "> git" g2
    let rootKids = Graph.children g3 Graph.rootId
    let g4 =
        Graph.replace Graph.systemId 0 [] (owned [ sysFileId ]) g3
        |> requireOk "system->file"
        |> Graph.replace Graph.workspacesId 0 [] (owned [ wsId ])
        |> requireOk "workspaces->ws"
        |> Graph.replace Graph.rootId rootKids.Length [] (owned [ rootNormalId ])
        |> requireOk "root->normal"
        |> Graph.replace wsId 0 [] (owned [ wsNormalId; dirId ])
        |> requireOk "ws->children"
        |> Graph.replace dirId 0 [] (owned [ fileId ])
        |> requireOk "dir->file"
    let setCommandText (id: NodeId) (g: Graph) =
        let node = g.nodes.[id]
        { g with nodes = Map.add id { node with text = "> git" } g.nodes }
    let graph =
        [ Graph.rootId; Graph.workspacesId; Graph.systemId; Graph.trashId ]
        |> List.fold (fun acc id -> setCommandText id acc) g4
    let siteMap, _ = buildSiteMapFrom graph Graph.rootId (Sid 0)
    let refused =
        [ Graph.rootId
          Graph.workspacesId
          Graph.systemId
          Graph.trashId
          sysFileId
          wsId ]
    for id in refused do
        Assert.False(CommandRequest.isAllowedRunTarget graph id)
        Assert.Equal(
            Error "cannot run on a workspace or system folder",
            CommandRequest.runTargetError graph id)
        Assert.Equal(None, commandStart graph siteMap Graph.rootId id)
        Assert.Equal(
            None,
            CommandRequest.tryQueryStart
                graph siteMap Graph.rootId id EventId.zero)
        Assert.Equal(
            Error "cannot run on a workspace or system folder",
            CommandRequest.tryStart
                graph siteMap Graph.rootId id EventId.zero)
    let allowed = [ rootNormalId; wsNormalId; dirId; fileId ]
    for id in allowed do
        Assert.True(CommandRequest.isAllowedRunTarget graph id)
        Assert.Equal(Ok (), CommandRequest.runTargetError graph id)
        match commandStart graph siteMap id id with
        | None -> failwith "expected command start for allowed node"
        | Some request ->
            Assert.Equal(id, request.focusId)
            Assert.Equal(id, request.runDefinitionId)
    let absentId = NodeId.New()
    Assert.True(CommandRequest.isAllowedRunTarget graph absentId)
    Assert.Equal(Ok (), CommandRequest.runTargetError graph absentId)
