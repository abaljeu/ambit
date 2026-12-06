module Gambol.Server.Tests.GithubTransportActorTests

open System
open System.IO
open System.Threading.Tasks
open Microsoft.FSharp.Reflection
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.Server.Tests.TestBackend

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err ->
        Assert.Fail($"{label}: {err}")
        Unchecked.defaultof<_>

let private tracked =
    { branch = "master"
      remote = "origin"
      upstream = "refs/heads/master" }

let private dependencies
    (steps: ResizeArray<string>)
    pull
    commit
    push
    =
    let git =
        { remoteExists = fun _ -> Ok true
          fetchTracked = fun _ _ -> Ok "fetched"
          pullTracked = pull
          commitAll = commit
          pushTracked = push }
    { git = git }

let private postGraph host ops =
    let event =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    CoreMailboxApi.postGraphOnly host testCaller event
    |> Async.RunSynchronously
    |> requireOk "post graph"
    |> ignore

type private Seed =
    { workspaceId: NodeId
      runDefinitionId: NodeId
      focusId: NodeId }

let private markCurrent host nodeId =
    CoreMailboxApi.postNotice host (Notice.NodeParsed nodeId)
    let state =
        CoreMailboxApi.graphAtEvent host
        |> Async.RunSynchronously
        |> requireOk "mark current"
    match Map.tryFind nodeId state.graph.nodes with
    | Some node when Node.documentStateEnum node = Current ->
        state.graph
    | _ ->
        Assert.Fail("NodeParsed did not set Current")
        Unchecked.defaultof<_>

let private seedOperation host operationName =
    let workspaceId, workspaceOps =
        FileNodeOps.planCreateWorkspace (Graph.create ()) "home"
    let runDefinitionId = NodeId.New()
    let focusId = NodeId.New()
    postGraph host workspaceOps
    let graph = markCurrent host workspaceId
    let children = Graph.children graph workspaceId
    postGraph
        host
        [ Op.NewNode(runDefinitionId, operationName)
          Op.NewNode(focusId, "subnode")
          Op.Replace(
              workspaceId,
              children,
              children
              @ [ ChildNode.owner runDefinitionId
                  ChildNode.owner focusId ]) ]
    { workspaceId = workspaceId
      runDefinitionId = runDefinitionId
      focusId = focusId }

let rec private waitForStop host focusId remainingMs =
    task {
        let! history =
            CoreMailboxApi.eventsSince host EventId.zero
            |> Async.StartAsTask
        let stopped =
            history.events
            |> List.tryPick (fun event ->
                match event.body with
                | EventBody.ActorStop(id, result) when id = focusId ->
                    Some result
                | _ -> None)
        match stopped with
        | Some result -> return Some result
        | None when remainingMs <= 0 -> return None
        | None ->
            do! Task.Delay 10
            return! waitForStop host focusId (remainingMs - 10)
    }

let private request seed =
    { zoomId = seed.workspaceId
      focusId = seed.focusId
      runDefinitionId = seed.runDefinitionId
      graphIds =
        [ Graph.rootId
          Graph.workspacesId
          seed.workspaceId
          seed.runDefinitionId
          seed.focusId ]
      eventId = EventId.zero }

let private workspaceRequest seed =
    { request seed with focusId = seed.workspaceId }

let private startTransport dataDir host deps operation actorRequest =
    GithubTransportActor.start
        host
        testCaller
        dataDir
        deps
        operation
        actorRequest
    |> Async.StartAsTask

let private saveOrder root =
    [ $"commit {root}"
      $"pull {root}"
      $"push {root}" ]

let private runActor operation dependencies operationName onPush body =
    task {
        let dataDir = newTempDir ()
        let pool = CoreActorPool.create ()
        let host =
            CoreMailbox.hostWithParsePush
                pool
                (FileAgent.persist (FileAgent.create dataDir))
                admittedCredentials
                onPush
        try
            let seed = seedOperation host operationName
            do! body dataDir host pool operation seed
        finally
            CoreMailboxApi.dispose host
    }

let private withActor operation dependencies operationName body =
    runActor operation dependencies operationName ignore body

let private applyTail label events state =
    match SyncLogic.applyServerTail events state with
    | Ok next -> next
    | Error err ->
        Assert.Fail($"{label}: {err}")
        Unchecked.defaultof<_>

let private offersCancel focusId (state: ClientSyncState) =
    ActorLive.offersCancel focusId state.actorLiveFocusIds

