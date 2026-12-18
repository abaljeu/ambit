module Gambol.Server.Tests.CommandActorTests

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Xunit
open Gambol.Server
open Gambol.Shared
open Gambol.Server.Tests.TestBackend

let private posted (commandName: string) (body: EventBody) : Ev =
    { id = EventId.zero
      submissionId = Guid.NewGuid()
      authority = Authority "Browser"
      commandName = commandName
      body = body }

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err -> failwith $"{label}: {err}"

let private commandStartEvent
    (zoomId: NodeId)
    (nodeId: NodeId)
    (eventId: EventId)
    : Ev =
    let request: ActorStart =
        { zoomId = zoomId
          focusId = nodeId
          runDefinitionId = nodeId
          graphIds = [ zoomId; nodeId ]
          eventId = eventId }
    posted "Run" (EventBody.ActorStart request)

let private createCommandHost (dataDir: string) (runner: CommandRunner) =
    let stopped = TaskCompletionSource<ActorResult>()
    let wrappedCommand runDefId focusId : Gambol.Shared.ActorFunction =
        fun run changes ->
            async {
                let! result =
                    CommandActor.functionActorAt
                        dataDir
                        runner
                        runDefId
                        focusId
                        run
                        changes
                stopped.TrySetResult result |> ignore
                return result
            }
    let install: BootActors =
        { keys = AiKeys.empty
          repos = []
          grok = AskCancelHarness.unusedGrokBinding
          search = SearchActor.searchActorAt
          command = wrappedCommand }
    let pool = CoreActorPool.createWithInstall install
    let deps =
        { FileAgent.defaultDependencies dataDir with
            persistNode = fun _ _ _ -> Ok DateTime.UtcNow }
    let host =
        CoreMailbox.host
            pool
            (FileAgent.persist (FileAgent.createWithDependencies deps dataDir))
            admittedCredentials
    host, stopped

let private seedCommandTree (host: MailboxHost) = task {
    let! state = CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
    let graph = (requireOk "initial state" state).graph
    let oldRootKids = Graph.children graph Graph.rootId
    let wsId = NodeId.New()
    let dirId = NodeId.New()
    let fileId = NodeId.New()
    let rootCmdId = NodeId.New()
    let wsCmdId = NodeId.New()
    let fileChildCmdId = NodeId.New()
    let ops =
        [ Op.NewSpecialNode(wsId, Workspace, "home")
          Op.Replace(Graph.workspacesId, [], [ ChildNode.owner wsId ])
          Op.NewSpecialNode(dirId, Directory, "docs")
          Op.NewSpecialNode(fileId, File, "note.md")
          Op.NewNode(rootCmdId, "> git status -s")
          Op.NewNode(wsCmdId, "> echo hi")
          Op.NewNode(fileChildCmdId, "> git status -s")
          Op.Replace(
              Graph.rootId,
              oldRootKids,
              oldRootKids @ [ ChildNode.owner rootCmdId ])
          Op.Replace(
              wsId,
              [],
              [ ChildNode.owner wsCmdId; ChildNode.owner dirId ])
          Op.Replace(dirId, [], [ ChildNode.owner fileId ])
          Op.Replace(fileId, [], [ ChildNode.owner fileChildCmdId ]) ]
    let! seeded =
        CoreMailboxApi.postEvents host testCaller [ posted "seed" (EventBody.Change ops) ]
        |> Async.StartAsTask
    return
        (requireOk "seed" seeded,
         wsId,
         dirId,
         fileId,
         rootCmdId,
         wsCmdId,
         fileChildCmdId)
}

