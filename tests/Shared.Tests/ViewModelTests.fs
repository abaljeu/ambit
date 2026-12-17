module ViewModelTests

open System
open Gambol.Shared
open Gambol.Shared.Paste
open Gambol.Shared.ViewModel
open Gambol.Shared.ViewModelSelection
open GraphChildMapHelpers
open SpecialNodeTestHelpers
open VmTestHelpers
open Xunit

let private owned = ChildNode.owners

// ---------------------------------------------------------------------------
// Test helpers
// ---------------------------------------------------------------------------

let private assertParentIndexMatchesEntries (siteMap: SiteMap) =
    siteMap.entries
    |> Map.iter (fun _ e ->
        if e.instanceId <> siteMap.rootId then
            match e.parentInstanceId with
            | None -> Assert.True(false, "non-root entry must have parentInstanceId")
            | Some p ->
                Assert.Equal(Some p, Map.tryFind e.instanceId siteMap.parentByInstanceId))

/// Build a flat graph: root -> container -> ids.
let buildFlat (texts: string list) : Graph * NodeId * NodeId list =
    let graph0 = Graph.create ()
    let graph1, contIds = ModelBuilder.createNodes [ "container" ] graph0
    let cont = contIds.[0]
    let graph2, ids = ModelBuilder.createNodes texts graph1
    let graph3 =
        Graph.replace graph2.root 0 [] (owned [ cont ]) graph2
        |> ModelBuilder.requireOk "buildFlat.root"
    let graph4 =
        Graph.replace cont 0 [] (owned ids) graph3
        |> ModelBuilder.requireOk "buildFlat.cont"
    graph4, cont, ids

/// VM with a selection covering [start, endd) in parentNodeId's children, focus at focusIdx.
let modelWithSel (graph: Graph) (parentNodeId: NodeId) (start: int) (endd: int) (focusIdx: int) : VM =
    let m = emptyModelAt graph parentNodeId

    { m with
        selectedNodes =
            Some
                { range =
                    { parent = m.siteMap.entries.[m.siteMap.rootId]
                      start = start
                      endd = endd }
                  focus = focusIdx } }

let private withDesktop (model: VM) : VM =
    { model with desktopCapabilities = Some (DesktopCapabilities.desktopEnabled true) }

let private withServerStatus (model: VM) : VM =
    { model with serverCapabilities = Some { canGitSave = false; canFileStatus = true } }

let private selectedModelWithText (text: string) : VM =
    let graph, cont, _ = buildFlat [ text ]
    modelWithSel graph cont 0 1 0

let private utc (y: int) (mo: int) (d: int) (h: int) (mi: int) (s: int) =
    DateTime(y, mo, d, h, mi, s, DateTimeKind.Utc)

let private fileSourceTime = utc 2024 6 1 12 0 0

let private withNodeUpdateTime (model: VM) (nodeId: NodeId) (time: DateTime) : VM =
    let node = model.graph.nodes.[nodeId]

    { model with
        graph =
            { model.graph with
                nodes = model.graph.nodes |> Map.add nodeId { node with updateTime = time } } }

let private specialNode (id: NodeId) (kind: SpecialKind) (name: string) (owner: NodeId) : Node =
    Node.Create(
        id,
        text = name,
        name = Filename.create name,
        owner = owner,
        kind = Special kind)

let private graphWithWorkspaceTree () : Graph * NodeId * NodeId * NodeId =
    let graph0 = Graph.create ()
    let wsId = NodeId.New()
    let dirId = NodeId.New()
    let fileId = NodeId.New()
    let wsNode = specialNode wsId Workspace "home" Graph.workspacesId
    let dirNode = specialNode dirId Directory "docs" wsId
    let fileNode = specialNode fileId File "readme.txt" dirId

    let graph1 =
        graph0
        |> addDetachedMany [ wsNode; dirNode; fileNode ]

    let graph2 =
        Graph.replace Graph.workspacesId 0 [] (owned [ wsId ]) graph1
        |> ModelBuilder.requireOk "workspaces->ws"

    let graph3 =
        Graph.replace wsId 0 [] (owned [ dirId ]) graph2
        |> ModelBuilder.requireOk "ws->dir"

    let graph4 =
        Graph.replace dirId 0 [] (owned [ fileId ]) graph3
        |> ModelBuilder.requireOk "dir->file"

    graph4, wsId, dirId, fileId

// ---------------------------------------------------------------------------
// desktop file indicator
// ---------------------------------------------------------------------------

[<Fact>]
let ``refreshDesktopFileIndicator leaves blank when active node has no reference`` () =
    let model = selectedModelWithText "plain node" |> withDesktop
    let refreshed, effects = refreshDesktopFileIndicator model

    Assert.Equal(BlankFileIndicator, refreshed.desktopFileIndicator)
    Assert.Empty(effects)

[<Fact>]
let ``refreshDesktopFileIndicator leaves blank when status capability is disabled`` () =
    let enabled = DesktopCapabilities.desktopEnabled true
    let caps =
        { enabled with
            file =
                { enabled.file with
                    canStatus = false } }

    let model =
        selectedModelWithText "load [[note.txt]]"
        |> fun m -> { m with desktopCapabilities = Some caps }

    let refreshed, effects = refreshDesktopFileIndicator model

    Assert.Equal(BlankFileIndicator, refreshed.desktopFileIndicator)
    Assert.Empty(effects)

[<Fact>]
let ``refreshDesktopFileIndicator marks invalid reference without desktop effect`` () =
    let model = selectedModelWithText "broken [[reference" |> withDesktop
    let refreshed, effects = refreshDesktopFileIndicator model

    Assert.Equal(InvalidFileReferenceIndicator, refreshed.desktopFileIndicator)
    Assert.Empty(effects)

[<Fact>]
let ``refreshDesktopFileIndicator requests status for valid active reference`` () =
    let model = selectedModelWithText "load [[note.txt]]" |> withDesktop
    let refreshed, effects = refreshDesktopFileIndicator model
    let nodeId = focusedNodeId refreshed.graph refreshed.selectedNodes.Value

    Assert.Equal(CheckingFileStatus (nodeId, "note.txt"), refreshed.desktopFileIndicator)
    Assert.Equal<Effect list>([ RequestDesktopFileStatus (nodeId, "note.txt") ], effects)

[<Fact>]
let ``refreshDesktopFileIndicator requests status for Special Workspace path`` () =
    let graph0 = Graph.create ()
    let wsId = NodeId.New()
    let wsNode =
        Node.Create(
            wsId,
            text = "home",
            name = Filename.Ok "home",
            owner = Graph.workspacesId,
            kind = Special Workspace)

    let graph1 =
        graph0
        |> Graph.addDetachedNode wsNode

    let graph2 =
        Graph.replace Graph.workspacesId 0 [] (owned [ wsId ]) graph1
        |> ModelBuilder.requireOk "workspaces->ws"

    let model = modelWithSel graph2 Graph.workspacesId 0 1 0 |> withServerStatus
    let refreshed, effects = refreshDesktopFileIndicator model

    Assert.Equal(CheckingFileStatus (wsId, "//home"), refreshed.desktopFileIndicator)
    Assert.Equal<Effect list>([ RequestServerFileStatus (wsId, "//home") ], effects)

[<Fact>]
let ``refreshDesktopFileIndicator leaves workspace path blank until server status is known`` () =
    let model = selectedModelWithText "load [[//home/readme.txt]]" |> withDesktop
    let refreshed, effects = refreshDesktopFileIndicator model

    Assert.Equal(BlankFileIndicator, refreshed.desktopFileIndicator)
    Assert.Empty(effects)

[<Fact>]
let ``refreshDesktopFileIndicator does not repeat matching status request`` () =
    let model = selectedModelWithText "load [[note.txt]]" |> withDesktop
    let checkedModel, _ = refreshDesktopFileIndicator model
    let refreshed, effects = refreshDesktopFileIndicator checkedModel

    Assert.Equal(checkedModel.desktopFileIndicator, refreshed.desktopFileIndicator)
    Assert.Empty(effects)

[<Fact>]
let ``applyDesktopFileStatus ignores stale active node response`` () =
    let graph, cont, ids = buildFlat [ "load [[a.txt]]"; "load [[b.txt]]" ]
    let model = modelWithSel graph cont 1 2 1
    let stale = ids.[0]
    let updated =
        applyDesktopFileStatus stale "a.txt" ExistingFile (Some fileSourceTime) model

    Assert.Equal(BlankFileIndicator, updated.desktopFileIndicator)

[<Fact>]
let ``desktopFileIndicatorText shows sync label on active row only`` () =
    let model = selectedModelWithText "load [[note.txt]]" |> withDesktop
    let checking, _ = refreshDesktopFileIndicator model
    let nodeId = focusedNodeId checking.graph checking.selectedNodes.Value
    let nodeTime = utc 2024 6 1 10 0 0

    let checking = withNodeUpdateTime checking nodeId nodeTime

    let checkedModel =
        applyDesktopFileStatus nodeId "note.txt" ExistingFile (Some fileSourceTime) checking

    let activeEntry =
        checkedModel.siteMap.entries.[checkedModel.selectedNodes.Value.range.parent.children.[0]]

    let activeNode = checkedModel.graph.nodes.[activeEntry.nodeId]
    let rootEntry = checkedModel.siteMap.entries.[checkedModel.siteMap.rootId]
    let rootNode = checkedModel.graph.nodes.[rootEntry.nodeId]

    Assert.Equal("old", desktopFileIndicatorText checkedModel activeEntry activeNode)
    Assert.Equal("", desktopFileIndicatorText checkedModel rootEntry rootNode)

[<Fact>]
let ``desktopFileIndicatorText shows current and edited for existing file`` () =
    let model = selectedModelWithText "load [[note.txt]]" |> withDesktop
    let checking, _ = refreshDesktopFileIndicator model
    let nodeId = focusedNodeId checking.graph checking.selectedNodes.Value
    let activeEntry = checking.siteMap.entries.[checking.selectedNodes.Value.range.parent.children.[0]]
    let activeNode = checking.graph.nodes.[activeEntry.nodeId]

    let currentModel =
        checking
        |> fun m -> withNodeUpdateTime m nodeId fileSourceTime
        |> fun m -> applyDesktopFileStatus nodeId "note.txt" ExistingFile (Some fileSourceTime) m

    Assert.Equal(
        "current",
        desktopFileIndicatorText currentModel activeEntry currentModel.graph.nodes.[nodeId])

    let editedModel =
        checking
        |> fun m -> withNodeUpdateTime m nodeId (utc 2024 6 1 14 0 0)
        |> fun m -> applyDesktopFileStatus nodeId "note.txt" ExistingFile (Some fileSourceTime) m

    Assert.Equal(
        "edited",
        desktopFileIndicatorText editedModel activeEntry editedModel.graph.nodes.[nodeId])

[<Fact>]
let ``specialKindRowClass maps each SpecialKind to amb-row-special class`` () =
    let otherId = NodeId.New()
    Assert.Equal(Some "amb-row-special-workspaces", specialKindRowClass Graph.workspacesId (Special Workspaces))
    Assert.Equal(Some "amb-row-special-workspace", specialKindRowClass otherId (Special Workspace))
    Assert.Equal(Some "amb-row-special-directory", specialKindRowClass otherId (Special Directory))
    Assert.Equal(Some "amb-row-special-file", specialKindRowClass otherId (Special File))
    Assert.Equal(Some "amb-row-special-trash", specialKindRowClass Graph.trashId (Special Directory))
    Assert.Equal(Some "amb-row-special-system", specialKindRowClass Graph.systemId (Special Directory))
    Assert.Equal(None, specialKindRowClass otherId Normal)

[<Fact>]
let ``rowFileIndicatorText shows Workspaces symbol only without sync status`` () =
    let graph = Graph.create ()
    let wsNode = graph.nodes.[Graph.workspacesId]
    let siteMap, _ = buildSiteMap graph
    let wsEntry =
        siteMap.entries
        |> Map.toSeq
        |> Seq.map snd
        |> Seq.find (fun e -> e.nodeId = Graph.workspacesId)
    let model = emptyModel graph

    Assert.Equal("\u229E", rowFileIndicatorText model wsEntry wsNode)
    Assert.Equal("@", specialKindSymbol (NodeId.New()) (Special Workspace) |> Option.get)

    let model = selectedModelWithText "load [[note.txt]]" |> withDesktop
    let checking, _ = refreshDesktopFileIndicator model
    let nodeId = focusedNodeId checking.graph checking.selectedNodes.Value
    let nodeTime = utc 2024 6 1 10 0 0
    let checking = withNodeUpdateTime checking nodeId nodeTime

    let checkedModel =
        applyDesktopFileStatus nodeId "note.txt" ExistingFile (Some fileSourceTime) checking

    let activeEntry =
        checkedModel.siteMap.entries.[checkedModel.selectedNodes.Value.range.parent.children.[0]]

    let activeNode = checkedModel.graph.nodes.[activeEntry.nodeId]

    Assert.Equal("", rowFileIndicatorText checkedModel activeEntry activeNode)

[<Fact>]
let ``rowFileIndicatorText is blank on active special file without sync status`` () =
    let graph, wsId, _, fileId = graphWithWorkspaceTree ()
    let parentId = graph.nodes.[fileId].owner
    let fileIdx =
        Graph.children graph parentId |> List.findIndex (fun c -> c.id = fileId)
    let model = modelWithSel graph parentId fileIdx (fileIdx + 1) fileIdx |> withDesktop
    let checking, _ = refreshDesktopFileIndicator model
    let path = NodeDesktopPath.pathForNodeId checking.graph fileId |> Option.get
    let nodeTime = utc 2024 6 1 10 0 0
    let checking = withNodeUpdateTime checking fileId nodeTime

    let checkedModel =
        applyDesktopFileStatus fileId path ExistingFile (Some fileSourceTime) checking

    let fileEntry =
        checkedModel.siteMap.entries.[checkedModel.selectedNodes.Value.range.parent.children.[fileIdx]]

    let fileNode = checkedModel.graph.nodes.[fileId]

    Assert.Equal("", rowFileIndicatorText checkedModel fileEntry fileNode)

[<Fact>]
let ``rowFileIndicatorText is blank for active server missing artifact`` () =
    let model =
        selectedModelWithText "load [[//home/missing.txt]]"
        |> withServerStatus
    let checking, _ = refreshDesktopFileIndicator model
    let nodeId = focusedNodeId checking.graph checking.selectedNodes.Value

    let checkedModel =
        applyDesktopFileStatus nodeId "//home/missing.txt" MissingArtifact None checking

    let activeEntry =
        checkedModel.siteMap.entries.[checkedModel.selectedNodes.Value.range.parent.children.[0]]

    let activeNode = checkedModel.graph.nodes.[activeEntry.nodeId]

    Assert.Equal("", rowFileIndicatorText checkedModel activeEntry activeNode)
    Assert.True(rowArtifactAbsentClassEligible checkedModel activeEntry activeNode)

// ---------------------------------------------------------------------------
// singleSelection
// ---------------------------------------------------------------------------

[<Fact>]
let ``singleSelection returns Selection with focus equal to start`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let nodeId = ids.[1] // "b", index 1 in cont's children
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let result = singleSelection graph siteMap nodeId

    match result with
    | None -> Assert.True(false, "Expected Some, got None")
    | Some sel ->
        Assert.Equal(sel.range.start, sel.focus)
        Assert.Equal(1, sel.range.start)
        Assert.Equal(2, sel.range.endd)
        Assert.Equal(cont, sel.range.parent.nodeId)

[<Fact>]
let ``singleSelection returns None for root node`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let result = singleSelection graph siteMap graph.root
    Assert.True(result.IsNone)