[<Fact>]
let ``git Load tells the client the actor completed`` () =
    let entered =
        TaskCompletionSource<unit>(
            TaskCreationOptions.RunContinuationsAsynchronously)
    let release =
        TaskCompletionSource<unit>(
            TaskCreationOptions.RunContinuationsAsynchronously)
    let pull _ _ =
        entered.TrySetResult() |> ignore
        if not (release.Task.Wait 5000) then
            Error "pull wait timed out"
        else
            Ok "pulled"
    let deps =
        dependencies
            (ResizeArray())
            pull
            (fun _ _ _ -> Ok(tracked, GitSave.nothingToCommitMessage))
            (fun _ _ _ -> Error "push unused")
    withActor GithubTransportOperation.Load deps "load"
        (fun dataDir host _ _ seed -> task {
            try
                let! state =
                    CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
                let baseline = requireOk "state" state
                let! started =
                    startTransport
                        dataDir
                        host
                        deps
                        GithubTransportOperation.Load
                        (workspaceRequest seed)
                requireOk "start Load" started
                do! entered.Task.WaitAsync(TimeSpan.FromSeconds 2.0)
                let! commandEvents =
                    CoreMailboxApi.getEventsSince host baseline.eventId
                    |> Async.StartAsTask
                let afterCommand =
                    applyTail
                        "command response"
                        commandEvents
                        (ClientSyncState.create
                            baseline.graph
                            baseline.eventId
                            (ClientHistory.clear ()))
                Assert.True(
                    offersCancel seed.workspaceId afterCommand,
                    "command response did not show Cancel")
                release.TrySetResult() |> ignore
                let! stopped = waitForStop host seed.workspaceId 2000
                Assert.Equal(Some ActorSucceeded, stopped)
                postGraph
                    host
                    [ Op.SetUpdateTime(
                        seed.focusId,
                        DateTime.UnixEpoch,
                        DateTime.UtcNow) ]
                let! pollEvents =
                    CoreMailboxApi.getEventsSince
                        host
                        afterCommand.eventId
                    |> Async.StartAsTask
                let afterPoll =
                    applyTail "poll" pollEvents afterCommand
                Assert.False(
                    offersCancel seed.workspaceId afterPoll,
                    "Cancel stays: client was not told the actor completed")
            finally
                release.TrySetResult() |> ignore
        })

[<Fact>]
let ``git Load gates pull from Workspace focus`` () =
    let steps = ResizeArray<string>()
    let pull root _ =
        steps.Add($"pull {root}")
        Ok "pulled"
    let commit root message clientHint =
        steps.Add($"commit {root}")
        Assert.Equal("gambol: git Load", message)
        Assert.Equal(None, clientHint)
        Ok(tracked, GitSave.nothingToCommitMessage)
    let push _ _ _ = Error "push unused"
    let deps =
        dependencies steps pull commit push
    withActor GithubTransportOperation.Load deps "load"
        (fun dataDir host pool operation seed -> task {
            let! started =
                startTransport
                    dataDir
                    host
                    deps
                    operation
                    (workspaceRequest seed)
            requireOk "start Load" started
            let! stopped = waitForStop host seed.workspaceId 1000
            Assert.Equal(Some ActorSucceeded, stopped)
            let root = Path.Combine(dataDir, "home")
            Assert.Equal<string list>(
                [ $"commit {root}"
                  $"pull {root}" ],
                steps |> Seq.toList)
            Assert.False(
                Set.contains seed.workspaceId (pool.liveActorNodeIds ()))
        })

[<Fact>]
let ``git Load ends when the pull fails and posts nothing`` () =
    let steps = ResizeArray<string>()
    let pushed = ResizeArray<NodeId>()
    let conflict = "Git conflict: notes/today.md"
    let pull _ _ = Error conflict
    let deps =
        dependencies
            steps
            pull
            (fun _ _ _ -> Ok(tracked, GitSave.nothingToCommitMessage))
            (fun _ _ _ -> Error "push unused")
    runActor
        GithubTransportOperation.Load
        deps
        "load"
        (fun id -> pushed.Add id)
        (fun dataDir host pool operation seed -> task {
            let! started =
                startTransport
                    dataDir
                    host
                    deps
                    operation
                    (workspaceRequest seed)
            requireOk "start Load" started
            let! stopped = waitForStop host seed.workspaceId 1000
            Assert.Equal(Some(ActorFailed conflict), stopped)
            Assert.Empty(pushed)
            Assert.False(
                Set.contains seed.workspaceId (pool.liveActorNodeIds ()))
        })

