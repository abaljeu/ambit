module Gambol.Server.Tests.LoadSaveCommandClientTests

open System
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Xunit
open Gambol.Client
open Gambol.Shared
open Gambol.Shared.ViewModel
open Thoth.Json.Newtonsoft

module Encode = Thoth.Json.Newtonsoft.Encode
module Decode = Thoth.Json.Newtonsoft.Decode

type private DeskHttpHandler() as this =
    inherit HttpMessageHandler()

    let requests = ResizeArray<string * string>()

    member _.Requests = requests |> Seq.toList

    member private _.Handle(request: HttpRequestMessage) =
        let path = request.RequestUri.AbsolutePath
        let body =
            if isNull request.Content then ""
            else request.Content.ReadAsStringAsync().Result
        requests.Add(string request.Method, path)
        let responseBody =
            match path with
            | "/_desktop/workspace-inventory" ->
                """{"mode":"Full","items":[]}"""
            | "/_desktop/workspace-push" ->
                """{"ok":true,"uploaded":0,"downloaded":0,"detail":"pushed","error":null}"""
            | _ -> """{"error":"unexpected path"}"""
        let status =
            if path = "/_desktop/workspace-inventory"
               || path = "/_desktop/workspace-push" then
                HttpStatusCode.OK
            else
                HttpStatusCode.NotFound
        new HttpResponseMessage(
            status,
            Content = new StringContent(responseBody))

    override _.Send(request, _cancellationToken: CancellationToken) =
        this.Handle request

    override _.SendAsync(request, _cancellationToken: CancellationToken) =
        Task.FromResult(this.Handle request)

let private request prePick operation =
    let nodeId = NodeId.New()
    { operation = operation
      prePick = prePick
      holdStack = false
      start =
        { zoomId = nodeId
          focusId = nodeId
          runDefinitionId = nodeId
          graphIds = [ nodeId ]
          eventId = EventId.zero } }

let private requireOk =
    function
    | Ok value -> value
    | Error error ->
        Assert.Fail(error)
        Unchecked.defaultof<_>

let private requireSome label =
    function
    | Some value -> value
    | None ->
        Assert.Fail(label)
        Unchecked.defaultof<_>

let private operationFromName =
    function
    | "load" -> LoadSaveOperation.Load
    | "save" -> LoadSaveOperation.Save
    | name ->
        Assert.Fail($"unknown operation: {name}")
        Unchecked.defaultof<_>

let private prePickFromName =
    function
    | "plain" -> LoadSavePrePick.Plain
    | "git" -> LoadSavePrePick.Git
    | "desk" -> LoadSavePrePick.Desk
    | name ->
        Assert.Fail($"unknown pre-pick: {name}")
        Unchecked.defaultof<_>

let private deskResponse =
    { path = LoadSavePath.Desk; command = None }
    |> ApiResponseSerialization.encodeLoadSaveCommandResponse
    |> Encode.toString 0

let private gitResponse =
    { path = LoadSavePath.Git
      command =
        Some
            { nodes = []
              childMap = Map.empty
              events = []
              latestId = EventId.zero } }
    |> ApiResponseSerialization.encodeLoadSaveCommandResponse
    |> Encode.toString 0

let private runDesk operation =
    let urls = ResizeArray<string>()
    let messages = ResizeArray<Msg>()
    let post url body onOk _ _ =
        urls.Add url
        Decode.fromString EventJson.decodeLoadSaveCommandRequest body
        |> requireOk
        |> fun decoded -> Assert.Equal(operation, decoded.operation)
        onOk deskResponse
    let dependencies: LoadSaveCommandClient.Dependencies =
        { encodeRequest =
            fun command ->
                EventJson.encodeLoadSaveCommandRequest command
                |> Encode.toString 0
          decodeResponse =
            Decode.fromString
                ApiResponseSerialization.decodeLoadSaveCommandResponseDecoder
          post = post
          continueDesk =
            LoadSaveCommandClient.continueDesk messages.Add
          commandDone = fun _ -> Assert.Fail("unexpected Git completion")
          commandFailed = fun detail -> Assert.Fail(detail) }
    LoadSaveCommandClient.runWith
        dependencies "ambit" (request LoadSavePrePick.Desk operation)
    Assert.Equal<string list>(
        [ "/ambit/load-save-command" ],
        urls |> Seq.toList)
    match messages |> Seq.toList with
    | [ ApplyOp updater ] -> updater
    | other ->
        Assert.Fail($"expected one ApplyOp, got {other}")
        Unchecked.defaultof<_>

