module Gambol.Shared.Tests.SerializationTests

open Xunit
open Gambol.Shared

module Enc = Thoth.Json.Newtonsoft.Encode
module Dec = Thoth.Json.Newtonsoft.Decode

let private roundTrip encode decode value =
    let json = Enc.toString 0 (encode value)
    match Dec.fromString decode json with
    | Ok decoded -> decoded
    | Error err -> failwith $"Decode failed: {err}"

[<Fact>]
let ``NodeId round-trip`` () =
    let nodeId = NodeId.New()
    let decoded = roundTrip Serialization.encodeNodeId Serialization.decodeNodeId nodeId
    Assert.Equal(nodeId, decoded)

[<Fact>]
let ``Node round-trip with Ok name`` () =
    let node =
        Node.Create(
            NodeId.New(),
            text = "hello world",
            name = Filename.create "myname",
            updateTime = System.DateTime(2024, 6, 1, 12, 0, 0, System.DateTimeKind.Utc))
    let decoded = roundTrip Serialization.encodeNode Serialization.decodeNode node
    Assert.Equal(node, decoded)

[<Fact>]
let ``Node round-trip with Empty name`` () =
    let node =
        Node.Create(NodeId.New(), text = "hello")
    let decoded = roundTrip Serialization.encodeNode Serialization.decodeNode node
    Assert.Equal(node, decoded)

[<Fact>]
let ``Node round-trip preserves non-empty owner id`` () =
    let ownerId = NodeId.New()
    let node = Node.Create(NodeId.New(), text = "owned", owner = ownerId)
    let decoded = roundTrip Serialization.encodeNode Serialization.decodeNode node
    Assert.Equal(ownerId, decoded.owner)
    Assert.Equal(node, decoded)
    let legacyJson =
        "{\"id\":\""
        + string (NodeId.New().Value)
        + "\",\"text\":\"legacy\",\"cssClasses\":[],\"kind\":\"normal\"}"
    match Dec.fromString Serialization.decodeNode legacyJson with
    | Error err -> failwith $"Legacy decode failed: {err}"
    | Ok legacy -> Assert.Equal(NodeId System.Guid.Empty, legacy.owner)

[<Fact>]
let ``Graph childMap Unloaded is absent after round-trip`` () =
    let id = NodeId.New()
    let node = Node.Create(id, text = "hollow")
    let graph =
        Graph.create ()
        |> Graph.addDetachedNode node
        |> GraphChildMapHelpers.unload id
    let decoded = roundTrip Serialization.encodeGraph Serialization.decodeGraph graph
    Assert.Equal(Unloaded, Graph.childrenStatus decoded id)
    Assert.False(Map.containsKey id decoded.childMap)

[<Fact>]
let ``Node JSON omits lock-present`` () =
    let node = Node.Create(NodeId.New(), text = "locked", lockPresent = true)
    let json = Enc.toString 0 (Serialization.encodeNode node)
    Assert.DoesNotContain("lockPresent", json)
    Assert.DoesNotContain("lock-present", json)
    let decoded = roundTrip Serialization.encodeNode Serialization.decodeNode node
    Assert.False(decoded.lockPresent)

[<Fact>]
let ``legacy Graph decode without childrenStatus defaults to Loaded`` () =
    let rootId = Graph.rootId.Value
    let nodeId = NodeId.New()
    let json =
        "{\"root\":\""
        + string rootId
        + "\",\"nodes\":["
        + "{\"id\":\""
        + string rootId
        + "\",\"text\":\"ROOT\",\"children\":[],"
        + "\"kind\":{\"type\":\"special\",\"kind\":\"workspace\"}},"
        + "{\"id\":\""
        + string nodeId.Value
        + "\",\"text\":\"legacy\",\"children\":[],"
        + "\"cssClasses\":[],\"kind\":\"normal\"}]}"
    match Dec.fromString Serialization.decodeGraph json with
    | Error err -> failwith $"Decode failed: {err}"
    | Ok decoded ->
        Assert.Equal(Loaded, Graph.childrenStatus decoded nodeId)
        Assert.Equal<ChildNode list>([], Graph.children decoded nodeId)

