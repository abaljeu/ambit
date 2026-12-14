module Gambol.Server.Tests.GitLockTests

open System
open System.IO
open Xunit
open Gambol.Shared
open Gambol.Server
open Gambol.Server.Tests.TestBackend
open Thoth.Json.Newtonsoft

let private applyOps (graph: Graph) (ops: Op list) : Graph =
    let state =
        { graph = graph
          eventId = EventId.zero }
    ops
    |> List.fold
        (fun current op ->
            match Op.apply op current with
            | ApplyResult.Changed next
            | ApplyResult.Unchanged next -> next
            | ApplyResult.Invalid(_, message) -> failwith message)
        state
    |> fun current -> current.graph

let private lifeWorkspace () =
    let graph0 = Graph.create ()
    let workspaceId, workspaceOps =
        FileNodeOps.planCreateWorkspace graph0 "life"
    let graph1 = applyOps graph0 workspaceOps
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile graph1 workspaceId "note.txt"
    workspaceId, fileId, applyOps graph1 fileOps

let private lifeDir (dataDir: string) =
    Path.GetFullPath(Path.Combine(dataDir, "life"))

let private writeLock (repoDir: string) =
    let gitDir = Path.Combine(repoDir, ".git")
    Directory.CreateDirectory(gitDir) |> ignore
    let lockPath = Path.Combine(gitDir, "index.lock")
    File.WriteAllText(lockPath, "lock")
    lockPath

let private logText (dataDir: string) =
    let path = Path.Combine(dataDir, "SYSTEM", "errors.log")
    if File.Exists path then File.ReadAllText path else ""

[<Fact>]
let ``git status names the lock file and no live git process`` () =
    let dataDir = newTempDir ()
    let workspaceId, fileId, graph = lifeWorkspace ()
    let lockPath = writeLock (lifeDir dataDir)
    let tools = AdminRegistry.listRegisteredTools ()
    Assert.Equal(2, List.length tools)
    Assert.Equal("Git status", tools.[0].name)
    Assert.Equal("Clear git lock", tools.[1].name)
    Assert.Equal(
        "Names each git lock file and whether a git process is live.",
        tools.[0].description)
    Assert.Equal(
        "Removes git lock files when no git process is live.",
        tools.[1].description)
    let sentence = "Git lock: index.lock. Git process: none."
    let result =
        AdminRegistry.apply dataDir graph workspaceId "Git status"
    Assert.Equal(ActorReport sentence, result)
    Assert.True(File.Exists lockPath)
    let log = ref EventLog.empty
    let context: CoreEventDispatch.Context = {
        persist =
            cannedHandlers
                (fun () -> Ok { graph = graph; eventId = EventId.zero })
                (fun _ -> [])
                (fun event _ ->
                    Ok (CoreChanges.accepted event.id true [ event ] false))
        eventLog = log
        restartTip = EventId.zero }
    let order =
        match AdminRegistry.actorOrder dataDir "Git status" workspaceId with
        | Ok placed -> placed
        | Error err -> failwith err
    match
        CoreEventDispatch.appendLifecycle
            context
            testCaller
            (Guid.NewGuid())
            (EventBody.Order(Order.StartActor order))
            "Git status"
    with
    | Error err -> failwith err
    | Ok storedStart ->
        Assert.Equal("Git status", storedStart.commandName)
    match
        CoreEventDispatch.actorStop context testCaller workspaceId result
    with
    | Error err -> failwith err
    | Ok () -> ()
    let stored =
        log.Value.events
        |> List.find (fun event ->
            match event.body with
            | EventBody.ActorStop(id, _) when id = workspaceId -> true
            | _ -> false)
    Assert.Equal("Git status", stored.commandName)
    let json = Encode.toString 0 (EventJson.encode stored)
    let decoded =
        match Decode.fromString EventJson.decode json with
        | Ok event -> event
        | Error err -> failwith err
    Assert.Equal("Git status", decoded.commandName)
    match decoded.body with
    | EventBody.ActorStop(_, ActorReport detail) ->
        Assert.Equal(sentence, detail)
    | other -> failwith $"expected ActorReport, {other}"
    Assert.Equal(
        Some (CmdLastResult.Detail (Some "Git status", sentence)),
        ActorLive.lastCmdResult graph workspaceId [ stored ])
    let refused =
        AdminRegistry.apply dataDir graph fileId "Git status"
    Assert.Equal(
        ActorFailed "This tool runs on a Workspace Node.",
        refused)
    let fileOrder =
        match AdminRegistry.actorOrder dataDir "Git status" fileId with
        | Ok placed -> placed
        | Error err -> failwith err
    match
        CoreEventDispatch.appendLifecycle
            context
            testCaller
            (Guid.NewGuid())
            (EventBody.Order(Order.StartActor fileOrder))
            "Git status"
    with
    | Error err -> failwith err
    | Ok storedFileStart ->
        Assert.Equal("Git status", storedFileStart.commandName)
    match
        CoreEventDispatch.actorStop context testCaller fileId refused
    with
    | Error err -> failwith err
    | Ok () -> ()
    let fileStop =
        log.Value.events
        |> List.find (fun event ->
            match event.body with
            | EventBody.ActorStop(id, _) when id = fileId -> true
            | _ -> false)
    Assert.Equal("Git status", fileStop.commandName)
    Assert.Equal(
        Some (
            CmdLastResult.Error(
                Some "Git status",
                "This tool runs on a Workspace Node.")),
        ActorLive.lastCmdResult graph fileId [ fileStop ])
    match
        CoreEventDispatch.actorStop context testCaller workspaceId result
    with
    | Error err -> failwith err
    | Ok () -> ()
    let workspaceStops =
        log.Value.events
        |> List.filter (fun event ->
            match event.body with
            | EventBody.ActorStop(id, _) when id = workspaceId -> true
            | _ -> false)
    Assert.Equal(2, List.length workspaceStops)
    Assert.Equal("", workspaceStops.[0].commandName)
    Assert.Equal("Git status", workspaceStops.[1].commandName)

