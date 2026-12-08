module VmTestHelpers

open Gambol.Shared
open Gambol.Shared.ViewModel

/// Minimal VM — no selection, Selecting mode, siteMap from graph root.
let emptyModel (graph: Graph) : VM =
    let siteMap, nextId = buildSiteMap graph

    { graph = graph
      eventId = EventId.zero
      history = ClientHistory.clear ()
      actorLiveFocusIds = Set.empty
      selectedNodes = None
      mode = Selecting
      siteMap = siteMap
      nextSiteId = nextId
      zoomRoot = graph.root
      zoomIngress = []
      clipboard = None
      desktopCapabilities = None
      serverCapabilities = None
      desktopFileIndicator = BlankFileIndicator
      workspaceMappedLabels = Set.empty
      workspaceRoots = Map.empty
      workspaceRemotes = Map.empty
      workspaceSyncFacts = Map.empty
      pendingAutoDownloads = []
      syncInfo = { SyncInfo.initial with hasGraphAtEvent = true }
      lastCmdResult = None }

/// VM scoped to viewRoot as the display root (siteMap built from viewRoot).
let emptyModelAt (graph: Graph) (viewRoot: NodeId) : VM =
    let siteMap, nextId = buildSiteMapFrom graph viewRoot (Sid 0)

    { graph = graph
      eventId = EventId.zero
      history = ClientHistory.clear ()
      actorLiveFocusIds = Set.empty
      selectedNodes = None
      mode = Selecting
      siteMap = siteMap
      nextSiteId = nextId
      zoomRoot = viewRoot
      zoomIngress = []
      clipboard = None
      desktopCapabilities = None
      serverCapabilities = None
      desktopFileIndicator = BlankFileIndicator
      workspaceMappedLabels = Set.empty
      workspaceRoots = Map.empty
      workspaceRemotes = Map.empty
      workspaceSyncFacts = Map.empty
      pendingAutoDownloads = []
      syncInfo = { SyncInfo.initial with hasGraphAtEvent = true }
      lastCmdResult = None }

/// Boot VM before the first GraphAtEvent. `syncInfo` is `SyncInfo.initial`.
let beforeFirstState (graph: Graph) : VM =
    { emptyModel graph with
        syncInfo = SyncInfo.initial
        eventId = EventId.zero }