[<Fact>]
let ``legacy package decode rejects Unloaded with non-empty children`` () =
    let nodeId = NodeId.New()
    let childId = NodeId.New()
    let json =
        "[{\"id\":\""
        + string nodeId.Value
        + "\",\"text\":\"bad\",\"children\":["
        + "{\"ref\":\"owner\",\"id\":\""
        + string childId.Value
        + "\"}],\"childrenStatus\":\"unloaded\","
        + "\"cssClasses\":[],\"kind\":\"normal\"}]"
    match Dec.fromString Serialization.decodeLegacyPackageNodes json with
    | Ok _ -> failwith "expected decode failure"
    | Error err -> Assert.Contains("Unloaded", err)

[<Fact>]
let ``Node decode without updateTime uses missing sentinel`` () =
    let nodeId = NodeId.New()
    let json =
        "{\"id\":\""
        + string nodeId.Value
        + "\",\"text\":\"legacy\",\"children\":[],"
        + "\"cssClasses\":[],\"kind\":\"normal\"}"

    match Dec.fromString Serialization.decodeNode json with
    | Error err -> failwith $"Decode failed: {err}"
    | Ok decoded -> Assert.Equal(NodeUpdateTime.missing, decoded.updateTime)

[<Fact>]
let ``Node decode without documentState defaults to current`` () =
    let nodeId = NodeId.New()
    let json =
        "{\"id\":\""
        + string nodeId.Value
        + "\",\"text\":\"legacy\",\"children\":[],"
        + "\"cssClasses\":[],\"kind\":\"normal\"}"
    match Dec.fromString Serialization.decodeNode json with
    | Error err -> failwith $"Decode failed: {err}"
    | Ok decoded -> Assert.Equal(Current, decoded.documentState.AsEnum)

let private alanSpecialDirectoryJson =
    "{"
    + "\"id\":\"fde5ee56-f6d5-44e0-bff5-75c19924afa4\","
    + "\"text\":\"Example\",\"name\":\"Example\","
    + "\"children\":[{\"ref\":\"ref\","
    + "\"id\":\"f456d9ef-7bab-4fd6-b2fa-af19724c6141\"}],"
    + "\"childrenStatus\":\"loaded\",\"cssClasses\":[],"
    + "\"kind\":{\"type\":\"special\",\"kind\":\"directory\"},"
    + "\"documentState\":\"current\","
    + "\"updateTime\":\"639204537026026480\"}"

let private alanNormalNullNameJson =
    "{"
    + "\"id\":\"ffab5839-cc99-4036-a967-0ae70a779969\","
    + "\"text\":\"            HttpMethods.IsPost context.Request.Method\","
    + "\"name\":null,\"children\":[],"
    + "\"childrenStatus\":\"loaded\",\"cssClasses\":[],"
    + "\"kind\":\"normal\",\"documentState\":\"current\","
    + "\"updateTime\":\"0\"}"

let private decodeNodeOrFail json =
    match Dec.fromString Serialization.decodeNode json with
    | Error err -> failwith $"Decode failed: {err}"
    | Ok node -> node

[<Fact>]
let ``Node decode accepts mixed kind null name and string updateTime`` () =
    let special = decodeNodeOrFail alanSpecialDirectoryJson
    Assert.Equal(
        System.Guid.Parse "fde5ee56-f6d5-44e0-bff5-75c19924afa4",
        special.id.Value)
    Assert.Equal(Special Directory, special.kind)
    Assert.Equal(Filename.create "Example", special.name)
    Assert.Equal(
        System.DateTime(639204537026026480L, System.DateTimeKind.Utc),
        special.updateTime)

    let normal = decodeNodeOrFail alanNormalNullNameJson
    Assert.Equal(Normal, normal.kind)
    Assert.Equal(Filename.Empty, normal.name)
    Assert.Equal(NodeUpdateTime.missing, normal.updateTime)