[<Fact>]
let ``refreshSelection rebinds stale parent snapshot to current site map`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 1 2 1
    let staleSel =
        match model.selectedNodes with
        | None -> failwith "Expected selected node"
        | Some sel ->
            let staleParent = { sel.range.parent with children = [] }
            { sel with range = { sel.range with parent = staleParent } }
    let rebuiltMap, _ = buildSiteMapFrom graph cont (Sid 0)
    match refreshSelection graph rebuiltMap staleSel with
    | None -> Assert.True(false, "Expected refreshed selection")
    | Some refreshed ->
        Assert.Equal(1, refreshed.range.start)
        Assert.Equal(2, refreshed.range.endd)
        Assert.Equal(3, refreshed.range.parent.children.Length)

[<Fact>]
let ``refreshSelection keeps local move-down focus on the moved node`` () =
    let graph, cont, ids = buildFlat [ "A"; "B"; "C" ]
    let a = ids.[0]
    let b = ids.[1]
    let c = ids.[2]
    let model = modelWithSel graph cont 0 1 0
    let preMoveParent =
        match model.selectedNodes with
        | Some sel -> sel.range.parent
        | None -> failwith "Expected selected node"
    let before = Graph.children graph cont
    let graph2 =
        Graph.replace cont 0 before (owned [ b; a; c ]) graph
        |> ModelBuilder.requireOk "move A down"
    let siteMap, _ =
        reconcileSiteMapFrom graph2 cont model.siteMap model.nextSiteId
    let sel =
        { range = { parent = preMoveParent; start = 1; endd = 2 }
          focus = 1 }
    match refreshSelection graph2 siteMap sel with
    | None -> Assert.True(false, "Expected focus on A")
    | Some refreshed ->
        Assert.Equal(a, focusedNodeId graph2 refreshed)
        Assert.Equal(1, refreshed.focus)
        Assert.NotEqual(b, focusedNodeId graph2 refreshed)

[<Fact>]
let ``refreshSelectionForServerSync follows focused node when siblings shift`` () =
    let graph, cont, ids = buildFlat [ "A"; "B"; "C" ]
    let focusId = ids.[2]
    let model = modelWithSel graph cont 2 3 2
    let staleSel =
        match model.selectedNodes with
        | Some sel -> sel
        | None -> failwith "Expected selected node"
    let focusInst =
        match focusedInstanceId staleSel with
        | Some id -> id
        | None -> failwith "Expected focus instance"
    let graph1, insertedIds = ModelBuilder.createNodes [ "X" ] graph
    let inserted = insertedIds.[0]
    let before = Graph.children graph1 cont
    let graph2 =
        Graph.replace
            cont
            0
            before
            (owned [ inserted; ids.[0]; ids.[1]; ids.[2] ])
            graph1
        |> ModelBuilder.requireOk "insert before focus"
    let siteMap, _ =
        reconcileSiteMapFrom graph2 cont model.siteMap model.nextSiteId
    let currentAtOldIndex = siteMap.entries.[siteMap.rootId].children.[2]
    Assert.NotEqual(focusInst, currentAtOldIndex)
    match refreshSelectionForServerSync graph2 siteMap staleSel with
    | None -> Assert.True(false, "Expected the focused node")
    | Some refreshed ->
        Assert.Equal(focusId, focusedNodeId graph2 refreshed)
        Assert.Equal(Some focusInst, focusedInstanceId refreshed)

[<Fact>]
let ``server-sync refresh does not paint Editing draft onto another row when edited node is removed`` () =
    let graph, cont, ids = buildFlat [ "hello"; "sib" ]
    let helloId = ids.[0]
    let sibId = ids.[1]
    let drafted =
        { modelWithSel graph cont 0 1 0 with
            mode = Editing ("TYPED", EditCaret.Utf16Index 0) }
    let staleSel =
        match drafted.selectedNodes with
        | Some sel -> sel
        | None -> failwith "Expected the edited row"
    let before = Graph.children drafted.graph cont
    let graph2 =
        Graph.replace cont 0 before (owned [ sibId ]) drafted.graph
        |> ModelBuilder.requireOk "drop edited node"
    let siteMap, nextId =
        reconcileSiteMapFrom graph2 cont drafted.siteMap drafted.nextSiteId
    let model' =
        { drafted with
            graph = graph2
            siteMap = siteMap
            nextSiteId = nextId }
    let next = refreshSelectionForServerSync graph2 siteMap staleSel
    let recovered = ViewModelRowState.finishServerSyncEditing staleSel next model'
    Assert.Equal(Selecting, recovered.mode)
    match recovered.selectedNodes with
    | Some sel ->
        Assert.NotEqual(Some helloId, tryFocusedNodeId recovered.graph sel)
        Assert.Equal(sibId, focusedNodeId recovered.graph sel)
    | None -> Assert.True(false, "Expected a Selecting row")

[<Fact>]
let ``refreshSelection adapts when parent instance no longer exists`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let model = modelWithSel graph cont 0 1 0
    let staleSel =
        match model.selectedNodes with
        | None -> failwith "Expected selected node"
        | Some sel ->
            let orphanParent = { sel.range.parent with instanceId = Sid 9_999 }
            { sel with range = { sel.range with parent = orphanParent } }
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    match refreshSelection graph siteMap staleSel with
    | None -> Assert.True(false, "Expected adapted selection via instance id")
    | Some refreshed -> Assert.Equal(0, refreshed.range.start)

[<Fact>]
let ``selectionAfterStructuralMove expanded parent spans moved nodes`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let m0 = emptyModelAt graph cont
    let rootEntry = m0.siteMap.entries.[m0.siteMap.rootId]
    let expandedRoot = { rootEntry with expanded = true }
    let fromParent = m0.siteMap.entries.[m0.siteMap.rootId]
    let sel =
        selectionAfterStructuralMove graph graph m0.siteMap
            { parent = fromParent; start = 0; endd = 2 }
            false
            expandedRoot
            1
            2
            1
        |> Option.get

    Assert.Equal(1, sel.range.start)
    Assert.Equal(3, sel.range.endd)
    Assert.Equal(2, sel.focus)

[<Fact>]
let ``selectionAfterStructuralMove collapsed parent picks original sibling above`` () =
    let graphPre, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let a = ids.[0]
    let b = ids.[1]
    let bChild = (Graph.children graphPre cont).[1]
    let gMid =
        Graph.replace cont 1 [ bChild ] [] graphPre |> ModelBuilder.requireOk "rm b"
    let gPost =
        Graph.replace a 0 [] [ bChild ] gMid |> ModelBuilder.requireOk "add b under a"
    let siteMap, _ = buildSiteMapFrom gPost cont (Sid 0)
    let mPre = emptyModelAt graphPre cont
    let rootPre = mPre.siteMap.entries.[mPre.siteMap.rootId]

    let newParent =
        siteMap.entries
        |> Map.pick (fun _ e -> if e.nodeId = a then Some e else None)

    let sel =
        selectionAfterStructuralMove graphPre gPost siteMap
            { parent = rootPre; start = 1; endd = 2 }
            false
            newParent
            0
            1
            0
        |> Option.get

    Assert.Equal(a, focusedNodeId gPost sel)

[<Fact>]
let ``selectionAfterStructuralMove expanded newParent focuses moved node indent topology`` () =
    let graphPre, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let a = ids.[0]
    let b = ids.[1]
    let bChild = (Graph.children graphPre cont).[1]
    let gMid =
        Graph.replace cont 1 [ bChild ] [] graphPre |> ModelBuilder.requireOk "rm b"
    let gPost =
        Graph.replace a 0 [] [ bChild ] gMid |> ModelBuilder.requireOk "add b under a"
    let siteMap, _ = buildSiteMapFrom gPost cont (Sid 0)
    let mPre = emptyModelAt graphPre cont
    let rootPre = mPre.siteMap.entries.[mPre.siteMap.rootId]

    let newParentCollapsed =
        siteMap.entries |> Map.pick (fun _ e -> if e.nodeId = a then Some e else None)
    let newParentExpanded = { newParentCollapsed with expanded = true }

    let sel =
        selectionAfterStructuralMove graphPre gPost siteMap
            { parent = rootPre; start = 1; endd = 2 }
            false
            newParentExpanded
            0
            1
            0
        |> Option.get

    Assert.Equal(b, focusedNodeId gPost sel)

let private indentUndoTopology () =
    let graphPre, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let a = ids.[0]
    let b = ids.[1]
    let bChild = (Graph.children graphPre cont).[1]
    let gMid =
        Graph.replace cont 1 [ bChild ] [] graphPre |> ModelBuilder.requireOk "rm b"
    let gPost =
        Graph.replace a 0 [] [ bChild ] gMid |> ModelBuilder.requireOk "add b under a"
    let postSiteMap, _ = buildSiteMapFrom gPost cont (Sid 0)
    let mPre = emptyModelAt graphPre cont
    let rootPre = mPre.siteMap.entries.[mPre.siteMap.rootId]
    let newParentCollapsed =
        postSiteMap.entries |> Map.pick (fun _ e -> if e.nodeId = a then Some e else None)
    let postSiteMapExpanded, _ =
        expandEntry newParentCollapsed.instanceId gPost postSiteMap mPre.nextSiteId
    let newParentExpanded =
        postSiteMapExpanded.entries.[newParentCollapsed.instanceId]
    let postIndentSel =
        selectionAfterStructuralMove graphPre gPost postSiteMapExpanded
            { parent = rootPre; start = 1; endd = 2 }
            false
            newParentExpanded
            0
            1
            0
        |> Option.get
    let postIndentModel =
        { mPre with
            graph = gPost
            siteMap = postSiteMapExpanded
            selectedNodes = Some postIndentSel }
    graphPre, cont, mPre, postIndentModel, postIndentSel, b

let private refreshSelectionAfterSiteMap (model: VM) : VM =
    let siteMap, nextId =
        reconcileSiteMapFrom model.graph model.zoomRoot model.siteMap model.nextSiteId
    let model' = { model with siteMap = siteMap; nextSiteId = nextId }
    match model'.selectedNodes with
    | None -> model'
    | Some sel ->
        let adapted =
            refreshSelection model'.graph model'.siteMap sel
            |> Option.orElse (firstChildSelection model'.siteMap model'.zoomRoot)
        match adapted with
        | Some refreshed -> { model' with selectedNodes = Some refreshed }
        | None -> model'

[<Fact>]
let ``refreshSelection adapts selection after indent undo topology`` () =
    let graphPre, cont, _, postIndentModel, postIndentSel, b = indentUndoTopology ()
    let undoSiteMap, _ =
        reconcileSiteMapFrom graphPre cont postIndentModel.siteMap postIndentModel.nextSiteId
    match refreshSelection graphPre undoSiteMap postIndentSel with
    | None -> Assert.True(false, "Expected adapted selection")
    | Some refreshed ->
        Assert.Equal(b, focusedNodeId graphPre refreshed)
        Assert.Equal(1, refreshed.range.start)

[<Fact>]
let ``withSiteMap adapts invalid selection after indent undo`` () =
    let graphPre, _, _, postIndentModel, postIndentSel, b = indentUndoTopology ()
    let undoModel = { postIndentModel with graph = graphPre; selectedNodes = Some postIndentSel }
    let result = refreshSelectionAfterSiteMap undoModel
    match result.selectedNodes with
    | None -> Assert.True(false, "Expected adapted selection")
    | Some sel ->
        Assert.Equal(b, focusedNodeId graphPre sel)
        Assert.Equal(1, sel.range.start)

[<Fact>]
let ``activeNodeId resolves stale selection after indent undo`` () =
    let graphPre, _, _, postIndentModel, postIndentSel, b = indentUndoTopology ()
    let model = { postIndentModel with graph = graphPre; selectedNodes = Some postIndentSel }
    match activeNodeId model with
    | None -> Assert.True(false, "Expected active node")
    | Some nodeId -> Assert.Equal(b, nodeId)

[<Fact>]
let ``selectionAfterStructuralMove collapsed parent picks original sibling below at range start`` () =
    let graphPre, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let a = ids.[0]
    let b = ids.[1]
    let aChild = (Graph.children graphPre cont).[0]
    let gMid =
        Graph.replace cont 0 [ aChild ] [] graphPre |> ModelBuilder.requireOk "rm a"
    let gPost =
        Graph.replace b 0 [] [ aChild ] gMid |> ModelBuilder.requireOk "add a under b"
    let siteMap, _ = buildSiteMapFrom gPost cont (Sid 0)
    let mPre = emptyModelAt graphPre cont
    let rootPre = mPre.siteMap.entries.[mPre.siteMap.rootId]

    let newParent =
        siteMap.entries |> Map.pick (fun _ e -> if e.nodeId = b then Some e else None)

    let sel =
        selectionAfterStructuralMove graphPre gPost siteMap
            { parent = rootPre; start = 0; endd = 1 }
            false
            newParent
            0
            1
            0
        |> Option.get

    Assert.Equal(b, focusedNodeId gPost sel)

[<Fact>]
let ``selectionAfterStructuralMove stayAtSource same-parent keeps from index`` () =
    let graphPre, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let c = ids.[2]
    let oldKids = Graph.children graphPre cont
    let bChild = oldKids.[1]
    let withoutB =
        oldKids
        |> List.indexed
        |> List.filter (fun (i, _) -> i <> 1)
        |> List.map snd
    let gPost =
        Graph.replace cont 0 oldKids (withoutB @ [ bChild ]) graphPre
        |> ModelBuilder.requireOk "move b to end"
    let m0 = emptyModelAt graphPre cont
    let fromParent = m0.siteMap.entries.[m0.siteMap.rootId]
    let sel =
        selectionAfterStructuralMove graphPre gPost m0.siteMap
            { parent = fromParent; start = 1; endd = 2 }
            true
            fromParent
            2
            1
            0
        |> Option.get

    Assert.Equal(1, sel.focus)
    Assert.Equal(c, focusedNodeId gPost sel)

[<Fact>]
let ``selectionAfterStructuralMove stayAtSource picks sibling below range at range start`` () =
    let graphPre, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let c = ids.[2]
    let oldKids = Graph.children graphPre cont
    let moved = [ oldKids.[0]; oldKids.[1] ]
    let gMid =
        Graph.replace cont 0 moved [] graphPre |> ModelBuilder.requireOk "rm a b"
    let gPost =
        Graph.replace c 0 [] moved gMid |> ModelBuilder.requireOk "add under c"
    let m0 = emptyModelAt graphPre cont
    let fromParent = m0.siteMap.entries.[m0.siteMap.rootId]
    let destParent = m0.siteMap.entries.[fromParent.children.[2]]
    let sel =
        selectionAfterStructuralMove graphPre gPost m0.siteMap
            { parent = fromParent; start = 0; endd = 2 }
            true
            destParent
            0
            2
            0
        |> Option.get

    Assert.Equal(c, focusedNodeId gPost sel)

[<Fact>]
let ``selectionAfterStructuralMove stayAtSource returns none when zoom root has no siblings`` () =
    let graphPre, cont, _ = buildFlat [ "a" ]
    let aChild = (Graph.children graphPre cont).[0]
    let gEmpty =
        Graph.replace cont 0 [ aChild ] [] graphPre |> ModelBuilder.requireOk "empty"
    let m0 = emptyModelAt graphPre cont
    let fromParent = m0.siteMap.entries.[m0.siteMap.rootId]
    let sel =
        selectionAfterStructuralMove graphPre gEmpty m0.siteMap
            { parent = fromParent; start = 0; endd = 1 }
            true
            fromParent
            0
            1
            0

    Assert.True(sel.IsNone)

// ---------------------------------------------------------------------------
// shiftArrow — single node always extends
// ---------------------------------------------------------------------------

[<Fact>]
let ``shiftArrow +1 on single-node selection extends downward`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 0 1 0
    let result = shiftArrow 1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(0, sel.range.start)
        Assert.Equal(2, sel.range.endd)
        Assert.Equal(1, sel.focus) // focus at endd-1

[<Fact>]
let ``shiftArrow -1 on single-node selection extends upward`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 1 2 1
    let result = shiftArrow -1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(0, sel.range.start)
        Assert.Equal(2, sel.range.endd)
        Assert.Equal(0, sel.focus) // focus at new start

// ---------------------------------------------------------------------------
// shiftArrow — multi-node shrink / extend
// ---------------------------------------------------------------------------

[<Fact>]
let ``shiftArrow -1 with focus at start extends upward`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c"; "d" ]
    let model = modelWithSel graph cont 1 3 1 // [1,3), focus at start=1
    let result = shiftArrow -1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(0, sel.range.start)
        Assert.Equal(3, sel.range.endd)
        Assert.Equal(0, sel.focus)

[<Fact>]
let ``shiftArrow -1 with focus at end shrinks from bottom`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c"; "d" ]
    let model = modelWithSel graph cont 1 3 2 // [1,3), focus at endd-1=2
    let result = shiftArrow -1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(1, sel.range.start)
        Assert.Equal(2, sel.range.endd)
        Assert.Equal(1, sel.focus) // focus = new endd-1

[<Fact>]
let ``shiftArrow +1 with focus at end extends downward`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c"; "d" ]
    let model = modelWithSel graph cont 1 3 2 // focus at endd-1=2
    let result = shiftArrow 1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(1, sel.range.start)
        Assert.Equal(4, sel.range.endd)
        Assert.Equal(3, sel.focus)

[<Fact>]
let ``shiftArrow +1 with focus at start shrinks from top`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c"; "d" ]
    let model = modelWithSel graph cont 1 3 1 // focus at start=1
    let result = shiftArrow 1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(2, sel.range.start)
        Assert.Equal(3, sel.range.endd)
        Assert.Equal(2, sel.focus)

// ---------------------------------------------------------------------------
// shiftArrow — no-op at bounds
// ---------------------------------------------------------------------------

[<Fact>]
let ``shiftArrow -1 is no-op when single node is at index 0`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 0 1 0
    let result = shiftArrow -1 model
    Assert.Equal(model.selectedNodes, result.selectedNodes)

[<Fact>]
let ``shiftArrow +1 is no-op when single node is at last index`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 2 3 2
    let result = shiftArrow 1 model
    Assert.Equal(model.selectedNodes, result.selectedNodes)

// ---------------------------------------------------------------------------
// collapseToFocus
// ---------------------------------------------------------------------------

[<Fact>]
let ``collapseToFocus narrows multi-node selection to focused row`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 0 2 1
    let result = collapseToFocus model

    match result.selectedNodes with
    | None -> Assert.True(false, "expected selection")
    | Some sel ->
        Assert.Equal(1, sel.range.start)
        Assert.Equal(2, sel.range.endd)
        Assert.Equal(1, sel.focus)
        Assert.Equal(ids.[1], focusedNodeId graph sel)

