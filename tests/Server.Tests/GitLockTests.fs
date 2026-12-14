module Gambol.Server.Tests.GitLockTests

open System
open System.IO
open Xunit
open Gambol.Shared
open Gambol.Server
open Gambol.Server.Tests.TestBackend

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

let private context dataDir graph nodeId =
    { dataDir = dataDir
      graph = graph
      nodeId = nodeId }

let private logText (dataDir: string) =
    let path = Path.Combine(dataDir, "SYSTEM", "errors.log")
    if File.Exists path then File.ReadAllText path else ""

[<Fact>]
let ``git status names the lock file and no live git process`` () =
    let dataDir = newTempDir ()
    let workspaceId, _, graph = lifeWorkspace ()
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
    let report =
        AdminRegistry.runRegisteredTool
            (context dataDir graph workspaceId)
            "Git status"
    Assert.True(report.ok)
    Assert.Equal("Git lock: index.lock. Git process: none.", report.detail)
    Assert.True(File.Exists lockPath)

[<Fact>]
let ``clear stale lock deletes the lock and logs that it was cleared as stale`` () =
    let dataDir = newTempDir ()
    let workspaceId, _, graph = lifeWorkspace ()
    let lockPath = writeLock (lifeDir dataDir)
    let report =
        AdminRegistry.runRegisteredTool
            (context dataDir graph workspaceId)
            "Clear git lock"
    Assert.False(File.Exists lockPath)
    Assert.True(report.ok)
    Assert.Equal("Cleared stale git lock: index.lock.", report.detail)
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
        let report =
            AdminRegistry.runRegisteredTool
                (context dataDir graph workspaceId)
                "Clear git lock"
        Assert.True(File.Exists lockPath)
        Assert.True(report.ok)
        Assert.Equal(
            "Git process is live. Lock left in place.",
            report.detail)
        Assert.DoesNotContain("cleared stale lock", logText dataDir)
    finally
        GitRun.noteCallFinish repo

[<Fact>]
let ``a refused admin tool run changes nothing`` () =
    let dataDir = newTempDir ()
    let workspaceId, fileId, graph = lifeWorkspace ()
    let lockPath = writeLock (lifeDir dataDir)
    let onFile toolName =
        AdminRegistry.runRegisteredTool
            (context dataDir graph fileId)
            toolName
    let refused = onFile "Clear git lock"
    Assert.True(File.Exists lockPath)
    Assert.False(refused.ok)
    Assert.Equal("This tool runs on a Workspace Node.", refused.detail)
    let status = onFile "Git status"
    Assert.True(File.Exists lockPath)
    Assert.False(status.ok)
    Assert.Equal("This tool runs on a Workspace Node.", status.detail)

    let outside =
        Path.Combine(Path.GetTempPath(), $"gambol-outside-{Guid.NewGuid():N}")
    let outsideLock = writeLock outside
    Directory.Delete(lifeDir dataDir, true)
    Directory.CreateSymbolicLink(lifeDir dataDir, outside) |> ignore
    let escaped =
        AdminRegistry.runRegisteredTool
            (context dataDir graph workspaceId)
            "Clear git lock"
    Assert.True(File.Exists outsideLock)
    Assert.False(escaped.ok)
    Assert.Equal("Path is outside the Workspace tree.", escaped.detail)

    let missing =
        AdminRegistry.runRegisteredTool
            (context dataDir graph workspaceId)
            "Missing tool"
    Assert.True(File.Exists outsideLock)
    Assert.False(missing.ok)
    Assert.Equal("Admin tool: none.", missing.detail)