[<Fact>]
let ``StateResponse decode accepts Alan sample node shapes`` () =
    let rootId = Graph.rootId.Value.ToString()
    let rootJson =
        "{"
        + $"\"id\":\"{rootId}\",\"text\":\"ROOT\",\"name\":null,"
        + "\"children\":[],\"childrenStatus\":\"loaded\","
        + "\"cssClasses\":[],"
        + "\"kind\":{\"type\":\"special\",\"kind\":\"workspace\"},"
        + "\"documentState\":\"current\",\"updateTime\":\"0\"}"
    let json =
        "{\"eventId\":1,\"ready\":true,\"graph\":{"
        + $"\"root\":\"{rootId}\",\"nodes\":["
        + rootJson
        + ","
        + alanSpecialDirectoryJson
        + ","
        + alanNormalNullNameJson
        + "]}}"
    match Dec.fromString ApiResponseSerialization.decodeStateResponseDecoder json with
    | Error err -> failwith $"Decode failed: {err}"
    | Ok response ->
        Assert.Equal(EventIdFixtures.storedId 1, response.eventId)
        let specialId =
            NodeId(System.Guid.Parse "fde5ee56-f6d5-44e0-bff5-75c19924afa4")
        let normalId =
            NodeId(System.Guid.Parse "ffab5839-cc99-4036-a967-0ae70a779969")
        Assert.True(Map.containsKey specialId response.graph.nodes)
        Assert.True(Map.containsKey normalId response.graph.nodes)
        Assert.Equal(Loaded, Graph.childrenStatus response.graph specialId)
        Assert.Equal(1, (Graph.children response.graph specialId).Length)
        Assert.Equal(Ownership.Ref, (Graph.children response.graph specialId).Head.ref)

[<Fact>]
let ``Graph decode missing root is an Error not a throw`` () =
    let rootId = Graph.rootId.Value.ToString()
    let json =
        "{\"root\":\""
        + rootId
        + "\",\"nodes\":["
        + alanSpecialDirectoryJson
        + ","
        + alanNormalNullNameJson
        + "]}"
    let result =
        try
            Dec.fromString Serialization.decodeGraph json
        with ex ->
            failwith $"decode threw: {ex.Message}"
    match result with
    | Ok _ -> failwith "expected decode failure"
    | Error err -> Assert.Contains("missing canonical root", err)

[<Fact>]
let ``Unparsed node round-trip`` () =
    let node =
        Node.Create(
            NodeId.New(),
            text = "file",
            kind = Special File,
            documentState = Unparsed)
    let decoded = roundTrip Serialization.encodeNode Serialization.decodeNode node
    Assert.Equal(Unparsed, decoded.documentState.AsEnum)

[<Fact>]
let ``PullingFile round-trip`` () =
    let node =
        Node.Create(
            NodeId.New(),
            text = "file",
            kind = Special File,
            documentState = PullingFile)
    let json = Enc.toString 0 (Serialization.encodeNode node)
    Assert.Contains("\"documentState\":\"noServerFile\"", json)
    Assert.DoesNotContain("pullingFile", json)
    let decoded = roundTrip Serialization.encodeNode Serialization.decodeNode node
    Assert.Equal(PullingFile, decoded.documentState.AsEnum)
    Assert.True(decoded.documentState.pullingFile)

    let row = GraphProjection.nodeRowFromNode node
    Assert.Equal("unparsed", row.documentState)
    let graph = Graph.create () |> Graph.addDetachedNode node
    match GraphProjection.graphRoundTrip graph with
    | Error msg -> failwith msg
    | Ok loaded ->
        let back = loaded.nodes.[node.id]
        Assert.Equal(Unparsed, back.documentState.AsEnum)
        Assert.False(back.documentState.pullingFile)

[<Fact>]
let ``PullingFile node and state op round-trip`` () =
    let node =
        Node.Create(
            NodeId.New(),
            text = "file",
            kind = Special File,
            documentState = PullingFile)
    let decoded = roundTrip Serialization.encodeNode Serialization.decodeNode node
    Assert.Equal(PullingFile, decoded.documentState.AsEnum)

[<Fact>]
let ``Graph round-trip`` () =
    let graph = ModelBuilder.createDag12 ()
    let decoded = roundTrip Serialization.encodeGraph Serialization.decodeGraph graph
    Assert.Equal(graph.root, decoded.root)
    Assert.Equal<Map<NodeId, Node>>(graph.nodes, decoded.nodes)
    Assert.Equal<Map<NodeId, ChildNode list>>(graph.childMap, decoded.childMap)

[<Fact>]
let ``Desktop capabilities disabled round-trip`` () =
    let decoded =
        roundTrip
            DesktopCapabilities.encode
            DesktopCapabilities.decoder
            DesktopCapabilities.disabled

    Assert.Equal(DesktopCapabilities.disabled, decoded)