// ---------------------------------------------------------------------------
// tryFindFocusedNode
// ---------------------------------------------------------------------------

[<Fact>]
let ``tryFindFocusedNode returns focused node when present`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let sel = modelWithSel graph cont 0 1 0 |> fun m -> m.selectedNodes.Value

    match tryFindFocusedNode graph sel with
    | None -> Assert.True(false, "expected Some")
    | Some (focusId, node) ->
        Assert.Equal(ids.[0], focusId)
        Assert.Equal("a", node.text)

[<Fact>]
let ``tryFindFocusedNode returns None when node missing from graph`` () =
    let graph, cont, ids = buildFlat [ "a"; "b" ]
    let sel = modelWithSel graph cont 0 1 0 |> fun m -> m.selectedNodes.Value
    let graphMissing =
        { graph with nodes = graph.nodes |> Map.remove ids.[0] }

    Assert.True(tryFindFocusedNode graphMissing sel |> Option.isNone)

// ---------------------------------------------------------------------------
// applyMoveSelectionDown / applyMoveSelectionUp — multi-range focus moves
// ---------------------------------------------------------------------------

[<Fact>]
let ``applyMoveSelectionDown with 3-item range focus at start moves focus to endd-1`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c"; "d"; "e" ]
    // range [1,4), focus at start=1
    let model = modelWithSel graph cont 1 4 1
    let result = applyMoveSelectionDown model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(1, sel.range.start)
        Assert.Equal(4, sel.range.endd)
        Assert.Equal(3, sel.focus) // moved to endd-1

[<Fact>]
let ``applyMoveSelectionUp with 3-item range focus at end moves focus to start`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c"; "d"; "e" ]
    // range [1,4), focus at endd-1=3
    let model = modelWithSel graph cont 1 4 3
    let result = applyMoveSelectionUp model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        Assert.Equal(1, sel.range.start)
        Assert.Equal(4, sel.range.endd)
        Assert.Equal(1, sel.focus) // moved to start

// ---------------------------------------------------------------------------
// applyMoveSelectionDown — when focus is already at end, collapse and move
// ---------------------------------------------------------------------------

[<Fact>]
let ``applyMoveSelectionDown with focus at end collapses and moves down`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    // single-node at index 0, focus also at 0
    let model = modelWithSel graph cont 0 1 0
    let result = applyMoveSelectionDown model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        // Should have moved to ids.[1]
        let expectedId = (Graph.children graph cont).[1].id
        let gotId = (Graph.children graph sel.range.parent.nodeId).[sel.focus].id
        Assert.Equal(expectedId, gotId)
        Assert.Equal(1, sel.range.endd - sel.range.start) // single-node

// ---------------------------------------------------------------------------
// moveSelectionBy — advances visible row index
// ---------------------------------------------------------------------------

[<Fact>]
let ``moveSelectionBy 1 advances from first to second visible row`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 0 1 0 // select first child
    let result = moveSelectionBy 1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        let gotId = focusedNodeId graph sel
        Assert.Equal(ids.[1], gotId)

[<Fact>]
let ``moveSelectionBy -1 moves back to previous row`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 1 2 1 // select second child
    let result = moveSelectionBy -1 model

    match result.selectedNodes with
    | None -> Assert.True(false, "Expected Some")
    | Some sel ->
        let gotId = focusedNodeId graph sel
        Assert.Equal(ids.[0], gotId)

[<Fact>]
let ``moveSelectionBy 1 is no-op at last row`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 2 3 2 // select last child
    let result = moveSelectionBy 1 model
    Assert.Equal(model.selectedNodes, result.selectedNodes)

// ---------------------------------------------------------------------------
// buildSiteMap
// ---------------------------------------------------------------------------

/// Build a 2-level graph: root -> container -> [a, b], a -> [a1, a2], b -> [b1].
let buildNested () : Graph * NodeId * NodeId list =
    let graph0 = Graph.create ()
    let graph1, contIds = ModelBuilder.createNodes [ "container" ] graph0
    let cont = contIds.[0]
    let graph2, ids = ModelBuilder.createNodes [ "a"; "b"; "a1"; "a2"; "b1" ] graph1
    let a = ids.[0]
    let b = ids.[1]
    let a1 = ids.[2]
    let a2 = ids.[3]
    let b1 = ids.[4]
    let graph3 =
        Graph.replace graph2.root 0 [] (owned [ cont ]) graph2
        |> ModelBuilder.requireOk "buildNested.root"
    let graph4 =
        Graph.replace cont 0 [] (owned [ a; b ]) graph3
        |> ModelBuilder.requireOk "buildNested.cont"
    let graph5 =
        Graph.replace a 0 [] (owned [ a1; a2 ]) graph4
        |> ModelBuilder.requireOk "buildNested.a"
    let graph6 =
        Graph.replace b 0 [] (owned [ b1 ]) graph5
        |> ModelBuilder.requireOk "buildNested.b"
    graph6, cont, ids

// ---------------------------------------------------------------------------
// SiteMap.siteParent
// ---------------------------------------------------------------------------

[<Fact>]
let ``siteParent None returns None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    Assert.True(SiteMap.siteParent siteMap None |> Option.isNone)

[<Fact>]
let ``siteParent at root returns None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let rootId = siteMap.rootId
    Assert.True(SiteMap.siteParent siteMap (Some rootId) |> Option.isNone)

[<Fact>]
let ``siteParent of child is Some root instanceId`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let childInst = rootEntry.children.[0]
    let parentOpt = SiteMap.siteParent siteMap (Some childInst)
    Assert.Equal(Some siteMap.rootId, parentOpt)

[<Fact>]
let ``siteParent composed twice matches two explicit steps`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInstId = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, nextId2 = expandEntry aInstId graph siteMap nextId
    let a1InstId = sm2.entries.[aInstId].children.[0]
    let p = SiteMap.siteParent sm2
    let viaCompose = (p >> p) (Some a1InstId)
    let viaExplicit = SiteMap.siteParent sm2 (SiteMap.siteParent sm2 (Some a1InstId))
    Assert.Equal(viaExplicit, viaCompose)

[<Fact>]
let ``siteParent composed twice from None stays None`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInstId = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInstId graph siteMap nextId
    let p = SiteMap.siteParent sm2
    Assert.True((p >> p) None |> Option.isNone)

[<Fact>]
let ``SiteMap parentByInstanceId matches entries after build and expand`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    assertParentIndexMatchesEntries siteMap
    let aInstId = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInstId graph siteMap nextId
    assertParentIndexMatchesEntries sm2

/// Owner chain: container → n1 → n2 → … → n{depth}.
let private buildOwnerChain (depth: int) : Graph * NodeId * NodeId list =
    let graph0 = Graph.create ()
    let labels = [ for i in 1 .. depth -> $"n{i}" ]
    let graph1, ids = ModelBuilder.createNodes ("container" :: labels) graph0
    let cont = ids.Head
    let chain = ids.Tail
    let graph2 =
        Graph.replace graph1.root 0 [] (owned [ cont ]) graph1
        |> ModelBuilder.requireOk "buildOwnerChain.root"
    let rec link parent remaining graph =
        match remaining with
        | [] -> graph
        | child :: rest ->
            let g =
                Graph.replace parent 0 [] (owned [ child ]) graph
                |> ModelBuilder.requireOk "buildOwnerChain.link"
            link child rest g
    link cont chain graph2, cont, chain

[<Fact>]
let ``SiteMap parent index matches full rebuild after many fold restores`` () =
    let depth = 40
    let graph, cont, chain = buildOwnerChain depth
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let snapshots =
        [ for i, nid in List.indexed chain ->
            { parentIndex = if i = 0 then None else Some (i - 1)
              childIndex = 0
              nodeId = nid } ]
    let sm, _ = restoreFoldOccurrences snapshots graph siteMap nextId
    let expandedCount =
        sm.entries
        |> Map.fold (fun n _ e -> if e.expanded then n + 1 else n) 0
    Assert.Equal(depth + 1, expandedCount)
    Assert.True(
        buildParentInstanceIndex sm.entries = sm.parentByInstanceId,
        "parentByInstanceId must equal a full rebuild")
    assertParentIndexMatchesEntries sm

let private buildRefCycleGraph () : Graph * NodeId * NodeId * NodeId =
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "container"; "a"; "b" ] graph0
    let cont = ids.[0]
    let a = ids.[1]
    let b = ids.[2]
    let graph2 =
        Graph.replace graph0.root 0 [] (owned [ cont ]) graph1
        |> ModelBuilder.requireOk "buildRefCycleGraph.root"
    let graph3 =
        Graph.replace cont 0 [] (owned [ a ]) graph2
        |> ModelBuilder.requireOk "buildRefCycleGraph.cont"
    let graph4 =
        Graph.replace a 0 [] (owned [ b ]) graph3
        |> ModelBuilder.requireOk "buildRefCycleGraph.a"
    let graph5 =
        Graph.replace b 0 [] [ ChildNode.reference a ] graph4
        |> ModelBuilder.requireOk "buildRefCycleGraph.b-ref"
    graph5, cont, a, b

let private buildSharedRefLinkForFold () : Graph * NodeId * NodeId * NodeId =
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "ownerParent"; "refParent"; "shared" ] graph0
    let ownerParent = ids.[0]
    let refParent = ids.[1]
    let shared = ids.[2]
    let graph2 =
        Graph.replace graph0.root 0 [] (owned [ ownerParent; refParent ]) graph1
        |> ModelBuilder.requireOk "buildSharedRefLinkForFold.root"
    let graph3 =
        Graph.replace ownerParent 0 [] (owned [ shared ]) graph2
        |> ModelBuilder.requireOk "buildSharedRefLinkForFold.owner"
    let graph4 =
        Graph.replace refParent 0 [] [ ChildNode.reference shared ] graph3
        |> ModelBuilder.requireOk "buildSharedRefLinkForFold.ref"
    graph4, ownerParent, refParent, shared

[<Fact>]
let ``restoreFoldOccurrences finishes on a Ref cycle`` () =
    let graph, cont, a, b = buildRefCycleGraph ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm1, nextId1 = expandEntry aInst graph siteMap nextId
    let bInst = sm1.entries.[aInst].children.[0]
    let sm2, nextId2 = expandEntry bInst graph sm1 nextId1
    let refAInst = sm2.entries.[bInst].children.[0]
    let sm3, nextId3 = expandEntry refAInst graph sm2 nextId2
    let snapshots = captureFoldOccurrences sm3
    let freshMap, freshNext = buildSiteMapFrom graph cont (Sid 0)
    let restored, _ = restoreFoldOccurrences snapshots graph freshMap freshNext
    Assert.Equal(snapshots.Length, captureFoldOccurrences restored |> List.length)

[<Fact>]
let ``restoreFoldOccurrences restores two appearances of one Node independently`` () =
    let graph, ownerParent, refParent, shared = buildSharedRefLinkForFold ()
    let siteMap, nextId = buildSiteMapFrom graph refParent (Sid 0)
    let refInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm1, nextId1 = expandEntry refInst graph siteMap nextId
    let snapshots = captureFoldOccurrences sm1
    Assert.Equal(1, snapshots.Length)
    Assert.Equal(Some shared, snapshots |> List.tryHead |> Option.map (fun s -> s.nodeId))
    let ownerMap, ownerNext = buildSiteMapFrom graph ownerParent (Sid 0)
    let ownerSharedInst = ownerMap.entries.[ownerMap.rootId].children.[0]
    let smOwner, _ = expandEntry ownerSharedInst graph ownerMap ownerNext
    Assert.Equal(1, captureFoldOccurrences smOwner |> List.length)
    let freshMap, freshNext = buildSiteMapFrom graph refParent (Sid 0)
    let restored, _ = restoreFoldOccurrences snapshots graph freshMap freshNext
    let restoredSharedInst = restored.entries.[restored.rootId].children.[0]
    Assert.True(restored.entries.[restoredSharedInst].expanded)
    Assert.Equal(1, captureFoldOccurrences restored |> List.length)

[<Fact>]
let ``restoreFoldOccurrences succeeds when runtime SiteIds differ`` () =
    let graph, cont, chain = buildOwnerChain 3
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm1, nextId1 = expandEntry aInst graph siteMap nextId
    let snapshots = captureFoldOccurrences sm1
    let freshMap, freshNext = buildSiteMapFrom graph cont (Sid 100)
    Assert.NotEqual(siteMap.entries.[aInst].instanceId, freshMap.entries.[freshMap.rootId].children.[0])
    let restored, _ = restoreFoldOccurrences snapshots graph freshMap freshNext
    Assert.Equal(snapshots.Length, captureFoldOccurrences restored |> List.length)

[<Fact>]
let ``restoreFoldOccurrences skips stale child index and NodeId mismatch`` () =
    let graph, cont, ids = buildFlat [ "a"; "b" ]
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let staleOnly =
        [ { parentIndex = None; childIndex = 99; nodeId = cont } ]
    let wrongNodeOnly =
        [ { parentIndex = None; childIndex = 0; nodeId = ids.[1] } ]
    let freshMap, freshNext = buildSiteMapFrom graph cont (Sid 0)
    let restoredStale, _ = restoreFoldOccurrences staleOnly graph freshMap freshNext
    let restoredWrong, _ = restoreFoldOccurrences wrongNodeOnly graph freshMap freshNext
    Assert.Equal(0, captureFoldOccurrences restoredStale |> List.length)
    Assert.Equal(0, captureFoldOccurrences restoredWrong |> List.length)

[<Fact>]
let ``resolveZoomRoot keeps preferred Node when Resident`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    Assert.Equal(cont, resolveZoomRoot graph cont)

[<Fact>]
let ``resolveZoomRoot falls back to first Graph child when preferred is absent`` () =
    let graph = Graph.create ()
    let missing = NodeId.New()
    let expected = firstGraphChild graph
    Assert.Equal(expected, resolveZoomRoot graph missing)
    Assert.True(Map.containsKey expected graph.nodes)

[<Fact>]
let ``firstGraphChild skips Root children missing from the Graph`` () =
    let missing = NodeId.New()
    let present = NodeId.New()
    let presentNode = Node.Create(present, text = "kept")
    let graph =
        Graph.fromExtracted
            Graph.rootId
            (Map.ofList
                [ Graph.rootId, Graph.rootPlaceholder
                  present, presentNode ])
            (Map.ofList
                [ Graph.rootId,
                  [ ChildNode.reference missing
                    ChildNode.owner present ] ])
    Assert.Equal(present, firstGraphChild graph)

[<Fact>]
let ``retargetZoomIfMissing rebuilds SiteMap when preferred Zoom is deleted`` () =
    let graphWith, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, nextId = buildSiteMapFrom graphWith cont (Sid 0)
    // Post-replay Graph no longer contains the former Zoom Node.
    let graphWithout = Graph.create ()
    Assert.False(Map.containsKey cont graphWithout.nodes)
    let zoom, sm, _, changed =
        retargetZoomIfMissing graphWithout cont siteMap nextId
    Assert.True(changed)
    Assert.Equal(firstGraphChild graphWithout, zoom)
    Assert.Equal(zoom, sm.entries.[sm.rootId].nodeId)
    Assert.True(Map.containsKey zoom graphWithout.nodes)

[<Fact>]
let ``buildParentInstanceIndex of 18568 entries returns a finite index`` () =
    let n = 18568
    let entries =
        [ 0 .. n - 1 ]
        |> List.fold
            (fun m i ->
                let id = Sid i
                let e =
                    { instanceId = id
                      nodeId = Graph.rootId
                      parentInstanceId = if i = 0 then None else Some (Sid (i - 1))
                      childIndex = 0
                      expanded = false
                      childrenStale = true
                      children = [] }
                Map.add id e m)
            Map.empty
    let idx = buildParentInstanceIndex entries
    Assert.Equal(n - 1, idx.Count)
    Assert.True(Map.tryFind (Sid 0) idx |> Option.isNone)
    Assert.Equal(Some (Sid 0), Map.tryFind (Sid 1) idx)
    Assert.Equal(Some (Sid (n - 2)), Map.tryFind (Sid (n - 1)) idx)

[<Fact>]
let ``nodeHasExpandedChildren false when collapsed or leaf`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInstId = siteMap.entries.[siteMap.rootId].children.[0]
    Assert.False(SiteMap.nodeIsExpanded siteMap (Some aInstId))
    let sm2, _ = expandEntry aInstId graph siteMap nextId
    Assert.True(SiteMap.nodeIsExpanded sm2 (Some aInstId))
    let a1InstId = sm2.entries.[aInstId].children.[0]
    Assert.False(SiteMap.nodeIsExpanded sm2 (Some a1InstId))

[<Fact>]
let ``parentSiblingTarget ignores collapsed sibling with children`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    let bInstId = rootEntry.children.[1]
    let siteMap, nextId = expandEntry aInstId graph siteMap nextId
    let a1InstId = siteMap.entries.[aInstId].children.[0]
    let a1Entry = siteMap.entries.[a1InstId]

    Assert.True(parentSiblingTarget 1 a1Entry graph siteMap nextId cont |> Option.isNone)
    Assert.False(siteMap.entries.[bInstId].expanded)