[<Fact>]
let ``CommandActor resolves directory for ROOT Workspace Directory File Normal and runs``
    ()
    =
    task {
        let dataDir = newTempDir ()
        let baseDir = DocumentPersistPath.dataDirBase dataDir
        let docsDir = Path.Combine(baseDir, "home", "docs")
        Directory.CreateDirectory(docsDir) |> ignore
        let specs = ConcurrentQueue<CommandRunSpec>()
        let runner: CommandRunner =
            fun spec ->
                specs.Enqueue(spec)
                async.Return(
                    Ok { lines = []; truncated = false; exitCode = 0 })
        let host, stopped = createCommandHost dataDir runner
        try
            let! accepted, _, dirId, fileId, rootCmdId, wsCmdId, fileCmdId =
                seedCommandTree host
            let! stateRes =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let state = requireOk "graph" stateRes
            Assert.Equal(
                Ok baseDir,
                CommandActor.resolveWorkingDirectory
                    dataDir state.graph rootCmdId)
            Assert.Equal(
                Ok (Path.Combine(baseDir, "home")),
                CommandActor.resolveWorkingDirectory
                    dataDir state.graph wsCmdId)
            Assert.Equal(
                Ok docsDir,
                CommandActor.resolveWorkingDirectory
                    dataDir state.graph dirId)
            Assert.Equal(
                Ok docsDir,
                CommandActor.resolveWorkingDirectory
                    dataDir state.graph fileId)
            Assert.Equal(
                Ok docsDir,
                CommandActor.resolveWorkingDirectory
                    dataDir state.graph fileCmdId)
            let! postedRes =
                CoreMailboxApi.postEvents
                    host
                    testCaller
                    [ commandStartEvent Graph.rootId fileCmdId accepted.eventId ]
                |> Async.StartAsTask
            requireOk "post start" postedRes |> ignore
            let! actorResult = stopped.Task
            Assert.Equal(ActorSucceeded, actorResult)
            let ok, spec = specs.TryDequeue()
            Assert.True(ok, "fake runner was not invoked")
            Assert.True(specs.IsEmpty)
            Assert.Equal("git", spec.program)
            Assert.Equal("status -s", spec.arguments)
            Assert.Equal(docsDir, spec.workingDirectory)
            Assert.Equal(CommandActor.defaultMaxOutputLines, spec.maxOutputLines)
            let! history =
                CoreMailboxApi.eventsSince host EventId.zero
                |> Async.StartAsTask
            Assert.True(
                hasStartActor "command" fileCmdId history.events,
                "Order.StartActor missing")
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``CommandActor sets error class and returns ActorFailed on missing directory``
    ()
    =
    task {
        let dataDir = newTempDir ()
        let specs = ConcurrentQueue<CommandRunSpec>()
        let runner: CommandRunner =
            fun spec ->
                specs.Enqueue(spec)
                async.Return(
                    Ok { lines = []; truncated = false; exitCode = 0 })
        let host, stopped = createCommandHost dataDir runner
        try
            let wsId = NodeId.New()
            let missingDirId = NodeId.New()
            let cmdId = NodeId.New()
            let ops =
                [ Op.NewSpecialNode(wsId, Workspace, "home")
                  Op.Replace(Graph.workspacesId, [], [ ChildNode.owner wsId ])
                  Op.NewSpecialNode(missingDirId, Directory, "missing")
                  Op.Replace(wsId, [], [ ChildNode.owner missingDirId ])
                  Op.NewNode(cmdId, "> echo hi")
                  Op.Replace(missingDirId, [], [ ChildNode.owner cmdId ]) ]
            let! seeded =
                CoreMailboxApi.postEvents
                    host testCaller [ posted "seed" (EventBody.Change ops) ]
                |> Async.StartAsTask
            let accepted = requireOk "seed" seeded
            let! postedRes =
                CoreMailboxApi.postEvents
                    host
                    testCaller
                    [ commandStartEvent Graph.rootId cmdId accepted.eventId ]
                |> Async.StartAsTask
            requireOk "post start" postedRes |> ignore
            let! actorResult = stopped.Task
            Assert.True(specs.IsEmpty, "runner must not run on missing dir")
            match actorResult with
            | ActorFailed msg ->
                Assert.False(String.IsNullOrWhiteSpace msg)
            | other ->
                Assert.Fail($"expected ActorFailed, got {other}")
            let! stateRes =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let graph = (requireOk "graph" stateRes).graph
            Assert.True(CssClass.contains "error" graph.nodes.[cmdId].cssClasses)
            Assert.Empty(Graph.children graph cmdId)
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``CommandActor sets error class and returns ActorFailed when process launch fails``
    ()
    =
    task {
        let dataDir = newTempDir ()
        let runner: CommandRunner =
            fun _ -> async.Return(Error "executable not found")
        let host, stopped = createCommandHost dataDir runner
        try
            let! accepted, _, _, _, rootCmdId, _, _ = seedCommandTree host
            let! postedRes =
                CoreMailboxApi.postEvents
                    host
                    testCaller
                    [ commandStartEvent Graph.rootId rootCmdId accepted.eventId ]
                |> Async.StartAsTask
            requireOk "post start" postedRes |> ignore
            let! actorResult = stopped.Task
            Assert.Equal(ActorFailed "executable not found", actorResult)
            let! stateRes =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let graph = (requireOk "graph" stateRes).graph
            Assert.True(CssClass.contains "error" graph.nodes.[rootCmdId].cssClasses)
            Assert.Empty(Graph.children graph rootCmdId)
            let badSpec =
                { program = Path.Combine(dataDir, "missing-executable-xyz")
                  arguments = ""
                  workingDirectory = dataDir
                  maxOutputLines = CommandActor.defaultMaxOutputLines
                  cancelToken = CancellationToken.None }
            let! prodResult =
                CommandActor.productionRunner badSpec |> Async.StartAsTask
            match prodResult with
            | Error err -> Assert.False(String.IsNullOrWhiteSpace err)
            | Ok _ -> Assert.Fail("expected productionRunner Error")
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``CommandActor fails with no launch and no SetClasses on an Unparsed document``
    ()
    =
    task {
        let dataDir = newTempDir ()
        let baseDir = DocumentPersistPath.dataDirBase dataDir
        Directory.CreateDirectory(Path.Combine(baseDir, "home", "docs")) |> ignore
        let specs = ConcurrentQueue<CommandRunSpec>()
        let runner: CommandRunner =
            fun spec ->
                specs.Enqueue(spec)
                async.Return(
                    Ok { lines = []; truncated = false; exitCode = 0 })
        let host, stopped = createCommandHost dataDir runner
        try
            let! _, _, _, fileId, _, _, fileCmdId = seedCommandTree host
            CoreMailboxApi.postNotice host (Notice.NodeUnparsed fileId)
            let! unparsedRes =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let unparsedState = requireOk "unparsed graph" unparsedRes
            Assert.True(
                DocumentPartition.isMemberOfInaccessibleDocument
                    unparsedState.graph
                    fileCmdId)
            let! postedRes =
                CoreMailboxApi.postEvents
                    host
                    testCaller
                    [ commandStartEvent Graph.rootId fileCmdId unparsedState.eventId ]
                |> Async.StartAsTask
            requireOk "post start" postedRes |> ignore
            let! actorResult = stopped.Task
            Assert.True(specs.IsEmpty, "runner must not run on unparsed doc")
            match actorResult with
            | ActorFailed msg ->
                Assert.Contains("unparsed", msg, StringComparison.OrdinalIgnoreCase)
            | other ->
                Assert.Fail($"expected ActorFailed, got {other}")
            let! afterRes =
                CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let afterGraph = (requireOk "after graph" afterRes).graph
            Assert.False(
                CssClass.contains "error" afterGraph.nodes.[fileCmdId].cssClasses)
            let! history =
                CoreMailboxApi.eventsSince host EventId.zero
                |> Async.StartAsTask
            let setClassesPosted =
                history.events
                |> List.exists (fun event ->
                    match event.body with
                    | EventBody.Change ops ->
                        ops
                        |> List.exists (function
                            | Op.SetClasses(id, _, _) -> id = fileCmdId
                            | _ -> false)
                    | _ -> false)
            Assert.False(setClassesPosted, "SetClasses posted on unparsed doc")
        finally
            CoreMailboxApi.dispose host
    }