[<Fact>]
let ``Desktop capabilities disabled use stable file keys`` () =
    let json = Enc.toString 0 (DesktopCapabilities.encode DesktopCapabilities.disabled)

    Assert.Equal(DesktopCapabilities.disabledJson, json)

[<Fact>]
let ``Desktop capabilities enabled round-trip`` () =
    let enabled = DesktopCapabilities.desktopEnabled true
    let decoded =
        roundTrip
            DesktopCapabilities.encode
            DesktopCapabilities.decoder
            enabled

    Assert.Equal(enabled, decoded)

[<Fact>]
let ``Desktop capabilities enabled use stable file keys`` () =
    let enabled = DesktopCapabilities.desktopEnabled true
    let json = Enc.toString 0 (DesktopCapabilities.encode enabled)

    Assert.Equal(DesktopCapabilities.desktopEnabledJson true, json)

[<Fact>]
let ``Op.NewNode round-trip`` () =
    let op = Op.NewNode(NodeId.New(), "new text")
    let decoded = roundTrip Serialization.encodeOp Serialization.decodeOp op
    Assert.Equal(op, decoded)

[<Fact>]
let ``Op.SetText round-trip`` () =
    let op = Op.SetText(NodeId.New(), "old", "new")
    let decoded = roundTrip Serialization.encodeOp Serialization.decodeOp op
    Assert.Equal(op, decoded)

[<Fact>]
let ``Op.Replace round-trip`` () =
    let parentId = NodeId.New()
    let oldChildren = [ ChildNode.New() ]
    let newChildren = [ ChildNode.New(); ChildNode.New() ]
    let op = Op.Replace(parentId, oldChildren, newChildren)
    let json = Enc.toString 0 (Serialization.encodeOp op)
    Assert.DoesNotContain("\"index\"", json)
    let decoded = roundTrip Serialization.encodeOp Serialization.decodeOp op
    Assert.Equal(op, decoded)

[<Fact>]
let ``Op.Replace round-trip preserves child ownership`` () =
    let shared = NodeId.New()
    let op =
        Op.Replace(
            NodeId.New(),
            [],
            [ ChildNode.owner shared
              ChildNode.reference shared ])
    let decoded = roundTrip Serialization.encodeOp Serialization.decodeOp op
    Assert.Equal(op, decoded)

[<Fact>]
let ``Op.SetUpdateTime round-trip`` () =
    let stamp = System.DateTime(2026, 7, 22, 12, 0, 0, System.DateTimeKind.Utc)
    let op =
        Op.SetUpdateTime(
            NodeId.New(),
            NodeUpdateTime.missing,
            NodeUpdateTime.toDbPrecision stamp)
    let decoded = roundTrip Serialization.encodeOp Serialization.decodeOp op
    Assert.Equal(op, decoded)

[<Fact>]
let ``SetPersistState is not an operation`` () =
    let id = NodeId.New()
    let json =
        "{\"type\":\"SetPersistState\",\"nodeId\":\""
        + string id.Value
        + "\",\"oldState\":\"persisted\",\"newState\":\"unpersisted\"}"
    match Dec.fromString Serialization.decodeOp json with
    | Error _ -> ()
    | Ok _ -> failwith "SetPersistState must not decode"

[<Fact>]
let ``EventBatch round-trip`` () =
    let change =
        { id = EventIdFixtures.storedId 5
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ Op.SetText(NodeId.New(), "old", "new") ] }
    let event: Ev =
        { id = EventId.zero
          submissionId = change.submissionId
          authority = Gambol.Shared.Authority ""
          commandName = ""
          body = change.body }
    let batch = { events = [ event ] }
    let decoded = roundTrip EventJson.encodeEventBatch EventJson.decodeEventBatch batch
    Assert.Equal<Ev list>(batch.events, decoded.events)