[<Fact>]
let ``parentSiblingTarget returns expanded sibling with children`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    let bInstId = rootEntry.children.[1]
    let siteMap, nextId = expandEntry aInstId graph siteMap nextId
    let siteMap, nextId = expandEntry bInstId graph siteMap nextId
    let a1InstId = siteMap.entries.[aInstId].children.[0]
    let a1Entry = siteMap.entries.[a1InstId]

    match parentSiblingTarget 1 a1Entry graph siteMap nextId cont with
    | None -> Assert.True(false, "expected sibling target")
    | Some (siteMap2, nextId2, sibling) ->
        Assert.Equal(bInstId, sibling.instanceId)
        Assert.True(sibling.expanded)
        Assert.Equal(nextId, nextId2)
        Assert.True(System.Object.ReferenceEquals(siteMap, siteMap2))

[<Fact>]
let ``parentSiblingTarget accepts collapsed leaf sibling`` () =
    let graph0 = Graph.create ()
    let graph1, contIds = ModelBuilder.createNodes [ "container" ] graph0
    let cont = contIds.[0]
    let graph2, ids = ModelBuilder.createNodes [ "a"; "b"; "a1" ] graph1
    let a = ids.[0]
    let b = ids.[1]
    let a1 = ids.[2]
    let graph3 =
        Graph.replace graph2.root 0 [] (owned [ cont ]) graph2
        |> ModelBuilder.requireOk "leafSibling.root"
    let graph4 =
        Graph.replace cont 0 [] (owned [ a; b ]) graph3
        |> ModelBuilder.requireOk "leafSibling.cont"
    let graph =
        Graph.replace a 0 [] (owned [ a1 ]) graph4
        |> ModelBuilder.requireOk "leafSibling.a"
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    let bInstId = rootEntry.children.[1]
    let siteMap, nextId = expandEntry aInstId graph siteMap nextId
    let a1InstId = siteMap.entries.[aInstId].children.[0]
    let a1Entry = siteMap.entries.[a1InstId]

    match parentSiblingTarget 1 a1Entry graph siteMap nextId cont with
    | None -> Assert.True(false, "expected sibling target")
    | Some (_, nextId2, sibling) ->
        Assert.Equal(bInstId, sibling.instanceId)
        Assert.False(sibling.expanded)
        Assert.Equal(nextId, nextId2)

// ---------------------------------------------------------------------------
// SiteMap.siteFirstChild / siteLastChild / siteNext / sitePrev
// ---------------------------------------------------------------------------

[<Fact>]
let ``siteFirstChild None returns None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    Assert.True(SiteMap.siteFirstChild siteMap None |> Option.isNone)

[<Fact>]
let ``siteFirstChild on root returns first child instance`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let expected = Some siteMap.entries.[root].children.[0]
    Assert.Equal(expected, SiteMap.siteFirstChild siteMap (Some root))

[<Fact>]
let ``siteFirstChild on leaf with empty children returns None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let childInst = siteMap.entries.[siteMap.rootId].children.[0]
    Assert.True(SiteMap.siteFirstChild siteMap (Some childInst) |> Option.isNone)

[<Fact>]
let ``siteLastChild on root returns last child instance`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let n = siteMap.entries.[root].children.Length
    let expected = Some siteMap.entries.[root].children.[n - 1]
    Assert.Equal(expected, SiteMap.siteLastChild siteMap (Some root))

[<Fact>]
let ``siteLastChild on empty children returns None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let childInst = siteMap.entries.[siteMap.rootId].children.[0]
    Assert.True(SiteMap.siteLastChild siteMap (Some childInst) |> Option.isNone)

// ---------------------------------------------------------------------------
// SiteMap.siteChildIndex
// ---------------------------------------------------------------------------

[<Fact>]
let ``siteChildIndex None parent or child returns None`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let c0 = siteMap.entries.[root].children.[0]
    Assert.True(SiteMap.siteChildIndex siteMap None (Some c0) |> Option.isNone)
    Assert.True(SiteMap.siteChildIndex siteMap (Some root) None |> Option.isNone)

[<Fact>]
let ``siteChildIndex matches child position under root`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let c = siteMap.entries.[root].children
    Assert.Equal(Some 0, SiteMap.siteChildIndex siteMap (Some root) (Some c.[0]))
    Assert.Equal(Some 1, SiteMap.siteChildIndex siteMap (Some root) (Some c.[1]))
    Assert.Equal(Some 2, SiteMap.siteChildIndex siteMap (Some root) (Some c.[2]))

[<Fact>]
let ``siteChildIndex not a child of parent returns None`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let c = siteMap.entries.[root].children
    Assert.True(SiteMap.siteChildIndex siteMap (Some c.[0]) (Some c.[1]) |> Option.isNone)

[<Fact>]
let ``siteChildIndex under expanded node matches a1 a2 order`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInst graph siteMap nextId
    let a1 = sm2.entries.[aInst].children.[0]
    let a2 = sm2.entries.[aInst].children.[1]
    Assert.Equal(Some 0, SiteMap.siteChildIndex sm2 (Some aInst) (Some a1))
    Assert.Equal(Some 1, SiteMap.siteChildIndex sm2 (Some aInst) (Some a2))

[<Fact>]
let ``siteChildIndex on unknown parent instanceId returns None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let c0 = siteMap.entries.[root].children.[0]
    let bogus = Sid 999_999
    Assert.True(SiteMap.siteChildIndex siteMap (Some bogus) (Some c0) |> Option.isNone)

[<Fact>]
let ``siteFirstChild after expand returns first grandchild instance`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInst graph siteMap nextId
    let a1 = Some sm2.entries.[aInst].children.[0]
    Assert.Equal(a1, SiteMap.siteFirstChild sm2 (Some aInst))

[<Fact>]
let ``siteNext moves to next root child`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let c = siteMap.entries.[siteMap.rootId].children
    Assert.Equal(Some c.[1], SiteMap.siteNext siteMap (Some c.[0]))
    Assert.Equal(Some c.[2], SiteMap.siteNext siteMap (Some c.[1]))

[<Fact>]
let ``siteNext on last sibling returns None`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let last = siteMap.entries.[siteMap.rootId].children.[1]
    Assert.True(SiteMap.siteNext siteMap (Some last) |> Option.isNone)

[<Fact>]
let ``sitePrev moves to previous root child`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let c = siteMap.entries.[siteMap.rootId].children
    Assert.Equal(Some c.[0], SiteMap.sitePrev siteMap (Some c.[1]))
    Assert.Equal(Some c.[1], SiteMap.sitePrev siteMap (Some c.[2]))

[<Fact>]
let ``sitePrev on first sibling returns None`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let first = siteMap.entries.[siteMap.rootId].children.[0]
    Assert.True(SiteMap.sitePrev siteMap (Some first) |> Option.isNone)

[<Fact>]
let ``siteNext and sitePrev on root return None`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = Some siteMap.rootId
    Assert.True(SiteMap.siteNext siteMap root |> Option.isNone)
    Assert.True(SiteMap.sitePrev siteMap root |> Option.isNone)

[<Fact>]
let ``siteNext composed from first reaches last`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let c = siteMap.entries.[siteMap.rootId].children
    let n = SiteMap.siteNext siteMap
    Assert.Equal(Some c.[2], (n >> n) (Some c.[0]))

[<Fact>]
let ``sitePrev composed from last reaches first`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let c = siteMap.entries.[siteMap.rootId].children
    let p = SiteMap.sitePrev siteMap
    Assert.Equal(Some c.[0], (p >> p) (Some c.[2]))

// ---------------------------------------------------------------------------
// SiteNav — carry (SiteMap, SiteId option); compose steps with >>
// ---------------------------------------------------------------------------

[<Fact>]
let ``SiteNav parent twice matches explicit siteParent chain`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInstId = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInstId graph siteMap nextId
    let a1InstId = sm2.entries.[aInstId].children.[0]
    let via = Site.at sm2 (Some a1InstId) |> (Site.parent >> Site.parent) |> Site.current
    let viaExplicit = SiteMap.siteParent sm2 (SiteMap.siteParent sm2 (Some a1InstId))
    Assert.Equal(viaExplicit, via)

[<Fact>]
let ``SiteNav prevCousin from first root branch grandchild is None`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInst graph siteMap nextId
    let a1Inst = sm2.entries.[aInst].children.[0]
    let prevCousin = Site.parent >> Site.prev >> Site.lastChild
    let result = Site.at sm2 (Some a1Inst) |> prevCousin |> Site.current
    Assert.True(result |> Option.isNone)

[<Fact>]
let ``SiteNav prevCousin from second root branch child is last grandchild of first branch`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let aInst = siteMap.entries.[root].children.[0]
    let bInst = siteMap.entries.[root].children.[1]
    let sm2, nextId2 = expandEntry aInst graph siteMap nextId
    let sm3, _ = expandEntry bInst graph sm2 nextId2
    let b1Inst = sm3.entries.[bInst].children.[0]
    let a2Inst = sm3.entries.[aInst].children.[1]
    let prevCousin = Site.parent >> Site.prev >> Site.lastChild
    let result = Site.at sm3 (Some b1Inst) |> prevCousin |> Site.current
    Assert.Equal(Some a2Inst, result)

// ---------------------------------------------------------------------------
// Site.childIndex
// ---------------------------------------------------------------------------

[<Fact>]
let ``Site.childIndex at root is None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    Assert.True(Site.at siteMap (Some root) |> Site.childIndex |> Option.isNone)

[<Fact>]
let ``Site.childIndex on root children matches 0 1 2`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let c = siteMap.entries.[siteMap.rootId].children
    Assert.Equal(Some 0, Site.at siteMap (Some c.[0]) |> Site.childIndex)
    Assert.Equal(Some 1, Site.at siteMap (Some c.[1]) |> Site.childIndex)
    Assert.Equal(Some 2, Site.at siteMap (Some c.[2]) |> Site.childIndex)

[<Fact>]
let ``Site.childIndex after expand on nested a1 a2 is 0 and 1`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInst graph siteMap nextId
    let a1 = sm2.entries.[aInst].children.[0]
    let a2 = sm2.entries.[aInst].children.[1]
    Assert.Equal(Some 0, Site.at sm2 (Some a1) |> Site.childIndex)
    Assert.Equal(Some 1, Site.at sm2 (Some a2) |> Site.childIndex)

[<Fact>]
let ``Site.childIndex None when current is None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    Assert.True(Site.at siteMap None |> Site.childIndex |> Option.isNone)

// ---------------------------------------------------------------------------
// VisibleSite / VisiNav — fold-aware; matches `Site` API shape
// ---------------------------------------------------------------------------