[<Fact>]
let ``git Save gates commit then releases before push`` () =
    let steps = ResizeArray<string>()
    let pull root _ =
        steps.Add($"pull {root}")
        Ok "pulled"
    let commit root message clientHint =
        steps.Add($"commit {root}")
        Assert.Equal("gambol: git Save", message)
        Assert.Equal(None, clientHint)
        Ok(tracked, "committed")
    let push root received commitOutput =
        steps.Add($"push {root}")
        Assert.Equal(tracked, received)
        Assert.Equal("committed", commitOutput)
        Ok "pushed"
    let deps =
        dependencies steps pull commit push
    withActor GithubTransportOperation.Save deps "save"
        (fun dataDir host _ operation seed -> task {
            let! started =
                startTransport
                    dataDir
                    host
                    deps
                    operation
                    (workspaceRequest seed)
            requireOk "start Save" started
            let! stopped = waitForStop host seed.workspaceId 1000
            Assert.Equal(Some ActorSucceeded, stopped)
            let root = Path.Combine(dataDir, "home")
            Assert.Equal<string list>(saveOrder root, steps |> Seq.toList)
        })

type private NoteSave =
    { dataDir: string
      host: MailboxHost
      operation: GithubTransportOperation
      seed: Seed
      fileId: NodeId
      steps: ResizeArray<string>
      wroteFile: ResizeArray<bool>
      deps: GithubTransportActorDependencies }

let private withNoteSave (body: NoteSave -> Task) =
    let steps = ResizeArray<string>()
    let wroteFile = ResizeArray<bool>()
    let pull root _ =
        steps.Add($"pull {root}")
        Ok "pulled"
    let commit root _ _ =
        steps.Add($"commit {root}")
        let path = Path.Combine(root, "note.txt")
        wroteFile.Add(File.Exists path)
        Ok(tracked, "committed")
    let push root _ _ =
        steps.Add($"push {root}")
        Ok "pushed"
    let deps =
        dependencies steps pull commit push
    withActor GithubTransportOperation.Save deps "save"
        (fun dataDir host _ operation seed -> task {
            let! state =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let graph = (requireOk "state" state).graph
            let fileId, fileOps =
                FileNodeOps.planCreateOwnedFile
                    graph
                    seed.workspaceId
                    "note.txt"
            postGraph host fileOps
            do!
                body
                    { dataDir = dataDir
                      host = host
                      operation = operation
                      seed = seed
                      fileId = fileId
                      steps = steps
                      wroteFile = wroteFile
                      deps = deps }
        })

let private fileRequest (save: NoteSave) =
    let focusRequest = request save.seed
    { focusRequest with
        focusId = save.fileId
        graphIds = focusRequest.graphIds @ [ save.fileId ] }

let private startNoteSave (save: NoteSave) =
    startTransport
        save.dataDir
        save.host
        save.deps
        save.operation
        (fileRequest save)

type private FolderSave =
    { dataDir: string
      host: MailboxHost
      operation: GithubTransportOperation
      seed: Seed
      folderId: NodeId
      steps: ResizeArray<string>
      deps: GithubTransportActorDependencies }

let private withFolderSave (body: FolderSave -> Task) =
    let steps = ResizeArray<string>()
    let pull root _ =
        steps.Add($"pull {root}")
        Ok "pulled"
    let commit root _ _ =
        steps.Add($"commit {root}")
        Ok(tracked, "committed")
    let push root _ _ =
        steps.Add($"push {root}")
        Ok "pushed"
    let deps =
        dependencies steps pull commit push
    withActor GithubTransportOperation.Save deps "save"
        (fun dataDir host _ operation seed -> task {
            let! state =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let graph = (requireOk "state" state).graph
            let folderId, folderOps =
                FileNodeOps.planCreateOwnedDirectory
                    graph
                    seed.workspaceId
                    "folder"
            postGraph host folderOps
            do!
                body
                    { dataDir = dataDir
                      host = host
                      operation = operation
                      seed = seed
                      folderId = folderId
                      steps = steps
                      deps = deps }
        })

let private folderRequest (save: FolderSave) =
    let focusRequest = request save.seed
    { focusRequest with
        focusId = save.folderId
        graphIds = focusRequest.graphIds @ [ save.folderId ] }

let private startFolderSave (save: FolderSave) =
    startTransport
        save.dataDir
        save.host
        save.deps
        save.operation
        (folderRequest save)

[<Fact>]
let ``git Save persists focus then commits pulls and pushes`` () =
    withNoteSave (fun save -> task {
        let! started = startNoteSave save
        requireOk "start Save" started
        let! stopped = waitForStop save.host save.fileId 1000
        Assert.Equal(Some ActorSucceeded, stopped)
        Assert.Equal<bool list>([ true ], save.wroteFile |> Seq.toList)
        let! after =
            CoreMailboxApi.graphAtEvent save.host |> Async.StartAsTask
        let saved = (requireOk "saved" after).graph
        Assert.Equal(
            ParseState.Parsed,
            saved.nodes.[save.fileId].parseState)
        let root = Path.Combine(save.dataDir, "home")
        Assert.Equal<string list>(saveOrder root, save.steps |> Seq.toList)
    })