[<Theory>]
[<InlineData("Load", "load", "plain")>]
[<InlineData("git Load", "load", "git")>]
[<InlineData("desk Load", "load", "desk")>]
[<InlineData("Save", "save", "plain")>]
[<InlineData("git Save", "save", "git")>]
[<InlineData("desk Save", "save", "desk")>]
let ``Command surface keeps Load and Save pre-picks``
    commandName
    operationName
    prePickName
    =
    let operation = operationFromName operationName
    let prePick = prePickFromName prePickName
    let command =
        Commands.commandRegistry
        |> List.tryFind (fun entry -> entry.name = commandName)
        |> requireSome $"command not found: {commandName}"
    let updater =
        command.run ()
        |> requireSome $"command unavailable: {commandName}"
    let _, effects = updater (VmTestHelpers.emptyModel (Graph.create ()))
    match effects with
    | [ SubmitLoadSaveCommand (actual, _) ] ->
        Assert.Equal(operation, actual.operation)
        Assert.Equal(prePick, actual.prePick)
    | other -> Assert.Fail($"expected load/save request, got {other}")

[<Fact>]
let ``Save and Load before StateLoaded emit no load-save command`` () =
    let boot = VmTestHelpers.beforeFirstState (Graph.create ())
    let beforeLoad =
        [ UpdateSave.saveOpFor LoadSavePrePick.Plain
          UpdateSave.saveOpFor LoadSavePrePick.Git
          UpdateSave.saveOpFor LoadSavePrePick.Desk
          UpdateWorkspaceLoad.loadOpFor LoadSavePrePick.Plain
          UpdateWorkspaceLoad.loadOpFor LoadSavePrePick.Git
          UpdateWorkspaceLoad.loadOpFor LoadSavePrePick.Desk ]
    for run in beforeLoad do
        let next, effects = run boot
        Assert.Same(boot, next)
        Assert.Empty(effects)

    let response =
        { graph = Graph.create ()
          eventId = EventIdFixtures.storedId 7
          isReady = false
          seedLiveFocusIds = Set.empty }
    let loaded, _ =
        Update.update (SysMsg (StateLoaded response)) boot
    let commands (effects: Effect list) =
        effects
        |> List.choose (function
            | SubmitLoadSaveCommand (request, _) -> Some request
            | _ -> None)
    let saveEffects = UpdateSave.saveOp loaded |> snd
    let saveCommands = commands saveEffects
    Assert.NotEmpty(saveCommands)
    for request in saveCommands do
        Assert.Equal(EventIdFixtures.storedId 7, request.start.eventId)
    let loadEffects = UpdateWorkspaceLoad.loadOp loaded |> snd
    let loadCommands = commands loadEffects
    Assert.NotEmpty(loadCommands)
    for request in loadCommands do
        Assert.Equal(EventIdFixtures.storedId 7, request.start.eventId)

let private applyOps graph ops =
    match
        ChangeValidation.applyOps
            ops
            { graph = graph; eventId = EventId.zero }
    with
    | ApplyResult.Changed state -> state.graph
    | result -> failwith $"expected changed graph, got {result}"

let private mappedWorkspaceModel () =
    let _, ops =
        FileNodeOps.planCreateWorkspace (Graph.create ()) "home"
    let graph = applyOps (Graph.create ()) ops
    let model =
        VmTestHelpers.emptyModelAt graph Graph.workspacesId
    let parent = model.siteMap.entries.[model.siteMap.rootId]
    { model with
        selectedNodes =
            Some
                { range = { parent = parent; start = 0; endd = 1 }
                  focus = 0 }
        desktopCapabilities =
            Some(DesktopCapabilities.desktopEnabled true)
        workspaceMappedLabels = Set.singleton "home" }

let private saveEnabledModel () =
    { VmTestHelpers.emptyModel (Graph.create ()) with
        serverCapabilities =
            Some { canGitSave = true; canFileStatus = true } }

let private postHttp
    (client: HttpClient)
    (url: string)
    (body: string)
    (onOk: string -> unit)
    (onHttp: int -> string -> unit)
    (onFail: unit -> unit)
    : unit
    =
    try
        use content =
            new StringContent(body, Encoding.UTF8, "application/json")
        use response =
            client.PostAsync(url, content).GetAwaiter().GetResult()
        let text =
            response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        if response.IsSuccessStatusCode then
            onOk text
        else
            onHttp (int response.StatusCode) text
    with _ ->
        onFail ()

