module BootCachePollTests

open System
open Gambol.Shared
open Gambol.Shared
open GraphChildMapHelpers
open BootCacheTestHelpers
open Xunit

let private mkPoll rev (events: Ev list) : ChangeSuccessResponse =
    { eventId = EventIdFixtures.storedId rev
      buildEpochSec = 1
      pageBuildEpochSec = 1
      apiVersion = ApiVersion.current
      isReady = true
      externalChanges = not events.IsEmpty
      events = events
      message = None
      bootstrapHash = None
      nodes = []
      childMap = Map.empty }

let private decide clientEventId log poll =
    BootCache.decideBootPoll clientEventId log poll None None

[<Fact>]
let ``novelEvents skips Poll Events already in the log by id`` () =
    let local = mkEvent 4
    let pollDup = { local with submissionId = Guid.NewGuid() }
    let novel = mkEvent 5
    let kept = BootCache.novelEvents [ local ] [ pollDup; novel ]
    Assert.Equal(novel.id, kept.Head.id)
    Assert.Equal(1, kept.Length)

[<Fact>]
let ``novelEvents skips Poll Events already in the log by submissionId`` () =
    let local = mkEvent 4
    let pollDup = { mkEvent 99 with submissionId = local.submissionId }
    Assert.Empty(BootCache.novelEvents [ local ] [ pollDup ])

[<Fact>]
let ``decideBootPoll confirms an empty tail at matching Revision`` () =
    match decide (EventIdFixtures.storedId 5) [] (mkPoll 5 []) with
    | BootCache.BootPoll.Confirmed true -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll confirms when the tail is only local log duplicates`` () =
    let local = mkEvent 6
    let poll = mkPoll 6 [ local ]
    match decide (EventIdFixtures.storedId 6) [ local ] poll with
    | BootCache.BootPoll.Confirmed true -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll applies a matching poll when apiVersion differs`` () =
    let poll = { mkPoll 5 [] with apiVersion = ApiVersion.current + 1 }
    match decide (EventIdFixtures.storedId 5) [] poll with
    | BootCache.BootPoll.Confirmed true -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll confirms when page stamps differ and API matches`` () =
    let poll = { mkPoll 5 [] with buildEpochSec = 2; pageBuildEpochSec = 99 }
    match decide (EventIdFixtures.storedId 5) [] poll with
    | BootCache.BootPoll.Confirmed true -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll applies a novel tail`` () =
    let novel = mkEvent 7
    match decide (EventIdFixtures.storedId 6) [] (mkPoll 7 [ novel ]) with
    | BootCache.BootPoll.ApplyNovel (events, true) ->
        Assert.Equal(novel.id, events.Head.id)
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll falls back when Poll event id is behind the client`` () =
    match decide (EventIdFixtures.storedId 9) [] (mkPoll 4 []) with
    | BootCache.BootPoll.FallbackState "eventId" -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll falls back when the novel tail is oversized`` () =
    let many =
        List.init (BootCache.maxNovelCount + 1) (fun i -> mkEvent (10 + i))
    match decide (EventIdFixtures.storedId 9) [] (mkPoll 20 many) with
    | BootCache.BootPoll.FallbackState "oversized" -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll falls back when the event id gap is oversized`` () =
    match
        decide
            (EventIdFixtures.storedId 1)
            []
            (mkPoll (1 + BootCache.maxPollEventIdGap + 1) [])
    with
    | BootCache.BootPoll.FallbackState "oversized" -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``shouldTruncate is true when the log is longer than the bound`` () =
    Assert.True(
        BootCache.shouldTruncate
            (BootCache.maxLogLength + 1)
            (EventIdFixtures.storedId 1)
            (EventIdFixtures.storedId 2))
    Assert.False(
        BootCache.shouldTruncate
            1
            (EventIdFixtures.storedId 10)
            (EventIdFixtures.storedId 11))

[<Fact>]
let ``shouldTruncate is true when the EventId gap exceeds the bound`` () =
    Assert.True(
        BootCache.shouldTruncate
            1
            (EventIdFixtures.storedId 1)
            (EventIdFixtures.storedId (1 + BootCache.maxEventIdGap + 1)))