/// The only Save guard: an Unparsed focus is refused before any persist
/// write, commit, pull, or push (`3a1a0aa8` emptied issue 07 by flipping
/// an Unparsed focus to Parsed without reading it first).
[<Fact>]
let ``git Save on an unparsed file is refused and the file on disk is unchanged`` () =
    withNoteSave (fun save -> task {
        let root = Path.Combine(save.dataDir, "home")
        Directory.CreateDirectory root |> ignore
        let path = Path.Combine(root, "note.txt")
        File.WriteAllText(path, "real content")
        CoreMailboxApi.postNotice
            save.host
            (Notice.NodeUnparsed save.fileId)
        let! started = startNoteSave save
        requireOk "start Save" started
        let! stopped = waitForStop save.host save.fileId 1000
        Assert.Equal(Some(ActorFailed "focused node is unparsed"), stopped)
        Assert.Empty(save.steps)
        Assert.Equal("real content", File.ReadAllText path)
        let! after =
            CoreMailboxApi.graphAtEvent save.host |> Async.StartAsTask
        let saved = (requireOk "saved" after).graph.nodes.[save.fileId]
        Assert.Equal(ParseState.Unparsed, saved.parseState)
    })

/// Same guard for a Directory focus.
[<Fact>]
let ``git Save on an unparsed folder is refused and the folder on disk is unchanged`` () =
    withFolderSave (fun save -> task {
        let root = Path.Combine(save.dataDir, "home")
        let folderPath = Path.Combine(root, "folder")
        Directory.CreateDirectory folderPath |> ignore
        let keptPath = Path.Combine(folderPath, "kept.txt")
        File.WriteAllText(keptPath, "kept")
        CoreMailboxApi.postNotice
            save.host
            (Notice.NodeUnparsed save.folderId)
        let! started = startFolderSave save
        requireOk "start Save" started
        let! stopped = waitForStop save.host save.folderId 1000
        Assert.Equal(Some(ActorFailed "focused node is unparsed"), stopped)
        Assert.Empty(save.steps)
        Assert.Equal("kept", File.ReadAllText keptPath)
        let! after =
            CoreMailboxApi.graphAtEvent save.host |> Async.StartAsTask
        let saved = (requireOk "saved" after).graph.nodes.[save.folderId]
        Assert.Equal(ParseState.Unparsed, saved.parseState)
    })

/// A missing file or folder is not an Unparsed case: a Parsed focus
/// whose folder is gone from disk is not refused.
[<Fact>]
let ``git Save on a Parsed folder missing from disk is not refused`` () =
    withFolderSave (fun save -> task {
        let! started = startFolderSave save
        requireOk "start Save" started
        let! stopped = waitForStop save.host save.folderId 1000
        Assert.Equal(Some ActorSucceeded, stopped)
        let root = Path.Combine(save.dataDir, "home")
        Assert.Equal<string list>(saveOrder root, save.steps |> Seq.toList)
    })

let private persistNoticeId =
    function
    | EventBody.Notice (Notice.NodeParsed id)
    | EventBody.Notice (Notice.NodePersisted (id, _, _))
    | EventBody.Notice (Notice.NodePersisting id)
    | EventBody.Notice (Notice.NodeUnpersisted id)
    | EventBody.Notice (Notice.PersistFailed (id, _)) ->
        Some id
    | _ -> None

[<Fact>]
let ``git Save on a Normal Node leaves that node unchanged then commits pulls and pushes`` () =
    let steps = ResizeArray<string>()
    let pull root _ =
        steps.Add($"pull {root}")
        Ok "pulled"
    let commit root _ _ =
        steps.Add($"commit {root}")
        Ok(tracked, "committed")
    let push root _ _ =
        steps.Add($"push {root}")
        Ok "pushed"
    let deps =
        dependencies steps pull commit push
    withActor GithubTransportOperation.Save deps "save"
        (fun dataDir host _ operation seed -> task {
            let! state =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let before = requireOk "before" state
            let focus = before.graph.nodes.[seed.focusId]
            let workspace = before.graph.nodes.[seed.workspaceId]
            Assert.Equal(Normal, focus.kind)
            let! started =
                startTransport
                    dataDir
                    host
                    deps
                    operation
                    (request seed)
            requireOk "start Save" started
            let! stopped = waitForStop host seed.focusId 1000
            Assert.Equal(Some ActorSucceeded, stopped)
            let! events =
                CoreMailboxApi.getEventsSince host before.eventId
                |> Async.StartAsTask
            let persisted =
                events
                |> List.filter (fun event ->
                    persistNoticeId event.body = Some seed.focusId)
            Assert.Empty(persisted)
            let! afterState =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let after = requireOk "after" afterState
            Assert.Equal(focus, after.graph.nodes.[seed.focusId])
            Assert.Equal(
                Filename.tryValue workspace.name,
                Filename.tryValue
                    after.graph.nodes.[seed.workspaceId].name)
            let root = Path.Combine(dataDir, "home")
            Assert.Equal<string list>(saveOrder root, steps |> Seq.toList)
        })