let private effectDependencies () =
    let handler = new DeskHttpHandler()
    let client = new HttpClient(handler)
    client.BaseAddress <- Uri("http://localhost")
    let dependencies: DeskLoadSaveEffectClient.Dependencies =
        { defer = fun action -> action ()
          postJson = postHttp client
          prepareWorkspacePush = fun _ -> Ok "{}"
          encodeWorkspaceInventory = fun _ -> "{}"
          decodeWorkspaceInventory =
            fun _ -> Ok { mode = "Full"; items = [] }
          postEmpty = fun _ _ _ _ -> ()
          decodeGitSave = fun _ -> Error "unused"
          log = ignore
          fileName = "ambit" }
    dependencies, handler, client

let private assertPosted path (handler: DeskHttpHandler) =
    Assert.Contains(("POST", path), handler.Requests)

let private onlyUpdater messages =
    match messages |> Seq.toList with
    | [ ApplyOp updater ] -> updater
    | other -> failwith $"expected one ApplyOp, got {other}"

[<Fact>]
let ``Git Load response does not reconcile or parse`` () =
    let urls = ResizeArray<string>()
    let doneEvents = ResizeArray<Ev list>()
    let post url _ onOk _ _ =
        urls.Add url
        onOk gitResponse
    let dependencies: LoadSaveCommandClient.Dependencies =
        { encodeRequest =
            fun command ->
                EventJson.encodeLoadSaveCommandRequest command
                |> Encode.toString 0
          decodeResponse =
            Decode.fromString
                ApiResponseSerialization.decodeLoadSaveCommandResponseDecoder
          post = post
          continueDesk =
            fun _ -> Assert.Fail("unexpected Desk continuation")
          commandDone = doneEvents.Add
          commandFailed = fun detail -> Assert.Fail(detail) }
    LoadSaveCommandClient.runWith
        dependencies
        "ambit"
        (request LoadSavePrePick.Git LoadSaveOperation.Load)
    Assert.Equal<string list>(
        [ "/ambit/load-save-command" ],
        urls |> Seq.toList)
    Assert.Equal(1, doneEvents.Count)
    Assert.Equal<Ev list list>([ [] ], doneEvents |> Seq.toList)

[<Fact>]
let ``Desk Load response continues to mapped workspace push`` () =
    let updater = runDesk LoadSaveOperation.Load
    let model, effects = updater (mappedWorkspaceModel ())
    match effects with
    | [ ContinueWorkspaceStubsThenPush(scope, Some subjectId) ] ->
        let dependencies, handler, client = effectDependencies ()
        use _client = client
        let messages = ResizeArray<Msg>()
        DeskLoadSaveEffectClient.runWorkspaceStubsThenPushWith
            dependencies messages.Add scope (Some subjectId)
        let completeInventory = onlyUpdater messages
        let _, nextEffects = completeInventory model
        match nextEffects with
        | [ ContinueWorkspacePush(nextScope, Some nextId) ] ->
            DeskLoadSaveEffectClient.runWorkspacePushWith
                dependencies ignore nextScope (Some nextId)
        | other -> failwith $"expected push continuation, got {other}"
        assertPosted "/_desktop/workspace-push" handler
    | other -> failwith $"expected workspace push, got {other}"

let private mappedSaveModel () =
    { mappedWorkspaceModel () with
        serverCapabilities =
            Some { canGitSave = true; canFileStatus = true }
        workspaceRemotes =
            Map [
                "home",
                { remote = "https://github.com/example/home.git"
                  ahead = 0
                  behind = 0 } ] }

let private isDownloadEffect =
    function
    | ScheduleAutoDownloadTick _
    | ContinueWorkspaceDownload _ -> true
    | _ -> false