[<Fact>]
let ``truncationGraph drops Load-only nested Workspace children`` () =
    let graph0 = Graph.create ()
    let wsId = NodeId.New()
    let dirId = NodeId.New()
    let wsNode =
        Node.Create(
            wsId,
            text = "home",
            name = Filename.create "home",
            owner = Graph.workspacesId,
            kind = Special Workspace)
    let dirNode =
        Node.Create(
            dirId,
            text = "docs",
            name = Filename.create "docs",
            owner = wsId,
            kind = Special Directory)
    let graph =
        graph0
        |> addDetachedMany [ wsNode; dirNode ]
        |> setChildren wsId [ ChildNode.owner dirId ]
        |> setChildren Graph.workspacesId [ ChildNode.owner wsId ]
    let scoped = BootCache.truncationGraph graph None
    Assert.True(GraphChildren.isLoaded scoped Graph.workspacesId)
    Assert.Equal<ChildNode list>(
        [ ChildNode.owner wsId ],
        GraphChildren.get scoped Graph.workspacesId)
    Assert.False(scoped.nodes.ContainsKey wsId)
    Assert.False(scoped.nodes.ContainsKey dirId)
    Assert.True(
        scoped.nodes
        |> Map.forall (fun id _ -> Graph.childrenStatus scoped id = Loaded))

[<Fact>]
let ``truncationGraph with savedZoom inside Workspace keeps every Resident Node Loaded`` () =
    let wsId, dirId, fileId, otherId, noteId =
        NodeId.New(), NodeId.New(), NodeId.New(), NodeId.New(), NodeId.New()
    let mkSpec id label owner kind =
        Node.Create(
            id, text = label, name = Filename.create label,
            owner = owner, kind = Special kind)
    let note = Node.Create(noteId, text = "note", owner = fileId)
    let graph =
        Graph.create ()
        |> addDetachedMany
            [ mkSpec wsId "home" Graph.workspacesId Workspace
              mkSpec dirId "docs" wsId Directory
              mkSpec fileId "a.md" dirId File
              mkSpec otherId "b.md" dirId File
              note ]
        |> setChildren Graph.workspacesId [ ChildNode.owner wsId ]
        |> setChildren wsId [ ChildNode.owner dirId ]
        |> setChildren dirId [ ChildNode.owner fileId; ChildNode.owner otherId ]
        |> setChildren fileId [ ChildNode.owner noteId ]
    let scoped = BootCache.truncationGraph graph (Some dirId)
    let siteMap, _ = ViewModelSiteMap.buildSiteMapFrom scoped dirId (Sid 0)
    Assert.True(scoped.nodes.ContainsKey wsId)
    Assert.True(scoped.nodes.ContainsKey dirId)
    Assert.False(scoped.nodes.ContainsKey fileId)
    Assert.False(scoped.nodes.ContainsKey otherId)
    Assert.Equal<ChildNode list>(
        [ ChildNode.owner fileId; ChildNode.owner otherId ],
        GraphChildren.get scoped dirId)
    Assert.True(
        scoped.nodes
        |> Map.forall (fun id _ -> Graph.childrenStatus scoped id = Loaded))
    Assert.Equal<NodeId list>(
        [ fileId; otherId ],
        Want.compose scoped siteMap dirId)

[<Fact>]
let ``graphFingerprint is stable for the same Graph and changes when ROOT text changes`` () =
    let graph0, noteId = Graph.newNode "hello" (Graph.create ())
    let graph =
        setChildren graph0.root [ ChildNode.owner noteId ] graph0
    let same = BootCache.graphFingerprint graph
    Assert.Equal(same, BootCache.graphFingerprint graph)
    match Graph.setText noteId "hello" "world" graph with
    | Error err -> failwith err
    | Ok changed ->
        Assert.NotEqual<string>(same, BootCache.graphFingerprint changed)

[<Fact>]
let ``decideBootPoll falls back on equal Revision hash mismatch`` () =
    match
        BootCache.decideBootPoll
            (EventIdFixtures.storedId 5) [] (mkPoll 5 []) (Some "aaa") (Some "bbb")
    with
    | BootCache.BootPoll.FallbackState "hash" -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``decideBootPoll skips hash compare when Poll omits bootstrapHash`` () =
    match
        BootCache.decideBootPoll
            (EventIdFixtures.storedId 5) [] (mkPoll 5 []) None (Some "bbb")
    with
    | BootCache.BootPoll.Confirmed true -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``cachedHashForBootPoll is None after /state even when a fingerprint is set`` () =
    Assert.Equal(None, BootCache.cachedHashForBootPoll true "fable-poison")
    Assert.Equal(None, BootCache.cachedHashForBootPoll true "")
    Assert.Equal(None, BootCache.cachedHashForBootPoll false "")
    Assert.Equal(Some "srv", BootCache.cachedHashForBootPoll false "srv")

[<Fact>]
let ``decideBootPoll confirms after /state when a client fingerprint disagrees`` () =
    let poll = { mkPoll 5 [] with bootstrapHash = Some "server" }
    let cached = BootCache.cachedHashForBootPoll true "fable-poison"
    match
        BootCache.decideBootPoll
            (EventIdFixtures.storedId 5) [] poll (Some "server") cached
    with
    | BootCache.BootPoll.Confirmed true -> ()
    | other -> failwithf "%A" other