[<Fact>]
let ``VisibleSite at root is visible unknown SiteId is None`` () =
    let graph, cont, _ = buildFlat [ "a" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId

    Assert.Equal(Some root, VisibleSite.at siteMap (Some root) |> VisibleSite.current)
    Assert.True(VisibleSite.at siteMap (Some (Sid 999_999)) |> VisibleSite.current |> Option.isNone)

[<Fact>]
let ``VisibleSite at root child is None when root collapsed`` () =
    let graph, cont, _ = buildFlat [ "a"; "b" ]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let childInst = siteMap.entries.[siteMap.rootId].children.[0]
    let collapsed = toggleFold siteMap.rootId siteMap
    Assert.Equal(None, VisibleSite.at collapsed (Some childInst) |> VisibleSite.current)

[<Fact>]
let ``VisibleSite parent chain matches Site when path expanded`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInstId = siteMap.entries.[siteMap.rootId].children.[0]
    let sm2, _ = expandEntry aInstId graph siteMap nextId
    let a1InstId = sm2.entries.[aInstId].children.[0]
    let steps = VisibleSite.parent >> VisibleSite.parent
    let vis = VisibleSite.at sm2 (Some a1InstId) |> steps |> VisibleSite.current

    let plain =
        Site.at sm2 (Some a1InstId) |> (Site.parent >> Site.parent) |> Site.current

    Assert.Equal(plain, vis)

[<Fact>]
let ``VisibleSite prevCousin matches Site when branches expanded`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.rootId
    let aInst = siteMap.entries.[root].children.[0]
    let bInst = siteMap.entries.[root].children.[1]
    let sm2, nextId2 = expandEntry aInst graph siteMap nextId
    let sm3, _ = expandEntry bInst graph sm2 nextId2
    let b1Inst = sm3.entries.[bInst].children.[0]
    let a2Inst = sm3.entries.[aInst].children.[1]
    let visiPrevCousin = VisibleSite.parent >> VisibleSite.prev >> VisibleSite.lastChild
    let sitePrevCousin = Site.parent >> Site.prev >> Site.lastChild

    let vis =
        VisibleSite.at sm3 (Some b1Inst) |> visiPrevCousin |> VisibleSite.current

    let plain =
        Site.at sm3 (Some b1Inst) |> sitePrevCousin |> Site.current

    Assert.Equal(plain, vis)
    Assert.Equal(Some a2Inst, vis)

[<Fact>]
let ``SiteMap buildSiteMap assigns unique instanceIds`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, Sid nextId = buildSiteMapFrom graph cont (Sid 0)
    let allIds = siteMap.entries |> Map.toList |> List.map fst
    Assert.Equal(allIds.Length, allIds |> List.distinct |> List.length)
    // nextId should equal number of entries allocated
    Assert.Equal(siteMap.entries.Count, nextId)

[<Fact>]
let ``SiteMap buildSiteMap root is expanded, children collapsed`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.entries.[siteMap.rootId]
    Assert.True(root.expanded)

    for childInstId in root.children do
        Assert.False(siteMap.entries.[childInstId].expanded)

[<Fact>]
let ``SiteMap buildSiteMap root children have correct NodeIds and are stale`` () =
    let graph, cont, ids = buildNested ()
    let a = ids.[0]
    let b = ids.[1]
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.entries.[siteMap.rootId]
    Assert.Equal(2, root.children.Length)
    Assert.Equal(a, siteMap.entries.[root.children.[0]].nodeId)
    Assert.Equal(b, siteMap.entries.[root.children.[1]].nodeId)
    // Grandchildren not yet populated — children start collapsed and stale
    Assert.Equal(0, siteMap.entries.[root.children.[0]].children.Length)
    Assert.Equal(0, siteMap.entries.[root.children.[1]].children.Length)
    Assert.True(siteMap.entries.[root.children.[0]].childrenStale)
    Assert.True(siteMap.entries.[root.children.[1]].childrenStale)

[<Fact>]
let ``SiteMap buildSiteMap terminates on cyclic graph`` () =
    let graph0 = Graph.create ()
    let graph1, contIds = ModelBuilder.createNodes [ "container"; "a"; "b" ] graph0
    let cont = contIds.[0]
    let a = contIds.[1]
    let b = contIds.[2]
    let graph2 =
        Graph.replace graph1.root 0 [] (owned [ cont ]) graph1
        |> ModelBuilder.requireOk "root->cont"
    let graph3 =
        Graph.replace cont 0 [] (owned [ a ]) graph2
        |> ModelBuilder.requireOk "cont->a"
    let graph4 = Graph.replace a 0 [] (owned [ b ]) graph3 |> ModelBuilder.requireOk "a->b"
    let graph5 =
        Graph.replace b 0 [] (owned [ a ]) graph4 |> ModelBuilder.requireOk "b->a (cycle)"
    let siteMap, _ = buildSiteMapFrom graph5 cont (Sid 0)
    Assert.Equal(2, siteMap.entries.Count) // cont + a (collapsed, stale)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aEntry = siteMap.entries.[rootEntry.children.[0]]
    Assert.Equal(a, aEntry.nodeId)
    Assert.False(aEntry.expanded)
    Assert.True(aEntry.childrenStale)
    let siteMap2, nextId2 = expandEntry aEntry.instanceId graph5 siteMap (Sid 2)
    let bInstId = siteMap2.entries.[aEntry.instanceId].children.[0]
    let siteMap3, _ = expandEntry bInstId graph5 siteMap2 nextId2
    let bEntry = siteMap3.entries.[bInstId]
    let aBackInstId = bEntry.children.[0]
    let aBackEntry = siteMap3.entries.[aBackInstId]
    Assert.Equal(a, aBackEntry.nodeId)
    Assert.False(aBackEntry.expanded)

// ---------------------------------------------------------------------------
// SiteMapOps.reconcileSiteMap
// ---------------------------------------------------------------------------

[<Fact>]
let ``SiteMap reconcileSiteMap preserves instanceIds for unchanged nodes`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rebuilt, nextId2 = reconcileSiteMapFrom graph cont siteMap nextId
    // All instanceIds should be the same
    for KeyValue(instId, entry) in siteMap.entries do
        Assert.True(rebuilt.entries.ContainsKey instId)
        Assert.Equal(entry.nodeId, rebuilt.entries.[instId].nodeId)

    Assert.Equal(nextId, nextId2) // No new IDs allocated

[<Fact>]
let ``SiteMap reconcileSiteMap preserves fold state`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    // Expand "a" using expandEntry
    let expanded, nextId' = expandEntry aInstId graph siteMap nextId
    Assert.True(expanded.entries.[aInstId].expanded)
    // Reconcile — fold state for "a" should survive
    let rebuilt, _ = reconcileSiteMapFrom graph cont expanded nextId'
    Assert.True(rebuilt.entries.[aInstId].expanded)
    Assert.False(rebuilt.entries.[rootEntry.children.[1]].expanded) // "b" still collapsed

[<Fact>]
let ``SiteMap reconcileSiteMap assigns new IDs for added nodes`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let graph2, newNodeId = Graph.newNode "c" graph
    let contChildren = Graph.children graph2 cont

    let graph3 =
        Graph.replace cont contChildren.Length [] (owned [ newNodeId ]) graph2
        |> ModelBuilder.requireOk "add c"

    let rebuilt, nextId2 = reconcileSiteMapFrom graph3 cont siteMap nextId
    let rootEntry = rebuilt.entries.[rebuilt.rootId]
    Assert.Equal(3, rootEntry.children.Length)
    let newEntry = rebuilt.entries.[rootEntry.children.[2]]
    Assert.Equal(newNodeId, newEntry.nodeId)
    Assert.True(newEntry.instanceId >= nextId)

[<Fact>]
let ``SiteMap reconcileSiteMap two occurrences of same NodeId get distinct instanceIds`` () =
    // Build DAG: root -> cont -> [A, B], A -> [C], B -> [C]  (C shared)
    let graph0 = Graph.create ()
    let graph1, contIds = ModelBuilder.createNodes [ "container"; "a"; "b"; "c" ] graph0
    let cont = contIds.[0]
    let a = contIds.[1]
    let b = contIds.[2]
    let c = contIds.[3]

    let graph2 =
        Graph.replace graph1.root 0 [] (owned [ cont ]) graph1 |> ModelBuilder.requireOk "root"

    let graph3 =
        Graph.replace cont 0 [] (owned [ a; b ]) graph2 |> ModelBuilder.requireOk "cont"

    let graph4 = Graph.replace a 0 [] (owned [ c ]) graph3 |> ModelBuilder.requireOk "a->c"
    let graph5 = Graph.replace b 0 [] (owned [ c ]) graph4 |> ModelBuilder.requireOk "b->c"
    let siteMap, nextId = buildSiteMapFrom graph5 cont (Sid 0)
    // Expand both A and B so C appears twice in the map
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    let bInstId = rootEntry.children.[1]
    let siteMap2, nextId2 = expandEntry aInstId graph5 siteMap nextId
    let siteMap3, nextId3 = expandEntry bInstId graph5 siteMap2 nextId2
    let rebuilt, _ = reconcileSiteMapFrom graph5 cont siteMap3 nextId3
    // Find the two occurrences of C in the rebuilt map
    let cEntries =
        rebuilt.entries |> Map.toList |> List.filter (fun (_, e) -> e.nodeId = c)

    Assert.Equal(2, cEntries.Length)
    let cIds = cEntries |> List.map fst
    Assert.Equal(2, cIds |> List.distinct |> List.length) // distinct instanceIds

[<Fact>]
let ``SiteMap reconcileSiteMap two occurrences have independent fold state`` () =
    let graph0 = Graph.create ()
    // C has a child D so we can toggle fold on C
    let graph1, contIds =
        ModelBuilder.createNodes [ "container"; "a"; "b"; "c"; "d" ] graph0
    let cont = contIds.[0]
    let a = contIds.[1]
    let b = contIds.[2]
    let c = contIds.[3]
    let d = contIds.[4]

    let graph2 =
        Graph.replace graph1.root 0 [] (owned [ cont ]) graph1 |> ModelBuilder.requireOk "root"

    let graph3 =
        Graph.replace cont 0 [] (owned [ a; b ]) graph2 |> ModelBuilder.requireOk "cont"

    let graph4 = Graph.replace a 0 [] (owned [ c ]) graph3 |> ModelBuilder.requireOk "a->c"
    let graph5 = Graph.replace b 0 [] (owned [ c ]) graph4 |> ModelBuilder.requireOk "b->c"
    let graph6 = Graph.replace c 0 [] (owned [ d ]) graph5 |> ModelBuilder.requireOk "c->d"
    let siteMap, nextId = buildSiteMapFrom graph6 cont (Sid 0)
    // Expand both A and B so C appears twice in the map
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    let bInstId = rootEntry.children.[1]
    let siteMap2, nextId2 = expandEntry aInstId graph6 siteMap nextId
    let siteMap3, nextId3 = expandEntry bInstId graph6 siteMap2 nextId2
    let occurrenceIndex = buildOccurrenceIndex siteMap3
    let cInstIds = occurrenceIndex.[c]
    Assert.Equal(2, cInstIds.Length)
    // Expand only the first occurrence of C
    let siteMap4, _ = expandEntry cInstIds.[0] graph6 siteMap3 nextId3
    // One C is expanded, the other is not
    let e0 = siteMap4.entries.[cInstIds.[0]]
    let e1 = siteMap4.entries.[cInstIds.[1]]
    Assert.NotEqual(e0.expanded, e1.expanded)

// ---------------------------------------------------------------------------
// SiteMapOps.toggleFold
// ---------------------------------------------------------------------------

[<Fact>]
let ``SiteMap toggleFold collapses entry and marks children stale`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    // Expand "a" first
    let expanded, _ = expandEntry aInstId graph siteMap nextId
    Assert.True(expanded.entries.[aInstId].expanded)
    Assert.False(expanded.entries.[aInstId].childrenStale)
    // Collapse "a" via toggleFold
    let collapsed = toggleFold aInstId expanded
    Assert.False(collapsed.entries.[aInstId].expanded)
    Assert.True(collapsed.entries.[aInstId].childrenStale)
    // Children list is preserved (for positional reuse on re-expand)
    Assert.Equal<SiteId list>(
        expanded.entries.[aInstId].children,
        collapsed.entries.[aInstId].children)

[<Fact>]
let ``SiteMap toggleFold is no-op for unknown instanceId`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let result = toggleFold nextId siteMap // nextId not in map
    Assert.Equal(siteMap.entries.Count, result.entries.Count)

// ---------------------------------------------------------------------------
// SiteMapOps.expandEntry
// ---------------------------------------------------------------------------

[<Fact>]
let ``SiteMap expandEntry sets expanded true`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    Assert.False(siteMap.entries.[aInstId].expanded)
    let expanded, _ = expandEntry aInstId graph siteMap nextId
    Assert.True(expanded.entries.[aInstId].expanded)

[<Fact>]
let ``SiteMap expandEntry on already-expanded entry is a no-op`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootId = siteMap.rootId
    // Root is already expanded
    let result, nextId2 = expandEntry rootId graph siteMap nextId
    Assert.Equal(nextId, nextId2)
    Assert.Equal(siteMap.entries.Count, result.entries.Count)

[<Fact>]
let ``SiteMap expandEntry inserts child entries`` () =
    // After buildSiteMapFrom, "a" starts collapsed with children = [] (stale)
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    let expanded, _ = expandEntry aInstId graph siteMap nextId
    let aExpanded = expanded.entries.[aInstId]
    Assert.True(aExpanded.expanded)
    Assert.False(aExpanded.childrenStale)
    // Children for a (a1, a2) should now be in the map
    Assert.Equal(2, aExpanded.children.Length)

    for childInstId in aExpanded.children do
        Assert.True(expanded.entries.ContainsKey childInstId)

// ---------------------------------------------------------------------------
// SiteMapOps.iterativeDeepenUnfold
// ---------------------------------------------------------------------------

/// cont → a → mid → deep → tip (tip leaf). Used for deepen-level tests.
let private buildDeepChain () : Graph * NodeId * NodeId list =
    let graph0 = Graph.create ()
    let graph1, contIds = ModelBuilder.createNodes [ "container" ] graph0
    let cont = contIds.[0]
    let graph2, ids = ModelBuilder.createNodes [ "a"; "mid"; "deep"; "tip" ] graph1
    let a, mid, deep, tip = ids.[0], ids.[1], ids.[2], ids.[3]
    let graph3 =
        Graph.replace graph2.root 0 [] (owned [ cont ]) graph2
        |> ModelBuilder.requireOk "buildDeepChain.root"
    let graph4 =
        Graph.replace cont 0 [] (owned [ a ]) graph3
        |> ModelBuilder.requireOk "buildDeepChain.cont"
    let graph5 =
        Graph.replace a 0 [] (owned [ mid ]) graph4
        |> ModelBuilder.requireOk "buildDeepChain.a"
    let graph6 =
        Graph.replace mid 0 [] (owned [ deep ]) graph5
        |> ModelBuilder.requireOk "buildDeepChain.mid"
    let graph7 =
        Graph.replace deep 0 [] (owned [ tip ]) graph6
        |> ModelBuilder.requireOk "buildDeepChain.deep"
    graph7, cont, ids

[<Fact>]
let ``iterativeDeepenUnfold expands folded frontier and stops`` () =
    let graph, cont, _ = buildDeepChain ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    Assert.False(siteMap.entries.[aInst].expanded)
    let sm2, _ = iterativeDeepenUnfold graph siteMap nextId [ aInst ]
    Assert.True(sm2.entries.[aInst].expanded)
    let midInst = sm2.entries.[aInst].children.[0]
    Assert.False(sm2.entries.[midInst].expanded)

[<Fact>]
let ``iterativeDeepenUnfold recurses one level when frontier already expanded`` () =
    let graph, cont, _ = buildDeepChain ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm1, next1 = expandEntry aInst graph siteMap nextId
    let midInst = sm1.entries.[aInst].children.[0]
    Assert.False(sm1.entries.[midInst].expanded)
    let sm2, _ = iterativeDeepenUnfold graph sm1 next1 [ aInst ]
    Assert.True(sm2.entries.[midInst].expanded)
    let deepInst = sm2.entries.[midInst].children.[0]
    Assert.False(sm2.entries.[deepInst].expanded)

[<Fact>]
let ``iterativeDeepenUnfold unfolds only folded members when frontier is mixed`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.entries.[siteMap.rootId]
    let aInst, bInst = root.children.[0], root.children.[1]
    let sm1, next1 = expandEntry aInst graph siteMap nextId
    Assert.True(sm1.entries.[aInst].expanded)
    Assert.False(sm1.entries.[bInst].expanded)
    let sm2, _ = iterativeDeepenUnfold graph sm1 next1 [ aInst; bInst ]
    Assert.True(sm2.entries.[bInst].expanded)
    // Did not recurse into a's children
    for child in sm2.entries.[aInst].children do
        Assert.False(sm2.entries.[child].expanded)

// ---------------------------------------------------------------------------
// SiteMapOps.iterativeDeepenFold
// ---------------------------------------------------------------------------

let private expandedNodeIds (siteMap: SiteMap) : NodeId list =
    siteMap.entries
    |> Map.toList
    |> List.choose (fun (_, entry) ->
        if entry.expanded then Some entry.nodeId else None)
    |> List.sort

[<Fact>]
let ``iterativeDeepenFold folds an unfolded frontier and stops`` () =
    let graph, cont, _ = buildDeepChain ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm1, _ = expandEntry aInst graph siteMap nextId
    let midInst = sm1.entries.[aInst].children.[0]
    Assert.False(sm1.entries.[midInst].expanded)
    let folded = iterativeDeepenFold graph sm1 [ aInst ]
    Assert.False(folded.entries.[aInst].expanded)
    Assert.False(folded.entries.[midInst].expanded)

[<Fact>]
let ``iterativeDeepenFold folds only the deepest unfolded level`` () =
    let graph, cont, _ = buildDeepChain ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let sm1, next1 = expandEntry aInst graph siteMap nextId
    let midInst = sm1.entries.[aInst].children.[0]
    let sm2, _ = expandEntry midInst graph sm1 next1
    let deepInst = sm2.entries.[midInst].children.[0]
    Assert.False(sm2.entries.[deepInst].expanded)
    let folded = iterativeDeepenFold graph sm2 [ aInst ]
    Assert.True(folded.entries.[aInst].expanded)
    Assert.False(folded.entries.[midInst].expanded)
    Assert.False(folded.entries.[deepInst].expanded)

[<Fact>]
let ``iterativeDeepenFold folds only unfolded members at the deepest level`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.entries.[siteMap.rootId]
    let aInst, bInst = root.children.[0], root.children.[1]
    let sm1, _ = expandEntry aInst graph siteMap nextId
    Assert.False(sm1.entries.[bInst].expanded)
    let folded = iterativeDeepenFold graph sm1 [ aInst; bInst ]
    Assert.False(folded.entries.[aInst].expanded)
    Assert.False(folded.entries.[bInst].expanded)

[<Fact>]
let ``iterativeDeepenFold does nothing when nothing is unfolded`` () =
    let graph, cont, _ = buildDeepChain ()
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let folded = iterativeDeepenFold graph siteMap [ aInst ]
    Assert.Same(siteMap, folded)

[<Fact>]
let ``iterativeDeepenFold round trip restores the unfolded levels`` () =
    let graph, cont, _ = buildDeepChain ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let aInst = siteMap.entries.[siteMap.rootId].children.[0]
    let unfold sm nid = iterativeDeepenUnfold graph sm nid [ aInst ]
    let sm1, n1 = unfold siteMap nextId
    let sm2, n2 = unfold sm1 n1
    let sm3, _ = unfold sm2 n2
    let back2 = iterativeDeepenFold graph sm3 [ aInst ]
    Assert.Equal<NodeId list>(expandedNodeIds sm2, expandedNodeIds back2)
    let back1 = iterativeDeepenFold graph back2 [ aInst ]
    Assert.Equal<NodeId list>(expandedNodeIds sm1, expandedNodeIds back1)
    let back0 = iterativeDeepenFold graph back1 [ aInst ]
    Assert.Equal<NodeId list>(expandedNodeIds siteMap, expandedNodeIds back0)
    let again = iterativeDeepenFold graph back0 [ aInst ]
    Assert.Equal<NodeId list>(expandedNodeIds siteMap, expandedNodeIds again)

// ---------------------------------------------------------------------------
// SiteMapOps.foldExpandedMembers
// ---------------------------------------------------------------------------

[<Fact>]
let ``foldExpandedMembers collapses all when any frontier member is expanded`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.entries.[siteMap.rootId]
    let aInst, bInst = root.children.[0], root.children.[1]
    let sm1, next1 = expandEntry aInst graph siteMap nextId
    let sm2, _ = expandEntry bInst graph sm1 next1
    match foldExpandedMembers sm2 [ aInst; bInst ] with
    | None -> Assert.True(false, "expected fold")
    | Some folded ->
        Assert.False(folded.entries.[aInst].expanded)
        Assert.False(folded.entries.[bInst].expanded)

[<Fact>]
let ``foldExpandedMembers folds expanded sibling even if another is collapsed`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.entries.[siteMap.rootId]
    let aInst, bInst = root.children.[0], root.children.[1]
    let sm1, _ = expandEntry bInst graph siteMap nextId
    match foldExpandedMembers sm1 [ aInst; bInst ] with
    | None -> Assert.True(false, "expected fold")
    | Some folded ->
        Assert.False(folded.entries.[aInst].expanded)
        Assert.False(folded.entries.[bInst].expanded)

[<Fact>]
let ``foldExpandedMembers returns None when none are expanded`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let root = siteMap.entries.[siteMap.rootId]
    let aInst, bInst = root.children.[0], root.children.[1]
    Assert.True(foldExpandedMembers siteMap [ aInst; bInst ] |> Option.isNone)
    let sm1, _ = expandEntry aInst graph siteMap nextId
    // only collapsed b in frontier
    Assert.True(foldExpandedMembers sm1 [ bInst ] |> Option.isNone)

// ---------------------------------------------------------------------------
// SiteMapOps.buildOccurrenceIndex
// ---------------------------------------------------------------------------

[<Fact>]
let ``SiteMap buildOccurrenceIndex maps each nodeId to its instanceIds`` () =
    let graph, cont, ids = buildNested ()
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let index = buildOccurrenceIndex siteMap
    Assert.Equal(3, index.Count) // cont, a, b
    Assert.True(index.ContainsKey cont)
    Assert.True(index.ContainsKey ids.[0]) // a
    Assert.True(index.ContainsKey ids.[1]) // b
    // Each appears exactly once
    for KeyValue(_, instIds) in index do
        Assert.Equal(1, instIds.Length)

// ---------------------------------------------------------------------------
// SiteMapOps.getVisibleRowIds
// ---------------------------------------------------------------------------

[<Fact>]
let ``SiteMap getVisibleRowIds shows only top-level when all collapsed`` () =
    let graph, cont, ids = buildNested ()
    let siteMap, _ = buildSiteMapFrom graph cont (Sid 0)
    let visible = getVisibleRowIds siteMap
    Assert.Equal(2, visible.Length)
    Assert.Equal(ids.[0], visible.[0])
    Assert.Equal(ids.[1], visible.[1])

[<Fact>]
let ``SiteMap getVisibleRowIds shows children of expanded node`` () =
    let graph, cont, ids = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]
    let expanded, _ = expandEntry aInstId graph siteMap nextId
    let visible = getVisibleRowIds expanded
    // a, a1, a2, b
    Assert.Equal(4, visible.Length)
    Assert.Equal(ids.[0], visible.[0])
    Assert.Equal(ids.[2], visible.[1])
    Assert.Equal(ids.[3], visible.[2])
    Assert.Equal(ids.[1], visible.[3])