[<Fact>]
let ``EventBatch round-trip preserves request order`` () =
    let first =
        { id = EventIdFixtures.storedId 5
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ Op.SetText(NodeId.New(), "x", "y") ] }
    let firstEvent: Ev =
        { id = EventId.zero
          submissionId = first.submissionId
          authority = Gambol.Shared.Authority ""
          commandName = ""
          body = first.body }
    let second =
        { id = EventIdFixtures.storedId 6
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ Op.SetText(NodeId.New(), "a", "b") ] }
    let secondEvent: Ev =
        { id = EventId.zero
          submissionId = second.submissionId
          authority = Gambol.Shared.Authority ""
          commandName = ""
          body = second.body }
    let batch = { events = [ firstEvent; secondEvent ] }
    let json = Enc.toString 0 (EventJson.encodeEventBatch batch)
    Assert.DoesNotContain("\"action\":\"undo\"", json)
    Assert.DoesNotContain("\"action\":\"redo\"", json)
    let decoded =
        roundTrip EventJson.encodeEventBatch EventJson.decodeEventBatch batch
    Assert.Equal<Ev list>([ firstEvent; secondEvent ], decoded.events)

[<Fact>]
let ``EventBatch decoder rejects empty events`` () =
    let json = """{"events":[]}"""
    match Dec.fromString EventJson.decodeEventBatch json with
    | Ok _ -> failwith "Expected empty batch to fail decoding"
    | Error _ -> ()

[<Fact>]
let ``EventBatch decoder rejects explicit Undo JSON`` () =
    let json =
        """{"events":[{"id":0,"submissionId":"00000000-0000-0000-0000-000000000001","authority":"","commandName":"","body":{"Undo":{"Item1":0,"Item2":[]}}}]}"""
    match Dec.fromString EventJson.decodeEventBatch json with
    | Ok _ -> failwith "Expected explicit Undo JSON to fail decoding"
    | Error _ -> ()

[<Fact>]
let ``EventBatch decoder rejects explicit Redo JSON`` () =
    let json =
        """{"events":[{"id":0,"submissionId":"00000000-0000-0000-0000-000000000001","authority":"","commandName":"","body":{"Redo":{"Item1":0,"Item2":[]}}}]}"""
    match Dec.fromString EventJson.decodeEventBatch json with
    | Ok _ -> failwith "Expected explicit Redo JSON to fail decoding"
    | Error _ -> ()

[<Fact>]
let ``ChangeSuccessResponse round-trip with non-empty Changes`` () =
    let change =
        { id = EventIdFixtures.storedId 3
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ Op.SetText(NodeId.New(), "old", "new") ] }
    let response: ChangeSuccessResponse =
        { eventId = EventIdFixtures.storedId 7
          buildEpochSec = 100
          pageBuildEpochSec = 200
          apiVersion = ApiVersion.current
          isReady = false
          externalChanges = true
          events = [ change ]
          message = Some "stable file update failed"
          bootstrapHash = None
          nodes = []
          childMap = Map.empty }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeChangeSuccessResponse
            ApiResponseSerialization.decodeChangeSuccessResponseDecoder
            response
    Assert.Equal(response.eventId, decoded.eventId)
    Assert.Equal(response.buildEpochSec, decoded.buildEpochSec)
    Assert.Equal(response.pageBuildEpochSec, decoded.pageBuildEpochSec)
    Assert.Equal(response.apiVersion, decoded.apiVersion)
    Assert.False(decoded.isReady)
    Assert.True(decoded.externalChanges)
    Assert.Equal(1, decoded.events.Length)
    Assert.Equal(change.id, decoded.events.[0].id)
    Assert.Equal<Op list>(
        SpecialNodeTestHelpers.eventOps change,
        Ev.ops decoded.events.[0] |> Option.defaultValue [])
    Assert.Equal(response.message, decoded.message)

[<Fact>]
let ``ChangeSuccessResponse round-trip with empty Changes`` () =
    let response: ChangeSuccessResponse =
        { eventId = EventIdFixtures.storedId 5
          buildEpochSec = 0
          pageBuildEpochSec = 0
          apiVersion = ApiVersion.current
          isReady = true
          externalChanges = false
          events = []
          message = None
          bootstrapHash = None
          nodes = []
          childMap = Map.empty }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeChangeSuccessResponse
            ApiResponseSerialization.decodeChangeSuccessResponseDecoder
            response
    Assert.Equal(response.eventId, decoded.eventId)
    Assert.False(decoded.externalChanges)
    Assert.Equal(response.apiVersion, decoded.apiVersion)
    Assert.Equal<Ev list>([], decoded.events)
    Assert.Equal(None, decoded.message)
    Assert.Equal(None, decoded.bootstrapHash)