[<Fact>]
let ``clear stale lock deletes the lock and logs that it was cleared as stale`` () =
    let dataDir = newTempDir ()
    let workspaceId, _, graph = lifeWorkspace ()
    let lockPath = writeLock (lifeDir dataDir)
    let result =
        AdminRegistry.apply dataDir graph workspaceId "Clear git lock"
    Assert.False(File.Exists lockPath)
    Assert.Equal(
        ActorReport "Cleared stale git lock: index.lock.",
        result)
    let log = logText dataDir
    Assert.Contains("GIT-LOCK", log)
    Assert.Contains("cleared stale lock index.lock", log)

[<Fact>]
let ``clear lock leaves the file when a git call is in flight`` () =
    let dataDir = newTempDir ()
    let workspaceId, _, graph = lifeWorkspace ()
    let repo = lifeDir dataDir
    let lockPath = writeLock repo
    GitRun.noteCallStart repo
    try
        let result =
            AdminRegistry.apply dataDir graph workspaceId "Clear git lock"
        Assert.True(File.Exists lockPath)
        Assert.Equal(
            ActorReport "Git process is live. Lock left in place.",
            result)
        Assert.DoesNotContain("cleared stale lock", logText dataDir)
    finally
        GitRun.noteCallFinish repo

[<Fact>]
let ``a refused admin tool run changes nothing`` () =
    let dataDir = newTempDir ()
    let workspaceId, fileId, graph = lifeWorkspace ()
    let lockPath = writeLock (lifeDir dataDir)
    let onFile toolName =
        AdminRegistry.apply dataDir graph fileId toolName
    let refused = onFile "Clear git lock"
    Assert.True(File.Exists lockPath)
    Assert.Equal(
        ActorFailed "This tool runs on a Workspace Node.",
        refused)
    let status = onFile "Git status"
    Assert.True(File.Exists lockPath)
    Assert.Equal(
        ActorFailed "This tool runs on a Workspace Node.",
        status)

    let outside =
        Path.Combine(Path.GetTempPath(), $"gambol-outside-{Guid.NewGuid():N}")
    let outsideLock = writeLock outside
    Directory.Delete(lifeDir dataDir, true)
    Directory.CreateSymbolicLink(lifeDir dataDir, outside) |> ignore
    let escaped =
        AdminRegistry.apply dataDir graph workspaceId "Clear git lock"
    Assert.True(File.Exists outsideLock)
    Assert.Equal(
        ActorFailed "Path is outside the Workspace tree.",
        escaped)

    let missing =
        AdminRegistry.actorOrder dataDir "Missing tool" workspaceId
    Assert.True(File.Exists outsideLock)
    Assert.Equal(Error "Admin tool: none.", missing)