// ---------------------------------------------------------------------------
// outlineDisplayText
// ---------------------------------------------------------------------------

[<Fact>]
let ``outlineDisplayText uses text for owned special directory when available`` () =
    let node =
        Node.Create(
            NodeId.New(),
            text = "folder",
            name = Filename.Ok "my-docs",
            kind = Special Directory,
            updateTime = NodeUpdateTime.now ())
    Assert.Equal("folder", outlineDisplayText node)

[<Fact>]
let ``outlineDisplayText falls back to name for owned special directory when text empty`` () =
    let node =
        Node.Create(
            NodeId.New(),
            name = Filename.Ok "my-docs",
            kind = Special Directory,
            updateTime = NodeUpdateTime.now ())
    Assert.Equal("my-docs", outlineDisplayText node)

[<Fact>]
let ``outlineDisplayText keeps trash label from text`` () =
    let graph = Graph.create ()
    let node = graph.nodes.[Graph.trashId]
    Assert.Equal("Trash", outlineDisplayText node)

// ---------------------------------------------------------------------------
// planPatchDOM
// ---------------------------------------------------------------------------

/// Build a cache set containing all currently visible instanceIds.
let buildCacheSet (siteMap: SiteMap) : Set<SiteId> =
    getVisibleInstanceIds siteMap |> Set.ofList

[<Fact>]
let ``planPatchDOM text change produces SetText patch and no CreateRow`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let oldModel = emptyModelAt graph cont
    // Change the text of the second node
    let targetId = ids.[1]

    let newNode =
        { graph.nodes.[targetId] with
            text = "b-edited" }

    let newGraph = fromExisting graph (Map.add targetId newNode graph.nodes)

    let newModel = { oldModel with graph = newGraph }
    let cachedInstIds = buildCacheSet oldModel.siteMap

    let mutations = planPatchDOM oldModel newModel cachedInstIds

    let textPatches =
        mutations
        |> List.collect (fun m ->
            match m with
            | PatchRow(_, patches) ->
                patches
                |> List.filter (function
                    | SetText _ -> true
                    | _ -> false)
            | _ -> [])

    let creates =
        mutations
        |> List.filter (function
            | CreateRow _ -> true
            | _ -> false)

    Assert.Equal(1, textPatches.Length) // exactly K=1 DOM text update
    Assert.Equal(0, creates.Length) // no new elements created

[<Fact>]
let ``planPatchDOM name change produces SetNodeName patch`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let oldModel = emptyModelAt graph cont
    let targetId = ids.[1]
    let oldNode = graph.nodes.[targetId]

    let newNode =
        { oldNode with
            name = Filename.Ok "renamed.txt" }

    let newGraph = fromExisting graph (Map.add targetId newNode graph.nodes)
    let newModel = { oldModel with graph = newGraph }
    let cachedInstIds = buildCacheSet oldModel.siteMap

    let mutations = planPatchDOM oldModel newModel cachedInstIds

    let namePatches =
        mutations
        |> List.collect (fun m ->
            match m with
            | PatchRow(_, patches) ->
                patches
                |> List.filter (function
                    | SetNodeName _ -> true
                    | _ -> false)
            | _ -> [])

    Assert.Equal(1, namePatches.Length)
    match namePatches.[0] with
    | SetNodeName "renamed.txt" -> ()
    | other -> Assert.Fail(sprintf "unexpected patch %A" other)

[<Fact>]
let ``planPatchDOM expand inserts correct child count`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0] // "a" has 2 children: a1, a2

    let oldModel = emptyModelAt graph cont // "a" collapsed
    // Expand "a" in the new model
    let newSiteMap, newNextId = expandEntry aInstId graph siteMap nextId

    let newModel =
        { oldModel with
            siteMap = newSiteMap
            nextSiteId = newNextId }

    let cachedInstIds = buildCacheSet oldModel.siteMap

    let mutations = planPatchDOM oldModel newModel cachedInstIds

    let creates =
        mutations
        |> List.filter (function
            | CreateRow _ -> true
            | _ -> false)

    Assert.Equal(2, creates.Length) // a1 and a2

[<Fact>]
let ``planPatchDOM CreateRow for visible Absent child id`` () =
    let graph0 = Graph.create ()
    let parentId = NodeId.New()
    let absentId = NodeId.New()
    let parent = Node.Create(parentId, text = "section", owner = graph0.root)
    let nodes = Map.add parentId parent graph0.nodes
    let oldGraph =
        Graph.fromNodes graph0.root nodes (Map.add parentId [] graph0.childMap)
    let newGraph =
        Graph.fromNodes
            graph0.root
            nodes
            (Map.add parentId [ ChildNode.owner absentId ] graph0.childMap)
    let oldModel = emptyModelAt oldGraph parentId
    let newSiteMap, newNextId = buildSiteMapFrom newGraph parentId (Sid 0)
    let newModel =
        { oldModel with
            graph = newGraph
            siteMap = newSiteMap
            nextSiteId = newNextId }
    let cachedInstIds = buildCacheSet oldModel.siteMap
    let mutations = planPatchDOM oldModel newModel cachedInstIds
    let absentInstId =
        newSiteMap.entries
        |> Map.pick (fun _ entry ->
            if entry.nodeId = absentId then Some entry.instanceId else None)
    let creates =
        mutations
        |> List.choose (function
            | CreateRow instId -> Some instId
            | _ -> None)
    Assert.Contains(absentInstId, creates)
    Assert.False(Map.containsKey absentId newGraph.nodes)

[<Fact>]
let ``planPatchDOM recreates row when placeholder gains Header`` () =
    let graph0 = Graph.create ()
    let parentId = NodeId.New()
    let absentId = NodeId.New()
    let parent = Node.Create(parentId, text = "section", owner = graph0.root)
    let nodes = Map.add parentId parent graph0.nodes
    let oldGraph =
        Graph.fromNodes
            graph0.root
            nodes
            (Map.add parentId [ ChildNode.owner absentId ] graph0.childMap)
    Assert.False(Map.containsKey absentId oldGraph.nodes)
    let oldModel = emptyModelAt oldGraph parentId
    let header = Node.Create(absentId, text = "arrived", owner = parentId)
    let newModel =
        { oldModel with graph = Graph.addDetachedNode header oldGraph }
    let cachedInstIds = buildCacheSet oldModel.siteMap
    let mutations = planPatchDOM oldModel newModel cachedInstIds
    let absentInstId =
        oldModel.siteMap.entries
        |> Map.pick (fun _ entry ->
            if entry.nodeId = absentId then Some entry.instanceId else None)
    Assert.True(
        mutations
        |> List.exists (function
            | RecreateRow id -> id = absentInstId
            | _ -> false))

[<Fact>]
let ``planPatchDOM collapse removes stale cache entries`` () =
    let graph, cont, _ = buildNested ()
    let siteMap, nextId = buildSiteMapFrom graph cont (Sid 0)
    let rootEntry = siteMap.entries.[siteMap.rootId]
    let aInstId = rootEntry.children.[0]

    // Start with "a" expanded
    let expandedSiteMap, newNextId = expandEntry aInstId graph siteMap nextId

    let oldModel =
        { emptyModelAt graph cont with
            siteMap = expandedSiteMap
            nextSiteId = newNextId }
    // Collapse "a" for the new model
    let collapsedSiteMap = toggleFold aInstId expandedSiteMap

    let newModel =
        { oldModel with
            siteMap = collapsedSiteMap }

    let cachedInstIds = buildCacheSet oldModel.siteMap

    let mutations = planPatchDOM oldModel newModel cachedInstIds

    let removes =
        mutations
        |> List.filter (function
            | RemoveRow _ -> true
            | _ -> false)

    Assert.Equal(2, removes.Length) // a1 and a2 evicted

[<Fact>]
let ``startEditInstanceAtPos selects instance and enters Editing with node text`` () =
    let graph, cont, ids = buildFlat [ "alpha"; "beta"; "gamma" ]
    let rootEntry = emptyModelAt graph cont |> fun m -> m.siteMap.entries.[m.siteMap.rootId]
    let betaInst = rootEntry.children.[1]
    let model = modelWithSel graph cont 0 1 0
    let result =
        startEditInstanceAtPos betaInst 3 model
        |> Option.defaultWith (fun () -> Assert.True(false); model)
    match result.selectedNodes with
    | Some sel ->
        Assert.Equal(ids.[1], focusedNodeId graph sel)
        Assert.Equal(1, sel.focus)
    | None -> Assert.True(false, "expected selection")
    match result.mode with
    | Editing (text, EditCaret.Utf16Index pos) ->
        Assert.Equal("beta", text)
        Assert.Equal(3, pos)
    | _ -> Assert.True(false, "expected Editing mode")

[<Fact>]
let ``startEditInstanceAtPos from Editing switches row and caret`` () =
    let graph, cont, ids = buildFlat [ "alpha"; "beta"; "gamma" ]
    let rootEntry = emptyModelAt graph cont |> fun m -> m.siteMap.entries.[m.siteMap.rootId]
    let alphaInst = rootEntry.children.[0]
    let betaInst = rootEntry.children.[1]
    let selectingModel = modelWithSel graph cont 0 0 0
    let editingAlpha =
        startEditInstanceAtPos alphaInst 2 selectingModel
        |> Option.defaultWith (fun () -> Assert.True(false); selectingModel)
    let result =
        startEditInstanceAtPos betaInst 5 editingAlpha
        |> Option.defaultWith (fun () -> Assert.True(false); editingAlpha)
    match result.selectedNodes with
    | Some sel ->
        Assert.Equal(ids.[1], focusedNodeId graph sel)
        Assert.Equal(1, sel.focus)
    | None -> Assert.True(false, "expected selection")
    match result.mode with
    | Editing (text, EditCaret.Utf16Index pos) ->
        Assert.Equal("beta", text)
        Assert.Equal(5, pos)
    | _ -> Assert.True(false, "expected Editing mode")

[<Fact>]
let ``startEditInstanceAtPos ignores graph root node`` () =
    let graph, _, _ = buildFlat [ "a" ]
    let model = emptyModel graph
    let result = startEditInstanceAtPos model.siteMap.rootId 0 model
    Assert.True(result.IsNone)

[<Fact>]
let ``startEditInstanceAtPos leaves Selecting when Header is absent`` () =
    let graph0, cont, ids = buildFlat [ "alpha" ]
    let graph = fromExisting graph0 (Map.remove ids.[0] graph0.nodes)
    let model = modelWithSel graph cont 0 1 0
    let instanceId = model.siteMap.entries.[model.siteMap.rootId].children.[0]
    let result =
        startEditInstanceAtPos instanceId 3 model
        |> Option.defaultWith (fun () -> Assert.True(false); model)
    match result.mode with
    | Selecting -> Assert.Equal(Selecting, result.mode)
    | _ -> Assert.True(false, "expected Selecting")

[<Fact>]
let ``planPatchDOM entering edit mode yields RecreateRow not SetText`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let oldModel = modelWithSel graph cont 0 1 0
    let targetInst = oldModel.siteMap.entries.[oldModel.siteMap.rootId].children.[1]
    let newModel =
        startEditInstanceAtPos targetInst 0 oldModel
        |> Option.defaultWith (fun () -> Assert.True(false); oldModel)
    let cachedInstIds = buildCacheSet oldModel.siteMap
    let mutations = planPatchDOM oldModel newModel cachedInstIds
    let recreates =
        mutations
        |> List.filter (function
            | RecreateRow id -> id = targetInst
            | _ -> false)
    let setTextOnTarget =
        mutations
        |> List.collect (function
            | PatchRow (id, patches) when id = targetInst ->
                patches
                |> List.filter (function
                    | SetText _ -> true
                    | _ -> false)
            | _ -> [])
    Assert.Equal(1, recreates.Length)
    Assert.Equal(0, setTextOnTarget.Length)

[<Fact>]
let ``planPatchDOM editing row text change produces SetText not RecreateRow`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let oldModel = modelWithSel graph cont 1 2 1
    let targetInst = oldModel.siteMap.entries.[oldModel.siteMap.rootId].children.[1]
    let editingModel =
        startEditInstanceAtPos targetInst 0 oldModel
        |> Option.defaultWith (fun () -> Assert.True(false); oldModel)
    let targetId = ids.[1]
    let newNode = { graph.nodes.[targetId] with text = "b+pasted" }
    let newGraph = fromExisting graph (Map.add targetId newNode graph.nodes)
    let newModel = { editingModel with graph = newGraph }
    let cachedInstIds = buildCacheSet editingModel.siteMap
    let mutations = planPatchDOM editingModel newModel cachedInstIds
    let recreates =
        mutations
        |> List.filter (function
            | RecreateRow id -> id = targetInst
            | _ -> false)
    let setTextOnTarget =
        mutations
        |> List.collect (function
            | PatchRow (id, patches) when id = targetInst ->
                patches
                |> List.choose (function
                    | SetText t -> Some t
                    | _ -> None)
            | _ -> [])
    Assert.Equal(0, recreates.Length)
    Assert.Equal(1, setTextOnTarget.Length)
    Assert.Equal("b+pasted", setTextOnTarget.[0])

[<Fact>]
let ``planPatchDOM remounts edit when cached sibling slides into old edit index`` () =
    let graph, cont, ids = buildFlat [ "hello"; "suffix"; "sib" ]
    let suffix, sib = ids.[1], ids.[2]
    let oldModel =
        let m = modelWithSel graph cont 1 2 1
        { m with mode = Editing ("lo", EditCaret.Utf16Index 0) }
    let suffixInst =
        oldModel.siteMap.entries.[oldModel.siteMap.rootId].children.[1]
    Assert.Equal(suffix, oldModel.siteMap.entries.[suffixInst].nodeId)
    Assert.True(isEditingEntry oldModel oldModel.siteMap.entries.[suffixInst])
    let kids = Graph.children graph cont
    let withoutSuffix =
        Graph.replace cont 1 [ kids.[1] ] [] graph
        |> ModelBuilder.requireOk "drop suffix"
    let newSite, nextId =
        reconcileSiteMapFrom
            withoutSuffix cont oldModel.siteMap oldModel.nextSiteId
    let newModel =
        { oldModel with
            graph = withoutSuffix
            siteMap = newSite
            nextSiteId = nextId
            selectedNodes =
                Some
                    { range =
                        { parent = newSite.entries.[newSite.rootId]
                          start = 1
                          endd = 2 }
                      focus = 1 } }
    let sibInst =
        newModel.siteMap.entries.[newModel.siteMap.rootId].children.[1]
    Assert.Equal(sib, newModel.siteMap.entries.[sibInst].nodeId)
    Assert.True(Set.contains sibInst (buildCacheSet oldModel.siteMap))
    Assert.True(isEditingEntry newModel newModel.siteMap.entries.[sibInst])
    let mutations =
        planPatchDOM oldModel newModel (buildCacheSet oldModel.siteMap)
    let recreatesSib =
        mutations
        |> List.exists (function
            | RecreateRow id -> id = sibInst
            | _ -> false)
    let patchesSib =
        mutations
        |> List.exists (function
            | PatchRow (id, _) -> id = sibInst
            | _ -> false)
    Assert.True(
        recreatesSib,
        "sibling that inherited edit must remount #edit-input")
    Assert.False(patchesSib)

[<Fact>]
let ``SiteEntry.childIndex matches sibling order under parent`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let m = emptyModelAt graph cont
    let root = m.siteMap.entries.[m.siteMap.rootId]
    Assert.Equal(0, root.childIndex)
    root.children
    |> List.iteri (fun i id -> Assert.Equal(i, m.siteMap.entries.[id].childIndex))