[<Fact>]
let ``ChangeSuccessResponse omits bootstrapHash and still decodes`` () =
    let json =
        """{"r":3,"b":0,"p":0,"ready":true,"externalChanges":false,"c":[],"nodes":[],"childMap":[]}"""
    match Dec.fromString ApiResponseSerialization.decodeChangeSuccessResponseDecoder json with
    | Error err -> failwith err
    | Ok decoded ->
        Assert.Equal(EventIdFixtures.storedId 3, decoded.eventId)
        Assert.Equal(0, decoded.apiVersion)
        Assert.Equal(None, decoded.bootstrapHash)

[<Fact>]
let ``ChangeSuccessResponse round-trip with bootstrapHash`` () =
    let response: ChangeSuccessResponse =
        { eventId = EventIdFixtures.storedId 3
          buildEpochSec = 0
          pageBuildEpochSec = 0
          apiVersion = ApiVersion.current
          isReady = true
          externalChanges = false
          events = []
          message = None
          bootstrapHash = Some "deadbeef"
          nodes = []
          childMap = Map.empty }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeChangeSuccessResponse
            ApiResponseSerialization.decodeChangeSuccessResponseDecoder
            response
    Assert.Equal(Some "deadbeef", decoded.bootstrapHash)

[<Fact>]
let ``ChangeSuccessResponse fails decode when nodes or childMap is missing`` () =
    let json =
        """{"r":3,"b":0,"p":0,"ready":true,"externalChanges":false,"c":[]}"""
    match
        Dec.fromString
            ApiResponseSerialization.decodeChangeSuccessResponseDecoder
            json
    with
    | Ok _ -> failwith "Expected missing nodes/childMap to fail"
    | Error _ -> ()

[<Fact>]
let ``ChangeSuccessResponse round-trip with Want-answer nodes and childMap`` () =
    let parentId = NodeId.New()
    let childId = NodeId.New()
    let parent = Node.Create(parentId, text = "parent")
    let child = Node.Create(childId, text = "child", owner = parentId)
    let response: ChangeSuccessResponse =
        { eventId = EventIdFixtures.storedId 4
          buildEpochSec = 0
          pageBuildEpochSec = 0
          apiVersion = ApiVersion.current
          isReady = true
          externalChanges = false
          events = []
          message = None
          bootstrapHash = None
          nodes = [ parent; child ]
          childMap = Map.ofList [ parentId, ChildNode.owners [ childId ] ] }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeChangeSuccessResponse
            ApiResponseSerialization.decodeChangeSuccessResponseDecoder
            response
    Assert.Equal(13, decoded.apiVersion)
    Assert.Equal(2, decoded.nodes.Length)
    Assert.Equal(parentId, decoded.nodes.[0].id)
    Assert.Equal(childId, decoded.nodes.[1].id)
    Assert.Equal<ChildNode list>(
        ChildNode.owners [ childId ],
        decoded.childMap.[parentId])

[<Fact>]
let ``ChangeSuccessResponse keeps Changes beside Want answer`` () =
    let parentId = NodeId.New()
    let childId = NodeId.New()
    let change =
        { id = EventIdFixtures.storedId 9
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ Op.SetText(parentId, "old", "new") ] }
    let parent = Node.Create(parentId, text = "parent")
    let child = Node.Create(childId, text = "child", owner = parentId)
    let response: ChangeSuccessResponse =
        { eventId = EventIdFixtures.storedId 9
          buildEpochSec = 0
          pageBuildEpochSec = 0
          apiVersion = ApiVersion.current
          isReady = true
          externalChanges = true
          events = [ change ]
          message = None
          bootstrapHash = None
          nodes = [ parent; child ]
          childMap = Map.ofList [ parentId, ChildNode.owners [ childId ] ] }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeChangeSuccessResponse
            ApiResponseSerialization.decodeChangeSuccessResponseDecoder
            response
    Assert.Equal(1, decoded.events.Length)
    Assert.Equal(change.id, decoded.events.[0].id)
    Assert.Equal(2, decoded.nodes.Length)
    Assert.Equal<ChildNode list>(
        ChildNode.owners [ childId ],
        decoded.childMap.[parentId])