[<Fact>]
let ``git Save stops when the pull fails and does not push`` () =
    let steps = ResizeArray<string>()
    let conflict = "Git conflict: notes/today.md"
    let pull _ _ =
        steps.Add("pull")
        Error conflict
    let commit _ _ _ =
        steps.Add("commit")
        Ok(tracked, "committed")
    let push _ _ _ =
        steps.Add("push")
        Ok "pushed"
    let deps =
        dependencies steps pull commit push
    withActor GithubTransportOperation.Save deps "save"
        (fun dataDir host _ operation seed -> task {
            let! started =
                startTransport
                    dataDir
                    host
                    deps
                    operation
                    (workspaceRequest seed)
            requireOk "start Save" started
            let! stopped = waitForStop host seed.workspaceId 1000
            Assert.Equal(Some(ActorFailed conflict), stopped)
            Assert.Equal<string list>(
                [ "commit"; "pull" ],
                steps
                |> Seq.filter (fun step ->
                    step = "commit" || step = "pull" || step = "push")
                |> Seq.toList)
        })

[<Fact>]
let ``Peer Actor row is live only while git work runs`` () =
    let steps = ResizeArray<string>()
    let entered = TaskCompletionSource<unit>()
    let release = TaskCompletionSource<unit>()
    let pull _ _ =
        entered.SetResult()
        release.Task.Wait()
        Ok "pulled"
    let deps =
        dependencies
            steps
            pull
            (fun _ _ _ -> Ok(tracked, GitSave.nothingToCommitMessage))
            (fun _ _ _ -> Error "push unused")
    withActor GithubTransportOperation.Load deps "load"
        (fun dataDir host pool operation seed -> task {
            let! started =
                startTransport
                    dataDir
                    host
                    deps
                    operation
                    (workspaceRequest seed)
            requireOk "start Load" started
            do! entered.Task.WaitAsync(TimeSpan.FromSeconds 1.0)
            Assert.True(
                Set.contains seed.workspaceId (pool.liveActorNodeIds ()))
            release.SetResult()
            let! stopped = waitForStop host seed.workspaceId 1000
            Assert.Equal(Some ActorSucceeded, stopped)
            Assert.False(
                Set.contains seed.workspaceId (pool.liveActorNodeIds ()))
        })

[<Theory>]
[<InlineData("load")>]
[<InlineData("save")>]
let ``Load and Save return the same conflict reject shape`` operationName =
    let steps = ResizeArray<string>()
    let conflict = "Git conflict: notes/today.md"
    let pull _ _ = Error conflict
    let commit _ _ _ = Error conflict
    let push _ _ _ = Error "push unused"
    let deps =
        dependencies steps pull commit push
    let operation =
        if operationName = "load" then
            GithubTransportOperation.Load
        else
            GithubTransportOperation.Save
    withActor operation deps operationName
        (fun dataDir host _ operation seed -> task {
            let actorRequest = workspaceRequest seed
            let! started =
                startTransport
                    dataDir
                    host
                    deps
                    operation
                    actorRequest
            requireOk $"start {operationName}" started
            let! stopped = waitForStop host actorRequest.focusId 1000
            Assert.Equal(Some(ActorFailed conflict), stopped)
            Assert.Contains("notes/today.md", conflict)
        })

[<Fact>]
let ``Peer Actor dependencies contain no credential field`` () =
    let fields recordType =
        FSharpType.GetRecordFields recordType
        |> Array.map (fun field -> field.Name.ToLowerInvariant())
    let names =
        Array.append
            (fields typeof<GithubTransportGit>)
            (fields typeof<GithubTransportActorDependencies>)
    Assert.DoesNotContain(
        names,
        fun name ->
            name.Contains("credential")
            || name.Contains("token")
            || name.Contains("secret"))