[<Fact>]
let ``planPatchDOM selection move emits only affected row patches`` () =
    let texts = [ for i in 1 .. 40 -> sprintf "n%d" i ]
    let graph, cont, _ = buildFlat texts
    let oldModel = modelWithSel graph cont 0 1 0
    let newModel = moveSelectionBy 1 oldModel
    Assert.True(oldModel.selectedNodes <> newModel.selectedNodes)
    let cachedInstIds = buildCacheSet oldModel.siteMap
    let visibleCount = getVisibleInstanceIds oldModel.siteMap |> List.length
    let mutations = planPatchDOM oldModel newModel cachedInstIds
    let structural =
        mutations
        |> List.filter (function
            | CreateRow _
            | RemoveRow _
            | RecreateRow _ -> true
            | _ -> false)
    let nonEmptyPatches =
        mutations
        |> List.choose (function
            | PatchRow (id, patches) when not patches.IsEmpty -> Some id
            | _ -> None)
    Assert.Equal(0, structural.Length)
    Assert.False(
        needsDomOrderWalk oldModel newModel mutations,
        "selection-only CursorUp/Down must keep the non-structural patchDOM fast path")
    Assert.True(
        mutations.Length < visibleCount / 2,
        sprintf "expected selection fast path; got %d mutations for %d visible" mutations.Length visibleCount)
    Assert.True(
        nonEmptyPatches.Length <= 4,
        sprintf "expected few class patches; got %d" nonEmptyPatches.Length)
    Assert.Contains("amb-focused",
        mutations
        |> List.collect (function
            | PatchRow (_, patches) ->
                patches
                |> List.choose (function
                    | SetClassName c -> Some c
                    | _ -> None)
            | _ -> [])
        |> String.concat " ")

[<Fact>]
let ``planPatchDOM sibling reorder needs DOM order walk without Create Remove Recreate`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let oldModel = modelWithSel graph cont 1 2 1
    let oldChildren = Graph.children graph cont
    // Move selected "b" up among siblings: [a;b;c] -> [b;a;c]
    let reordered = [ oldChildren.[1]; oldChildren.[0]; oldChildren.[2] ]
    let graph2 =
        Graph.replace cont 0 oldChildren reordered graph
        |> ModelBuilder.requireOk "sibling reorder"
    let siteMap2, nextId2 =
        reconcileSiteMapFrom graph2 cont oldModel.siteMap oldModel.nextSiteId
    let rootEntry = siteMap2.entries.[siteMap2.rootId]
    let newModel =
        { oldModel with
            graph = graph2
            siteMap = siteMap2
            nextSiteId = nextId2
            selectedNodes =
                Some
                    { range = { parent = rootEntry; start = 0; endd = 1 }
                      focus = 0 } }
    let oldVisible = getVisibleInstanceIds oldModel.siteMap
    let newVisible = getVisibleInstanceIds newModel.siteMap
    Assert.True(oldVisible <> newVisible, "visible preorder must change after sibling reorder")
    Assert.Equal(ids.[1], siteMap2.entries.[rootEntry.children.[0]].nodeId)
    Assert.Equal(ids.[0], siteMap2.entries.[rootEntry.children.[1]].nodeId)
    let cachedInstIds = buildCacheSet oldModel.siteMap
    let mutations = planPatchDOM oldModel newModel cachedInstIds
    let structural =
        mutations
        |> List.filter (function
            | CreateRow _
            | RemoveRow _
            | RecreateRow _ -> true
            | _ -> false)
    Assert.Equal(0, structural.Length)
    Assert.True(
        needsDomOrderWalk oldModel newModel mutations,
        "MoveUp-style sibling reorder must force DOM order walk even with PatchRow-only plan")

[<Fact>]
let ``planPatchDOM sibling reorder down needs DOM order walk`` () =
    let graph, cont, ids = buildFlat [ "a"; "b"; "c" ]
    let oldModel = modelWithSel graph cont 0 1 0
    let oldChildren = Graph.children graph cont
    // Move selected "a" down: [a;b;c] -> [b;a;c]
    let reordered = [ oldChildren.[1]; oldChildren.[0]; oldChildren.[2] ]
    let graph2 =
        Graph.replace cont 0 oldChildren reordered graph
        |> ModelBuilder.requireOk "sibling reorder down"
    let siteMap2, nextId2 =
        reconcileSiteMapFrom graph2 cont oldModel.siteMap oldModel.nextSiteId
    let rootEntry = siteMap2.entries.[siteMap2.rootId]
    let newModel =
        { oldModel with
            graph = graph2
            siteMap = siteMap2
            nextSiteId = nextId2
            selectedNodes =
                Some
                    { range = { parent = rootEntry; start = 1; endd = 2 }
                      focus = 1 } }
    Assert.Equal(ids.[1], siteMap2.entries.[rootEntry.children.[0]].nodeId)
    Assert.Equal(ids.[0], siteMap2.entries.[rootEntry.children.[1]].nodeId)
    let mutations = planPatchDOM oldModel newModel (buildCacheSet oldModel.siteMap)
    let structural =
        mutations
        |> List.filter (function
            | CreateRow _
            | RemoveRow _
            | RecreateRow _ -> true
            | _ -> false)
    Assert.Equal(0, structural.Length)
    Assert.True(needsDomOrderWalk oldModel newModel mutations)

// ---------------------------------------------------------------------------
// Page / Home — cursorLevel*, shiftPg*, cursorViewRoot*
// ---------------------------------------------------------------------------

[<Fact>]
let ``cursorLevelEnd selects last sibling under same parent`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 0 1 0
    let result = cursorLevelEnd model

    match result.selectedNodes with
    | Some sel ->
        Assert.Equal(2, sel.range.start)
        Assert.Equal(3, sel.range.endd)
        Assert.Equal(2, sel.focus)
    | None -> Assert.True(false, "Expected Some")

[<Fact>]
let ``cursorLevelEnd descends into expanded children of last sibling`` () =
    let graph, cont, ids = buildNested ()
    let b1NodeId = ids.[4]
    let m = emptyModelAt graph cont
    let rootEntry = m.siteMap.entries.[m.siteMap.rootId]
    let bInst = rootEntry.children.[1]
    let sm2, nextId2 = expandEntry bInst graph m.siteMap m.nextSiteId
    let model =
        { m with
            siteMap = sm2
            nextSiteId = nextId2
            selectedNodes =
                Some { range = { parent = rootEntry; start = 0; endd = 1 }; focus = 0 } }
    let result = cursorLevelEnd model

    match result.selectedNodes with
    | Some sel ->
        let focusedInstId = sel.range.parent.children.[sel.focus]
        let focusedEntry = result.siteMap.entries.[focusedInstId]
        Assert.Equal(b1NodeId, focusedEntry.nodeId)
    | None -> Assert.True(false, "Expected Some")

[<Fact>]
let ``cursorLevelStart selects first sibling under same parent`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 2 3 2
    let result = cursorLevelStart model

    match result.selectedNodes with
    | Some sel ->
        Assert.Equal(0, sel.range.start)
        Assert.Equal(1, sel.range.endd)
        Assert.Equal(0, sel.focus)
    | None -> Assert.True(false, "Expected Some")

[<Fact>]
let ``shiftPgDown reaches full sibling span`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 0 1 0
    let result = shiftPgDown model

    match result.selectedNodes with
    | Some sel ->
        Assert.Equal(0, sel.range.start)
        Assert.Equal(3, sel.range.endd)
        Assert.Equal(2, sel.focus)
    | None -> Assert.True(false, "Expected Some")

[<Fact>]
let ``cursorViewRootFirstChild selects first root child`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 1 2 1
    let result = cursorViewRootFirstChild model

    match result.selectedNodes with
    | Some sel ->
        Assert.Equal(0, sel.range.start)
        Assert.Equal(1, sel.range.endd)
    | None -> Assert.True(false, "Expected Some")

[<Fact>]
let ``cursorViewRootLastChild selects last root child`` () =
    let graph, cont, _ = buildFlat [ "a"; "b"; "c" ]
    let model = modelWithSel graph cont 0 1 0
    let result = cursorViewRootLastChild model

    match result.selectedNodes with
    | Some sel ->
        Assert.Equal(2, sel.range.start)
        Assert.Equal(3, sel.range.endd)
    | None -> Assert.True(false, "Expected Some")

// ---------------------------------------------------------------------------
// ViewModelSearch.searchPickSetRoot (Find /)
// ---------------------------------------------------------------------------

let private searchHit (graph: Graph) (nodeId: NodeId) : NodeSearchResult =
    let n = graph.nodes.[nodeId]
    { nodeId = nodeId; text = n.text; name = n.name }

[<Fact>]
let ``searchPickSetRoot leaf fallback zooms parent and selects target`` () =
    let graph, cont, ids = buildNested ()
    let a = ids.[0]
    let a1 = ids.[2]
    let model = emptyModelAt graph cont
    let result = ViewModelSearch.searchPickSetRoot (searchHit graph a1) model |> fst

    Assert.Equal(a, result.zoomRoot)
    Assert.Equal(a, result.siteMap.entries.[result.siteMap.rootId].nodeId)
    Assert.True(result.siteMap.entries.[result.siteMap.rootId].expanded)
    let selectedId =
        result.selectedNodes |> Option.map (focusedNodeId result.graph)
    Assert.Equal(Some a1, selectedId)
    Assert.Equal(Selecting, result.mode)

[<Fact>]
let ``searchPickSetRoot leaf fallback selects non-first sibling not first child`` () =
    let graph, cont, ids = buildNested ()
    let a = ids.[0]
    let a2 = ids.[3]
    let model = emptyModelAt graph cont
    let result = ViewModelSearch.searchPickSetRoot (searchHit graph a2) model |> fst

    Assert.Equal(a, result.zoomRoot)
    let selectedId =
        result.selectedNodes |> Option.map (focusedNodeId result.graph)
    Assert.Equal(Some a2, selectedId)

[<Fact>]
let ``searchPickSetRoot with children zooms target and selects first child`` () =
    let graph, cont, ids = buildNested ()
    let a = ids.[0]
    let a1 = ids.[2]
    let model = emptyModelAt graph cont
    let result = ViewModelSearch.searchPickSetRoot (searchHit graph a) model |> fst

    Assert.Equal(a, result.zoomRoot)
    Assert.False((Graph.children result.graph a).IsEmpty)
    let selectedId =
        result.selectedNodes |> Option.map (focusedNodeId result.graph)
    Assert.Equal(Some a1, selectedId)

[<Fact>]
let ``searchPickSetRoot reframes outside prior zoom when hit is not under zoom root`` () =
    let graph, cont, ids = buildNested ()
    let b = ids.[1]
    let a = ids.[0]
    let a1 = ids.[2]
    let zoomSiteMap, nextId = buildSiteMapFrom graph b (Sid 0)
    let model =
        { (emptyModelAt graph cont) with
            zoomRoot = b
            siteMap = zoomSiteMap
            nextSiteId = nextId }

    let result = ViewModelSearch.searchPickSetRoot (searchHit graph a1) model |> fst

    Assert.Equal(a, result.zoomRoot)
    let selectedId =
        result.selectedNodes |> Option.map (focusedNodeId result.graph)
    Assert.Equal(Some a1, selectedId)

let private buildSharedRefLink () : Graph * NodeId * NodeId * NodeId =
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "ownerParent"; "refParent"; "shared" ] graph0
    let ownerParent = ids.[0]
    let refParent = ids.[1]
    let shared = ids.[2]
    let graph2 =
        Graph.replace graph0.root 0 [] (owned [ ownerParent; refParent ]) graph1
        |> ModelBuilder.requireOk "buildSharedRefLink.root"
    let graph3 =
        Graph.replace ownerParent 0 [] (owned [ shared ]) graph2
        |> ModelBuilder.requireOk "buildSharedRefLink.owner"
    let graph4 =
        Graph.replace refParent 0 [] [ ChildNode.reference shared ] graph3
        |> ModelBuilder.requireOk "buildSharedRefLink.ref"
    graph4, ownerParent, refParent, shared

[<Fact>]
let ``tryReframeZoomAtOwnerParent follows focus owner not structural parent`` () =
    let graph, ownerParent, refParent, shared = buildSharedRefLink ()
    let model = modelWithSel graph refParent 0 1 0

    Assert.Equal(refParent, model.zoomRoot)
    Assert.Equal(shared, focusedNodeId graph model.selectedNodes.Value)

    match tryReframeZoomAtOwnerParent graph shared model.nextSiteId with
    | None -> Assert.True(false, "Expected Some")
    | Some (zoomRoot, siteMap, _nextId, sel) ->
        Assert.Equal(ownerParent, zoomRoot)
        Assert.Equal(ownerParent, siteMap.entries.[siteMap.rootId].nodeId)
        let selectedId = sel |> Option.map (focusedNodeId graph)
        Assert.Equal(Some shared, selectedId)

[<Fact>]
let ``focusNode prefers owner parent over ref parent`` () =
    let graph, ownerParent, refParent, shared = buildSharedRefLink ()
    let model = emptyModelAt graph refParent
    let result = focusNode shared model
    Assert.Equal(ownerParent, result.zoomRoot)
    let selectedId =
        result.selectedNodes |> Option.map (focusedNodeId result.graph)
    Assert.Equal(Some shared, selectedId)

[<Fact>]
let ``tryFocusNodeOccurrence falls back to ref occurrence without owner`` () =
    let graph0 = Graph.create ()
    let childId = NodeId.New()
    let child = Node.Create(childId, text = "ref-only")
    let graph =
        graph0
        |> Graph.addDetachedNode child
        |> appendKids Graph.rootId [ ChildNode.reference childId ]
    match tryFocusNodeOccurrence graph childId (Sid 0) with
    | None -> Assert.True(false, "Expected Some")
    | Some (zoomRoot, _siteMap, _nextId, sel) ->
        Assert.Equal(Graph.rootId, zoomRoot)
        let selectedId = sel |> Option.map (focusedNodeId graph)
        Assert.Equal(Some childId, selectedId)

let private buildSharedRefLinkNonLeaf () : Graph * NodeId * NodeId * NodeId =
    let graph0, ownerParent, refParent, shared = buildSharedRefLink ()
    let graph1, childIds = ModelBuilder.createNodes [ "under" ] graph0
    let under = childIds.[0]
    let graph2 =
        Graph.replace shared 0 [] (owned [ under ]) graph1
        |> ModelBuilder.requireOk "buildSharedRefLinkNonLeaf.under"
    graph2, ownerParent, refParent, shared

[<Fact>]
let ``zoom ingress round-trip returns to Ref parent for shared node`` () =
    let graph, ownerParent, refParent, shared = buildSharedRefLinkNonLeaf ()
    let model0 = modelWithSel graph refParent 0 1 0
    let sel = model0.selectedNodes.Value
    Assert.Equal(shared, focusedNodeId graph sel)
    Assert.False((Graph.children graph shared).IsEmpty)

    let ingress =
        tryZoomInIngress false sel model0.siteMap shared |> Option.get
    Assert.Equal((refParent, 0), ingress)
    let stack =
        pushZoomIngress model0.zoomRoot shared ingress model0.zoomIngress
    Assert.Equal<(NodeId * int) list>([ (refParent, 0) ], stack)

    match resolveZoomOutParent graph shared stack with
    | None -> Assert.True(false, "Expected Some")
    | Some (parentId, index, rest) ->
        Assert.Equal(refParent, parentId)
        Assert.Equal(0, index)
        Assert.Equal<(NodeId * int) list>([], rest)
        // When parentByChild prefers Owner, ingress still restores Ref.
        match Graph.tryFindParentAndIndex shared graph with
        | Some (canonical, _) when canonical = ownerParent ->
            Assert.NotEqual(canonical, parentId)
        | _ -> ()

[<Fact>]
let ``pushZoomIngress collapses when zooming into an ancestor via Ref`` () =
    // cont -owns-> a -owns-> b -refs-> a
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "container"; "a"; "b" ] graph0
    let cont = ids.[0]
    let a = ids.[1]
    let b = ids.[2]
    let graph2 =
        Graph.replace graph0.root 0 [] (owned [ cont ]) graph1
        |> ModelBuilder.requireOk "root->cont"
    let graph3 =
        Graph.replace cont 0 [] (owned [ a ]) graph2
        |> ModelBuilder.requireOk "cont->a"
    let graph4 =
        Graph.replace a 0 [] (owned [ b ]) graph3
        |> ModelBuilder.requireOk "a->b"
    let graph5 =
        Graph.replace b 0 [] [ ChildNode.reference a ] graph4
        |> ModelBuilder.requireOk "b-ref->a"

    let stackAtA = pushZoomIngress cont a (cont, 0) []
    Assert.Equal<(NodeId * int) list>([ (cont, 0) ], stackAtA)

    let stackAtB = pushZoomIngress a b (a, 0) stackAtA
    Assert.Equal<(NodeId * int) list>([ (a, 0); (cont, 0) ], stackAtB)

    // Zoom into ancestor `a` via the Ref under `b` — must not push (b,_) or cycle.
    let stackBackAtA = pushZoomIngress b a (b, 0) stackAtB
    Assert.Equal<(NodeId * int) list>([ (cont, 0) ], stackBackAtA)

    match resolveZoomOutParent graph5 a stackBackAtA with
    | None -> Assert.True(false, "Expected Some")
    | Some (parentId, _, rest) ->
        Assert.Equal(cont, parentId)
        Assert.Equal<(NodeId * int) list>([], rest)

[<Fact>]
let ``ownerPathIngress walks owner chain to root`` () =
    let graph, cont, ids = buildNested ()
    let a = ids.[0]
    let a1 = ids.[2]
    let path = ownerPathIngress graph a1
    Assert.Equal(a, fst path.[0])
    Assert.Equal(0, snd path.[0])
    Assert.Equal(cont, fst path.[1])
    Assert.Equal(0, snd path.[1])
    Assert.Equal(graph.root, fst path.[2])
    Assert.Equal<string list>(
        [ "ROOT"; "container"; "a"; "a1" ],
        zoomIngressPathTexts graph a1 path)

[<Fact>]
let ``tryZoomToIngressPathNode jumps to middle ancestor`` () =
    let graph, cont, ids = buildNested ()
    let a = ids.[0]
    let a1 = ids.[2]
    let stack = ownerPathIngress graph a1
    match tryZoomToIngressPathNode graph a1 stack cont with
    | None -> Assert.True(false, "Expected Some")
    | Some (zoomRoot, index, rest) ->
        Assert.Equal(cont, zoomRoot)
        Assert.Equal(0, index)
        Assert.Equal(graph.root, fst rest.[0])
        match tryZoomToIngressPathNode graph a1 stack a with
        | None -> Assert.True(false, "Expected Some for a")
        | Some (zoomRoot2, index2, rest2) ->
            Assert.Equal(a, zoomRoot2)
            Assert.Equal(0, index2)
            Assert.Equal(cont, fst rest2.[0])

[<Fact>]
let ``tryZoomToIngressPathNode None for current zoom root`` () =
    let graph, cont, ids = buildNested ()
    let a1 = ids.[2]
    let stack = ownerPathIngress graph a1
    Assert.True(tryZoomToIngressPathNode graph a1 stack a1 |> Option.isNone)

[<Fact>]
let ``zoomIngressPathTexts follows ingress then zoom root`` () =
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "container"; "a"; "b" ] graph0
    let cont = ids.[0]
    let a = ids.[1]
    let b = ids.[2]
    let graph2 =
        Graph.replace graph0.root 0 [] (owned [ cont ]) graph1
        |> ModelBuilder.requireOk "root->cont"
    let graph3 =
        Graph.replace cont 0 [] (owned [ a ]) graph2
        |> ModelBuilder.requireOk "cont->a"
    let graph4 =
        Graph.replace a 0 [] (owned [ b ]) graph3
        |> ModelBuilder.requireOk "a->b"

    let stack = [ (a, 0); (cont, 0) ]
    Assert.Equal<NodeId list>([ cont; a; b ], zoomIngressPathIds b stack)
    Assert.Equal<string list>(
        [ "container"; "a"; "b" ],
        zoomIngressPathTexts graph4 b stack)

[<Fact>]
let ``searchPickSetRoot seeds owner ingress for shared zoom-out`` () =
    let graph, ownerParent, _refParent, shared = buildSharedRefLinkNonLeaf ()
    let model = emptyModelAt graph graph.root
    let result =
        ViewModelSearch.searchPickSetRoot (searchHit graph shared) model |> fst

    Assert.Equal(shared, result.zoomRoot)
    Assert.Equal<(NodeId * int) list>(
        ownerPathIngress graph shared, result.zoomIngress)

    match resolveZoomOutParent result.graph result.zoomRoot result.zoomIngress with
    | None -> Assert.True(false, "Expected Some")
    | Some (parentId, index, rest) ->
        Assert.Equal(ownerParent, parentId)
        Assert.Equal<(NodeId * int) list>(
            ownerPathIngress graph ownerParent, rest)
        let _, ownerIndex, _ = getOwnerOccurrence graph shared
        Assert.Equal(ownerIndex, index)

// ---------------------------------------------------------------------------
// EditingCaretPreserve — same Editing mode ref: the field caret stays through poll and sync.
// A one-line paste stores a new Editing value at the end of the pasted text.
// ---------------------------------------------------------------------------

[<Fact>]
let ``EditingCaretPreserve None means apply caret from model`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let m = emptyModel graph
    let editing =
        { m with mode = Editing ("hi", EditCaret.Utf16Index 1) }
    Assert.False(EditingCaretPreserve.shouldPreserveDomCaret None editing)