/// Plain Save keeps the plain pre-pick when a local mapping and a remote tip exist.
/// A Git response completes the command and posts no workspace download.
[<Fact>]
let ``plain Save with a mapping and a Git response starts no download`` () =
    let urls = ResizeArray<string>()
    let messages = ResizeArray<Msg>()
    let post url body onOk _ _ =
        urls.Add url
        let decoded =
            Decode.fromString
                EventJson.decodeLoadSaveCommandRequest
                body
            |> requireOk
        Assert.Equal(LoadSaveOperation.Save, decoded.operation)
        Assert.Equal(LoadSavePrePick.Plain, decoded.prePick)
        onOk gitResponse
    let dependencies: LoadSaveCommandClient.Dependencies =
        { encodeRequest =
            fun command ->
                EventJson.encodeLoadSaveCommandRequest command
                |> Encode.toString 0
          decodeResponse =
            Decode.fromString
                ApiResponseSerialization.decodeLoadSaveCommandResponseDecoder
          post = post
          continueDesk =
            fun _ -> Assert.Fail("unexpected Desk continuation")
          commandDone =
            fun events -> messages.Add(SysMsg (CommandDone events))
          commandFailed = fun detail -> Assert.Fail(detail) }
    let updater =
        Commands.commandRegistry
        |> List.tryFind (fun entry -> entry.name = "Save")
        |> requireSome "Save"
        |> fun command -> command.run ()
        |> requireSome "Save unavailable"
    let model = mappedSaveModel ()
    match updater model with
    | _, [ SubmitLoadSaveCommand (request, None) ] ->
        LoadSaveCommandClient.runWith dependencies "ambit" request
    | _, other ->
        Assert.Fail($"expected one plain Save request, got {other}")
    match messages |> Seq.toList with
    | [ SysMsg (CommandDone events) ] ->
        let _, effects = Update.update (SysMsg (CommandDone events)) model
        Assert.DoesNotContain(effects, isDownloadEffect)
        Assert.Empty(events)
    | other -> Assert.Fail($"expected CommandDone, got {other}")
    Assert.Equal<string list>(
        [ "/ambit/load-save-command" ],
        urls |> Seq.toList)
    Assert.DoesNotContain(
        urls |> Seq.toList,
        fun url -> url.Contains("workspace-download"))

/// Desk Save still posts the data-directory save when git save is enabled.
[<Fact>]
let ``desk Save with git save enabled posts the save endpoint`` () =
    let updater = runDesk LoadSaveOperation.Save
    let _, effects = updater (saveEnabledModel ())
    Assert.Equal<Effect list>([ ContinueDeskSave ], effects)

[<Fact>]
let ``Save refuses a selection that spans two Workspaces`` () =
    let graph0 = Graph.create ()
    let _, homeOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let graph1 = applyOps graph0 homeOps
    let _, awayOps = FileNodeOps.planCreateWorkspace graph1 "away"
    let graph = applyOps graph1 awayOps
    let baseModel = VmTestHelpers.emptyModelAt graph Graph.workspacesId
    let parent = baseModel.siteMap.entries.[baseModel.siteMap.rootId]
    let model =
        { baseModel with
            selectedNodes =
                Some
                    { range = { parent = parent; start = 0; endd = 2 }
                      focus = 0 } }
    let saved, effects = UpdateSave.saveOp model
    Assert.Empty(effects)
    match saved.lastCmdResult with
    | Some (CmdLastResult.Error (Some "Save", message)) ->
        Assert.Equal(
            "Save requires all selected targets in one Workspace",
            message)
    | other -> Assert.Fail($"expected a Save workspace error, got {other}")

let private homeSaveModel hasRemote hasLocal desktop =
    let baseModel = mappedWorkspaceModel ()
    let tip =
        { remote = "https://github.com/example/home.git"
          ahead = 0
          behind = 0 }
    { baseModel with
        workspaceMappedLabels =
            if hasLocal then Set.singleton "home" else Set.empty
        workspaceRemotes =
            if hasRemote then Map [ "home", tip ] else Map.empty
        desktopCapabilities =
            if desktop then baseModel.desktopCapabilities else None }

let private plainSavePrePick model =
    match UpdateSave.saveOp model with
    | _, [ SubmitLoadSaveCommand (request, None) ] -> request.prePick
    | _, other ->
        failwith $"expected one plain Save request, got {other}"

[<Fact>]
let ``plain Save with a remote and a local mapping stays on the Save actor`` () =
    let model = homeSaveModel true true false
    Assert.Equal(LoadSavePrePick.Plain, plainSavePrePick model)

[<Fact>]
let ``plain Save with a remote and no local mapping stays on the Save actor`` () =
    let model = homeSaveModel true false false
    Assert.Equal(LoadSavePrePick.Plain, plainSavePrePick model)

[<Fact>]
let ``plain Save with no remote and a local mapping chooses desk Save`` () =
    let model = homeSaveModel false true false
    Assert.Equal(LoadSavePrePick.Desk, plainSavePrePick model)
    let enabled =
        { model with
            serverCapabilities =
                Some { canGitSave = true; canFileStatus = true } }
    let _, effects = UpdateSave.deskSaveOp enabled
    Assert.Equal<Effect list>([ ContinueDeskSave ], effects)

[<Fact>]
let ``plain Save with no remote and no local mapping stays on the Save actor`` () =
    let model = homeSaveModel false false false
    Assert.Equal(LoadSavePrePick.Plain, plainSavePrePick model)