[<Fact>]
let ``PollRequest always encodes want including empty`` () =
    let request: PollRequest =
        { eventId = EventIdFixtures.storedId 2
          want = [] }
    let json =
        Enc.toString 0 (ApiResponseSerialization.encodePollRequest request)
    Assert.Contains("\"want\":[]", json.Replace(" ", ""))
    let decoded =
        roundTrip
            ApiResponseSerialization.encodePollRequest
            ApiResponseSerialization.decodePollRequestDecoder
            request
    Assert.Equal(request.eventId, decoded.eventId)
    Assert.Equal<NodeId list>([], decoded.want)

[<Fact>]
let ``PollRequest fails decode when want is missing`` () =
    let json = """{"eventId":2}"""
    match
        Dec.fromString
            ApiResponseSerialization.decodePollRequestDecoder
            json
    with
    | Ok _ -> failwith "Expected missing want to fail"
    | Error _ -> ()

[<Fact>]
let ``ChangeRequest round-trip with want ids`` () =
    let parentId = NodeId.New()
    let request: ChangeRequest =
        { events = []
          want = [ parentId ] }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeChangeRequest
            ApiResponseSerialization.decodeChangeRequestDecoder
            request
    Assert.Equal<Ev list>([], decoded.events)
    Assert.Equal<NodeId list>([ parentId ], decoded.want)

[<Fact>]
let ``ChangeRequest round-trip keeps Changes beside want`` () =
    let parentId = NodeId.New()
    let change =
        { id = EventIdFixtures.storedId 4
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ Op.SetText(parentId, "old", "new") ] }
    let request: ChangeRequest =
        { events = [ change ]
          want = [ parentId ] }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeChangeRequest
            ApiResponseSerialization.decodeChangeRequestDecoder
            request
    Assert.Equal(1, decoded.events.Length)
    Assert.Equal(change.id, decoded.events.[0].id)
    Assert.Equal<Op list>(
        SpecialNodeTestHelpers.eventOps change,
        Ev.ops decoded.events.[0] |> Option.defaultValue [])
    Assert.Equal<NodeId list>([ parentId ], decoded.want)

[<Fact>]
let ``SyncWant always encodes want`` () =
    let payload: SyncWant = { want = [] }
    let json =
        Enc.toString 0 (ApiResponseSerialization.encodeSyncWant payload)
    Assert.Contains("\"want\":[]", json.Replace(" ", ""))

[<Fact>]
let ``LoadRequest round-trip`` () =
    let firstId = NodeId.New()
    let secondId = NodeId.New()
    let request: LoadRequest =
        { eventId = EventIdFixtures.storedId 11
          targets =
            [ { targetId = firstId }
              { targetId = secondId } ] }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeLoadRequest
            ApiResponseSerialization.decodeLoadRequestDecoder
            request
    Assert.Equal(request.eventId, decoded.eventId)
    Assert.Equal(2, decoded.targets.Length)
    Assert.Equal(firstId, decoded.targets.[0].targetId)
    Assert.Equal(secondId, decoded.targets.[1].targetId)

[<Fact>]
let ``LoadResponse round-trip with nodes and childMap`` () =
    let node =
        Node.Create(NodeId.New(), text = "ws child", owner = Graph.rootId)
    let change =
        { id = EventIdFixtures.storedId 2
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change [ Op.SetText(node.id, "a", "b") ] }
    let response: LoadResponse =
        { eventId = EventIdFixtures.storedId 8
          buildEpochSec = 10
          pageBuildEpochSec = 20
          apiVersion = ApiVersion.current
          isReady = false
          events = [ change ]
          nodes = [ node ]
          childMap = Map.ofList [ node.id, [] ] }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeLoadResponse
            ApiResponseSerialization.decodeLoadResponseDecoder
            response
    Assert.Equal(response.eventId, decoded.eventId)
    Assert.Equal(response.buildEpochSec, decoded.buildEpochSec)
    Assert.Equal(response.pageBuildEpochSec, decoded.pageBuildEpochSec)
    Assert.Equal(response.apiVersion, decoded.apiVersion)
    Assert.False(decoded.isReady)
    Assert.Equal(1, decoded.events.Length)
    Assert.Equal(1, decoded.nodes.Length)
    Assert.Equal(node.id, decoded.nodes.[0].id)
    Assert.True(Map.containsKey node.id decoded.childMap)

