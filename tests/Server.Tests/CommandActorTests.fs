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

let private createCommandHostWith
    (dataDir: string)
    (runner: CommandRunner)
    (onStop: ActorResult -> unit)
    =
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
                onStop result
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
    CoreMailbox.host
        pool
        (FileAgent.persist (FileAgent.createWithDependencies deps dataDir))
        admittedCredentials

let private createCommandHost (dataDir: string) (runner: CommandRunner) =
    let stopped = TaskCompletionSource<ActorResult>()
    let host =
        createCommandHostWith dataDir runner (stopped.TrySetResult >> ignore)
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

let private linesRunner (lines: string list) : CommandRunner =
    fun _ -> async.Return(Ok { lines = lines; truncated = false; exitCode = 0 })

/// Seeds `text` as a Normal child of ROOT with owned children reading `prior`.
let private seedRootCommand (host: MailboxHost) (text: string) (prior: string list) =
    task {
        let! state = CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
        let rootKids = Graph.children (requireOk "initial" state).graph Graph.rootId
        let cmdId = NodeId.New()
        let priorIds = prior |> List.map (fun _ -> NodeId.New())
        let ops =
            [ Op.NewNode(cmdId, text)
              Op.Replace(Graph.rootId, rootKids, rootKids @ [ ChildNode.owner cmdId ]) ]
            @ List.map2 (fun id t -> Op.NewNode(id, t)) priorIds prior
            @ (if List.isEmpty prior then []
               else [ Op.Replace(cmdId, [], ChildNode.owners priorIds) ])
        let! seeded =
            CoreMailboxApi.postEvents host testCaller [ posted "seed" (EventBody.Change ops) ]
            |> Async.StartAsTask
        requireOk "seed" seeded |> ignore
        return cmdId, priorIds
    }

let private startCommand (host: MailboxHost) (cmdId: NodeId) =
    task {
        let! state = CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
        let eventId = (requireOk "graph" state).eventId
        let! res =
            CoreMailboxApi.postEvents
                host testCaller [ commandStartEvent Graph.rootId cmdId eventId ]
            |> Async.StartAsTask
        requireOk "post start" res |> ignore
    }

/// The children of `nodeId` as (ownership, kind, classes, text).
let private childRows (host: MailboxHost) (nodeId: NodeId) =
    task {
        let! state = CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
        let graph = (requireOk "graph" state).graph
        return
            Graph.children graph nodeId
            |> List.map (fun kid ->
                let node = graph.nodes.[kid.id]
                kid.ref, node.kind, CssClass.toList node.cssClasses, node.text)
    }

let private textsOf rows = rows |> List.map (fun (_, _, _, text) -> text)

let private newCommandDataDir () =
    let dataDir = newTempDir ()
    Directory.CreateDirectory(DocumentPersistPath.dataDirBase dataDir) |> ignore
    dataDir

[<Fact>]
let ``CommandActor replaces prior children with one plain owned child per stdout line`` () =
    task {
        let runner = linesRunner [ "alpha"; "beta"; "gamma" ]
        let host, stopped = createCommandHost (newCommandDataDir ()) runner
        try
            let! cmdId, priorIds = seedRootCommand host "> ls" [ "old" ]
            do! startCommand host cmdId
            let! actorResult = stopped.Task
            Assert.Equal(ActorSucceeded, actorResult)
            let! rows = childRows host cmdId
            let plain text = Ownership.Owner, Normal, ([]: string list), text
            Assert.Equal<(Ownership * NodeKind * string list * string) list>(
                [ plain "alpha"; plain "beta"; plain "gamma" ], rows)
            let! state = CoreMailboxApi.graphAtEvent host |> Async.StartAsTask
            let kids = Graph.children (requireOk "graph" state).graph cmdId
            Assert.DoesNotContain(kids, fun kid -> List.contains kid.id priorIds)
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``CommandActor clears prior children when stdout has no lines`` () =
    task {
        let host, stopped = createCommandHost (newCommandDataDir ()) (linesRunner [])
        try
            let! cmdId, _ = seedRootCommand host "> true" [ "old one"; "old two" ]
            do! startCommand host cmdId
            let! actorResult = stopped.Task
            Assert.Equal(ActorSucceeded, actorResult)
            let! rows = childRows host cmdId
            Assert.Empty(rows)
        finally
            CoreMailboxApi.dispose host
    }

[<Fact>]
let ``CommandActor re-run replaces the children of the first run`` () =
    task {
        let outputs = ConcurrentQueue([ [ "first a"; "first b" ]; [ "second" ] ])
        let runner: CommandRunner =
            fun spec ->
                let _, lines = outputs.TryDequeue()
                linesRunner lines spec
        let stops = Channels.Channel.CreateUnbounded<ActorResult>()
        let host =
            createCommandHostWith
                (newCommandDataDir ()) runner (stops.Writer.TryWrite >> ignore)
        try
            let! cmdId, _ = seedRootCommand host "> date" []
            do! startCommand host cmdId
            let! first = stops.Reader.ReadAsync()
            Assert.Equal(ActorSucceeded, first)
            let! firstRows = childRows host cmdId
            Assert.Equal(2, firstRows.Length)
            do! startCommand host cmdId
            let! second = stops.Reader.ReadAsync()
            Assert.Equal(ActorSucceeded, second)
            let! rows = childRows host cmdId
            Assert.Equal<string list>(
                [ "second" ], textsOf rows)
        finally
            CoreMailboxApi.dispose host
    }

/// Prints 1..20000, well past the cap and past an OS pipe buffer,
/// so the process exits only when the actor keeps draining stdout.
let private manyLinesCommand =
    if OperatingSystem.IsWindows() then
        "> cmd /c for /L %i in (1,1,20000) do @echo %i"
    else
        "> seq 1 20000"

[<Fact>]
let ``CommandActor keeps 1000 stdout lines then output truncated and drains to exit`` () =
    task {
        let host, stopped =
            createCommandHost (newCommandDataDir ()) CommandActor.productionRunner
        try
            let! cmdId, _ = seedRootCommand host manyLinesCommand [ "old" ]
            do! startCommand host cmdId
            let! actorResult = stopped.Task
            Assert.Equal(ActorSucceeded, actorResult)
            let! rows = childRows host cmdId
            let expected =
                [ for n in 1..1000 -> string n ] @ [ "output truncated" ]
            Assert.Equal<string list>(
                expected, textsOf rows)
        finally
            CoreMailboxApi.dispose host
    }