[<Fact>]
let ``EditingCaretPreserve false when not editing`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev = emptyModel graph
    let next = { prev with syncInfo = { prev.syncInfo with isPollingActive = true } }
    Assert.False(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)

[<Fact>]
let ``EditingCaretPreserve true when only sync fields change`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev =
        { emptyModel graph with mode = Editing ("hi", EditCaret.Utf16Index 1) }
    let next =
        { prev with
            syncInfo =
                { prev.syncInfo with
                    isPollingActive = true
                    syncState = Polling } }
    Assert.True(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)

[<Fact>]
let ``EditingCaretPreserve true when stale-empty draft becomes node text`` () =
    let graph, cont, _ = buildFlat [ "hello" ]
    let prev =
        { modelWithSel graph cont 0 1 0 with
            mode = Editing ("", EditCaret.Utf16Index 4) }
    let next = retargetEditingSelection prev
    Assert.True(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)

let private oneLinePasteUtf16End (at: int) (pastedLength: int) (nodeLength: int) : int =
    match placeAfterPaste (PasteAfterRequest.OneLine(at, pastedLength, nodeLength)) with
    | PasteAfter.EditFocus (EditCaret.Utf16Index index) -> index
    | _ -> -1

[<Fact>]
let ``empty draft one-line paste keeps the caret at the end of the pasted text`` () =
    let pasted = "hello"
    let graph, cont, ids = buildFlat [ "" ]
    let focusId = ids.[0]
    let prev =
        { modelWithSel graph cont 0 1 0 with
            mode = Editing ("", EditCaret.Utf16Index 0) }
    let nextGraph =
        Graph.setText focusId "" pasted graph
        |> ModelBuilder.requireOk "paste set text"
    let endIndex = oneLinePasteUtf16End 0 pasted.Length pasted.Length
    let next =
        { prev with
            graph = nextGraph
            mode = Editing (pasted, EditCaret.Utf16Index endIndex) }
    Assert.Equal(pasted.Length, endIndex)
    Assert.False(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)
    Assert.True(ManageFocus.shouldInvoke (Some prev) next)
    match next.mode with
    | Editing (text, EditCaret.Utf16Index index) ->
        Assert.Equal(pasted, text)
        Assert.Equal(pasted.Length, index)
    | _ -> Assert.True(false, "expected the caret at the end of the pasted text")

[<Fact>]
let ``one-line paste of a repeated span leaves the caret at the end of that span`` () =
    let pasted = "ab"
    let at = 2
    let before = "abcd"
    let after = before.Substring(0, at) + pasted + before.Substring(at)
    let graph, cont, ids = buildFlat [ before ]
    let focusId = ids.[0]
    let prev =
        { modelWithSel graph cont 0 1 0 with
            mode = Editing (before, EditCaret.Utf16Index at) }
    let nextGraph =
        Graph.setText focusId before after graph
        |> ModelBuilder.requireOk "paste set text"
    let endIndex = oneLinePasteUtf16End at pasted.Length after.Length
    let next =
        { prev with
            graph = nextGraph
            mode = Editing (after, EditCaret.Utf16Index endIndex) }
    Assert.Equal("ababcd", after)
    Assert.Equal(4, endIndex)
    Assert.False(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)
    match next.mode with
    | Editing (text, EditCaret.Utf16Index index) ->
        Assert.Equal(after, text)
        Assert.Equal(4, index)
    | _ -> Assert.True(false, "expected the caret at the end of the pasted text")

[<Fact>]
let ``EditingCaretPreserve false on instance change at same index`` () =
    let graph, cont, _ = buildFlat [ "hello"; "sib" ]
    let prev = modelWithSel graph cont 0 1 0
    let parent =
        match prev.selectedNodes with
        | Some sel -> sel.range.parent
        | None -> failwith "Expected selected node"
    let helloInst = parent.children.[0]
    let sibInst = parent.children.[1]
    let prevEditing =
        { prev with mode = Editing ("TYPED", EditCaret.Utf16Index 4) }
    let next =
        { prevEditing with
            selectedNodes =
                Some
                    { range =
                        { parent = { parent with children = [ sibInst ] }
                          start = 0
                          endd = 1 }
                      focus = 0 }
            mode = Editing ("TYPED", EditCaret.Utf16Index 4) }
    Assert.Equal(Some helloInst, focusedInstanceId (Option.get prevEditing.selectedNodes))
    Assert.Equal(Some sibInst, focusedInstanceId (Option.get next.selectedNodes))
    Assert.Equal(parent.instanceId, next.selectedNodes.Value.range.parent.instanceId)
    Assert.Equal(0, prevEditing.selectedNodes.Value.focus)
    Assert.Equal(0, next.selectedNodes.Value.focus)
    Assert.False(EditingCaretPreserve.shouldPreserveDomCaret (Some prevEditing) next)

[<Fact>]
let ``EditingCaretPreserve false when EditCaret in model changes`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev =
        { emptyModel graph with mode = Editing ("hi", EditCaret.Utf16Index 1) }
    let next = { prev with mode = Editing ("hi", EditCaret.Utf16Index 2) }
    Assert.False(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)

[<Fact>]
let ``EditingCaretPreserve true when graph changes but Editing mode ref unchanged`` () =
    // Poll SetUpdateTime / path-sync must not reset caret from stale EditCaret while typing.
    let graph, _, _ = buildFlat [ "hi" ]
    let prev =
        { emptyModel graph with mode = Editing ("hi", EditCaret.Utf16Index 0) }
    let g2 = Graph.fromNodes graph.root graph.nodes graph.childMap
    let next = { prev with graph = g2 }
    Assert.True(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)

[<Fact>]
let ``EditingCaretPreserve true when selection changes but Editing mode ref unchanged`` () =
    let graph, cont, ids = buildFlat [ "a"; "b" ]
    let prev =
        { modelWithSel graph cont 0 1 0 with
            mode = Editing ("a", EditCaret.Utf16Index 0) }
    let next =
        { prev with selectedNodes = singleSelection prev.graph prev.siteMap ids.[1] }
    Assert.True(EditingCaretPreserve.shouldPreserveDomCaret (Some prev) next)

// ---------------------------------------------------------------------------
// ManageFocus — gate manageFocus to mode / focused-site transitions
// ---------------------------------------------------------------------------

[<Fact>]
let ``ManageFocus None means invoke`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let m = emptyModel graph
    Assert.True(ManageFocus.shouldInvoke None m)

[<Fact>]
let ``ManageFocus false when only sync fields change while Editing`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev =
        { emptyModel graph with mode = Editing ("hi", EditCaret.Utf16Index 1) }
    let next =
        { prev with
            syncInfo =
                { prev.syncInfo with
                    isPollingActive = true
                    syncState = Polling } }
    Assert.False(ManageFocus.shouldInvoke (Some prev) next)

[<Fact>]
let ``ManageFocus false when graph changes but mode and focus site unchanged`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev =
        { emptyModel graph with mode = Editing ("hi", EditCaret.Utf16Index 0) }
    let g2 = Graph.fromNodes graph.root graph.nodes graph.childMap
    let next = { prev with graph = g2 }
    Assert.False(ManageFocus.shouldInvoke (Some prev) next)

[<Fact>]
let ``ManageFocus true when EditCaret in model changes`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev =
        { emptyModel graph with mode = Editing ("hi", EditCaret.Utf16Index 1) }
    let next = { prev with mode = Editing ("hi", EditCaret.Utf16Index 2) }
    Assert.True(ManageFocus.shouldInvoke (Some prev) next)

[<Fact>]
let ``ManageFocus true when entering Editing`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev = emptyModel graph
    let next = { prev with mode = Editing ("hi", EditCaret.EndOfText) }
    Assert.True(ManageFocus.shouldInvoke (Some prev) next)

[<Fact>]
let ``ManageFocus true when focused site changes`` () =
    let graph, cont, ids = buildFlat [ "a"; "b" ]
    let prev = modelWithSel graph cont 0 1 0
    let next =
        { prev with selectedNodes = singleSelection prev.graph prev.siteMap ids.[1] }
    Assert.True(ManageFocus.shouldInvoke (Some prev) next)

[<Fact>]
let ``ManageFocus false when Selecting and only sync fields change`` () =
    let graph, _, _ = buildFlat [ "hi" ]
    let prev = emptyModel graph
    let next = { prev with syncInfo = { prev.syncInfo with isPollingActive = true } }
    Assert.False(ManageFocus.shouldInvoke (Some prev) next)

// ---------------------------------------------------------------------------
// TRASH semantics – bootstrap, delete classification, and behaviour
// ---------------------------------------------------------------------------

[<Fact>]
let ``Graph.create bootstraps TRASH under root as Directory with TRASH name`` () =
    let graph = Graph.create ()
    let trashChildOpt =
        Graph.children graph graph.root
        |> List.tryFind (fun c -> c.id = Graph.trashId && c.ref = Ownership.Owner)
    Assert.True(trashChildOpt.IsSome)
    let trashNode = graph.nodes.[Graph.trashId]
    match trashNode.kind with
    | Special Directory -> Assert.Equal(Filename.Ok "TRASH", trashNode.name)
    | _ -> Assert.True(false, "Trash node must have kind = Special Directory")

[<Fact>]
let ``Graph.create bootstraps SYSTEM under root as Directory with SYSTEM name`` () =
    let graph = Graph.create ()
    let systemChildOpt =
        Graph.children graph graph.root
        |> List.tryFind (fun c -> c.id = Graph.systemId && c.ref = Ownership.Owner)
    Assert.True(systemChildOpt.IsSome)
    let systemNode = graph.nodes.[Graph.systemId]
    match systemNode.kind with
    | Special Directory -> Assert.Equal(Filename.Ok "SYSTEM", systemNode.name)
    | _ -> Assert.True(false, "System node must have kind = Special Directory")

[<Fact>]
let ``Graph.replace rejects wiping all root children and leaves root unchanged`` () =
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "a" ] graph0
    let a = ids.[0]
    let graph2 =
        Graph.replace graph1.root 0 [] (owned [ a ]) graph1
        |> ModelBuilder.requireOk "root->a"
    let rootId = graph2.root
    let rootChildrenBefore = Graph.children graph2 rootId
    let wipe = Graph.replace rootId 0 rootChildrenBefore [] graph2
    match wipe with
    | Ok _ -> Assert.True(false, "expected Error when removing trash owner from root")
    | Error msg ->
        Assert.Contains("cannot remove trash owner child from root", msg)
        let rootChildrenAfter = Graph.children graph2 rootId
        Assert.Equal<ChildNode list>(rootChildrenBefore, rootChildrenAfter)

[<Fact>]
let ``Graph.replace clears all children under buildFlat cont`` () =
    let graph, cont, _ids = buildFlat [ "a"; "b"; "c" ]
    let contChildren = Graph.children graph cont
    let graph2 =
        Graph.replace cont 0 contChildren [] graph
        |> ModelBuilder.requireOk "cont wipe"
    Assert.Empty(Graph.children graph2 cont)

[<Fact>]
let ``classifyDeleteForSelection marks last non-trash owner as MoveToTrash`` () =
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "a" ] graph0
    let a = ids.[0]
    let graph2 =
        Graph.replace graph1.root 0 [] (owned [ a ]) graph1
        |> ModelBuilder.requireOk "root->a"
    let model = modelWithSel graph2 graph2.root 0 1 0
    let sel =
        match model.selectedNodes with
        | Some s -> s
        | None -> failwith "expected selection"
    let classified = ViewModelDeleteOps.classifyDeleteForSelection model.graph sel.range
    Assert.Equal(1, classified.Length)
    let item = classified.Head
    Assert.Equal(a, item.child.id)
    Assert.Equal(ViewModelDeleteOps.MoveToTrash, item.action)

[<Fact>]
let ``MoveToTrash ops apply successfully and node lands under TRASH`` () =
    let graph0 = Graph.create ()
    let graph1, ids = ModelBuilder.createNodes [ "a" ] graph0
    let a = ids.[0]
    let graph2 =
        Graph.replace graph1.root 0 [] (owned [ a ]) graph1
        |> ModelBuilder.requireOk "root->a"
    let state0 : GraphAtEvent =
        { graph = graph2; eventId = EventId.zero }

    let removeOp = Op.Replace(graph2.root, owned [ a ], [])

    let trashChildren = Graph.children graph2 Graph.trashId
    let newTrashChildren = trashChildren @ [ ChildNode.owner a ]
    let addToTrashOp = Op.Replace(Graph.trashId, trashChildren, newTrashChildren)

    let change =
        { id = EventId.zero
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ removeOp; addToTrashOp ] }

    let result = SpecialNodeTestHelpers.applyChange change state0

    match result with
    | ApplyResult.Invalid(_, msg) ->
        Assert.True(false, sprintf "Expected Changed but got Invalid: %s" msg)
    | ApplyResult.Unchanged _ ->
        Assert.True(false, "Expected Changed but got Unchanged")
    | ApplyResult.Changed newState ->
        let aUnderTrash =
            Graph.children newState.graph Graph.trashId
            |> List.exists (fun c -> c.id = a && c.ref = Ownership.Owner)
        Assert.True(aUnderTrash, "node 'a' should be an Owner child of TRASH")
        let aUnderRoot =
            Graph.children newState.graph graph2.root
            |> List.exists (fun c -> c.id = a)
        Assert.False(aUnderRoot, "node 'a' should no longer be under root")