[<Fact>]
let ``LoadResponse round-trip keeps Unloaded Node Children absent`` () =
    let header =
        Node.Create(NodeId.New(), text = "ws header", owner = Graph.rootId)
    let response: LoadResponse =
        { eventId = EventIdFixtures.storedId 8
          buildEpochSec = 10
          pageBuildEpochSec = 20
          apiVersion = ApiVersion.current
          isReady = true
          events = []
          nodes = [ header ]
          childMap = Map.empty }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeLoadResponse
            ApiResponseSerialization.decodeLoadResponseDecoder
            response
    Assert.Equal(header.id, decoded.nodes.[0].id)
    Assert.False(Map.containsKey header.id decoded.childMap)

[<Fact>]
let ``LoadResponse decoder requires nodes and childMap`` () =
    let json = """{"r":4,"b":100,"p":200,"ready":true,"c":[]}"""
    match Dec.fromString ApiResponseSerialization.decodeLoadResponseDecoder json with
    | Error _ -> ()
    | Ok _ -> Assert.Fail("Expected missing nodes and childMap to fail")

[<Fact>]
let ``StateResponse round-trip preserves startup readiness`` () =
    let response =
        { graph = Graph.create ()
          eventId = EventIdFixtures.storedId 3
          isReady = false
          seedLiveFocusIds = Set.empty }
        : StateResponse
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeStateResponse
            ApiResponseSerialization.decodeStateResponseDecoder
            response

    Assert.Equal(response.eventId, decoded.eventId)
    Assert.False(decoded.isReady)
    Assert.True(Set.isEmpty decoded.seedLiveFocusIds)
    Assert.True(GraphProjection.graphEquals response.graph decoded.graph)

[<Fact>]
let ``StateResponse round-trip preserves liveFocusIds overlay seed`` () =
    let focusId = NodeId.New()
    let response =
        { graph = Graph.create ()
          eventId = EventIdFixtures.storedId 3
          isReady = true
          seedLiveFocusIds = Set.singleton focusId }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeStateResponse
            ApiResponseSerialization.decodeStateResponseDecoder
            response
    Assert.True(Set.contains focusId decoded.seedLiveFocusIds)

[<Fact>]
let ``ActorStart Command request round-trips named Core ids`` () =
    let zoom = NodeId.New()
    let start: ActorStart =
        { zoomId = zoom
          focusId = zoom
          runDefinitionId = zoom
          graphIds = [ zoom ]
          eventId = EventId.fromJson 4 }
    let decoded =
        roundTrip EventJson.encodeStartRequest EventJson.decodeStartRequest start
    Assert.Equal(start, decoded)
    let json = Enc.toString 0 (EventJson.encodeStartRequest start)
    Assert.Contains("\"zoomId\"", json)
    Assert.Contains("\"focusId\"", json)
    Assert.Contains("\"commandId\"", json)
    Assert.Contains("\"graphIds\"", json)
    Assert.DoesNotContain("\"kind\"", json)

[<Fact>]
let ``UniversalResponse round-trips nodes events and latestId`` () =
    let node = Graph.create().nodes.[Graph.rootId]
    let event =
        { id = EventId.fromJson 2
          submissionId = System.Guid.NewGuid()
          authority = Authority "Browser"
          commandName = "Exec"
          body = EventBody.Change [] }
    let childId = NodeId.New()
    let response: UniversalResponse =
        { nodes = [ node ]
          childMap = Map.ofList [ node.id, [ ChildNode.owner childId ] ]
          events = [ event ]
          latestId = EventId.fromJson 2 }
    let decoded =
        roundTrip
            ApiResponseSerialization.encodeUniversalResponse
            ApiResponseSerialization.decodeUniversalResponseDecoder
            response
    Assert.Equal(response.latestId, decoded.latestId)
    Assert.Equal(1, decoded.nodes.Length)
    Assert.Equal(node.id, decoded.nodes.[0].id)
    Assert.Equal<ChildNode list>(
        [ ChildNode.owner childId ],
        decoded.childMap.[node.id])
    Assert.Equal(1, decoded.events.Length)
    Assert.Equal(event.id, decoded.events.[0].id)
