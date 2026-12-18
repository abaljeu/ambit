namespace Gambol.Server

open System
open System.Diagnostics
open System.IO
open System.Threading
open Gambol.Shared

/// Process invocation parameters for the command-line Actor.
type CommandRunSpec =
    { program: string
      arguments: string
      workingDirectory: string
      maxOutputLines: int
      cancelToken: CancellationToken }

/// Captured process output and exit code.
type CommandRunOutput =
    { lines: string list
      truncated: bool
      exitCode: int }

/// Result-based process execution seam; no exceptions escape.
type CommandRunner = CommandRunSpec -> Async<Result<CommandRunOutput, string>>

[<RequireQualifiedAccess>]
module CommandActor =

    let defaultMaxOutputLines = 1000

    [<Literal>]
    let private errorCssClass = "error"

    [<Literal>]
    let private unparsedError =
        "operation cannot modify an unparsed document; parse it first"

    type private CommandPrep =
        | PrepFailedNoMark of string
        | PrepFailedMark of string
        | PrepReady of CommandRequest.CommandLine * string

    /// The command Node on the server Graph is a `>` line with a program.
    let isCommandRequest (graph: Graph) (request: ActorStart) : bool =
        match Map.tryFind request.runDefinitionId graph.nodes with
        | None -> false
        | Some node -> Option.isSome (CommandRequest.tryCommandLine node.text)

    let private resolveContainerPath
        (dataDir: string)
        (graph: Graph)
        (containerId: NodeId)
        : Result<string, string> =
        if containerId = Graph.rootId then
            Ok (DocumentPersistPath.dataDirBase dataDir)
        else
            match DocumentPartition.artifactDirectoryRelative graph containerId with
            | None -> Error "no artifact path for enclosing directory"
            | Some relativePath ->
                DocumentPersistPath.resolveUnderDataDir dataDir relativePath

    /// Resolves the enclosing container directory on disk for `nodeId`,
    /// skipping Normal and File Nodes, and verifies that it exists.
    let resolveWorkingDirectory
        (dataDir: string)
        (graph: Graph)
        (nodeId: NodeId)
        : Result<string, string> =
        if String.IsNullOrWhiteSpace dataDir then
            Error "data directory is not configured"
        else
            let isContainer (node: Node) = NodeKind.container node.kind
            match GraphQuery.enclosing graph isContainer nodeId with
            | None -> Error "no enclosing directory for node"
            | Some containerId ->
                match resolveContainerPath dataDir graph containerId with
                | Error err -> Error err
                | Ok fullPath ->
                    if Directory.Exists fullPath then
                        Ok fullPath
                    else
                        Error $"working directory does not exist: {fullPath}"

    /// Reads every line to end of stream; keeps the first `maxLines`.
    let rec private readCapped
        (reader: StreamReader)
        (maxLines: int)
        (kept: string list, count: int, truncated: bool)
        : Async<string list * bool> =
        async {
            let! line = reader.ReadLineAsync() |> Async.AwaitTask
            match line with
            | null -> return List.rev kept, truncated
            | text when count < maxLines ->
                return! readCapped reader maxLines (text :: kept, count + 1, truncated)
            | _ -> return! readCapped reader maxLines (kept, count, true)
        }

    let private captureOutput (spec: CommandRunSpec) (proc: Process) =
        async {
            let stderrTask = proc.StandardError.ReadToEndAsync()
            let! lines, truncated =
                readCapped proc.StandardOutput spec.maxOutputLines ([], 0, false)
            do! proc.WaitForExitAsync() |> Async.AwaitTask
            let! _ = Async.AwaitTask stderrTask
            return
                { lines = lines
                  truncated = truncated
                  exitCode = proc.ExitCode }
        }

    /// Runs the command with Process.Start and no shell. Stdout drains to exit.
    let productionRunner : CommandRunner =
        fun spec ->
            async {
                try
                    use proc =
                        ProcessExec.start
                            spec.program
                            spec.arguments
                            (ProcessExec.withWorkingDirectory spec.workingDirectory)
                    if isNull proc then
                        return Error "failed to start process"
                    else
                        let! output = captureOutput spec proc
                        return Ok output
                with ex ->
                    return Error ex.Message
            }

    let private addErrorClassOps (graph: Graph) (nodeId: NodeId) : Op list =
        match Map.tryFind nodeId graph.nodes with
        | None -> []
        | Some node when CssClass.contains errorCssClass node.cssClasses -> []
        | Some node ->
            let next =
                CssClass.toList node.cssClasses @ [ errorCssClass ]
                |> CssClass.ofList
            [ Op.SetClasses(nodeId, node.cssClasses, next) ]

    /// Posts `ops` as one atomic Actor Change.
    let private postOps (changes: ActorChanges) (ops: Op list) =
        let event: Ev =
            { id = EventId.zero
              submissionId = Guid.NewGuid()
              authority = Authority "Actor"
              commandName = "Run"
              body = EventBody.Change ops }
        changes.postChanges [ event ]

    /// The run already fails with its own message, so a refused mark adds none.
    let private postErrorClass
        (graph: Graph)
        (nodeId: NodeId)
        (changes: ActorChanges)
        : Async<unit> =
        async {
            match addErrorClassOps graph nodeId with
            | [] -> ()
            | ops ->
                let! _ = postOps changes ops
                ()
        }

    /// Child text that follows the kept lines when output passed the cap.
    [<Literal>]
    let private truncatedLine = "output truncated"

    /// Replaces the focus node's children with one plain child per line.
    let private outputChildOps (graph: Graph) (focusId: NodeId) (output: CommandRunOutput) =
        let lines =
            if output.truncated then output.lines @ [ truncatedLine ] else output.lines
        (ExprRun.materialise graph focusId (List.map ExprAnswer.Text lines)).ops

    let private prepareRun
        (dataDir: string)
        (graph: Graph)
        (runDefinitionId: NodeId)
        (focusId: NodeId)
        : CommandPrep =
        let isInaccessible =
            DocumentPartition.isMemberOfInaccessibleDocument graph
        if isInaccessible focusId || isInaccessible runDefinitionId then
            PrepFailedNoMark unparsedError
        else
            match
                Map.tryFind runDefinitionId graph.nodes
                |> Option.bind (fun node ->
                    CommandRequest.tryCommandLine node.text)
            with
            | None -> PrepFailedNoMark "no command found"
            | Some cmd ->
                match resolveWorkingDirectory dataDir graph focusId with
                | Error err -> PrepFailedMark err
                | Ok workDir -> PrepReady(cmd, workDir)

    /// Command-line Actor function. `runDefinitionId` holds `> program args`.
    let functionActorAt
        (dataDir: string)
        (runner: CommandRunner)
        (runDefinitionId: NodeId)
        (focusId: NodeId)
        : Gambol.Shared.ActorFunction =
        fun run changes ->
            async {
                let graph = run.getGraph ()
                match prepareRun dataDir graph runDefinitionId focusId with
                | PrepFailedNoMark msg ->
                    return ActorFailed msg
                | PrepFailedMark msg ->
                    do! postErrorClass graph focusId changes
                    return ActorFailed msg
                | PrepReady (cmd, workDir) ->
                    let! cancelToken = Async.CancellationToken
                    let spec =
                        { program = cmd.program
                          arguments = cmd.arguments
                          workingDirectory = workDir
                          maxOutputLines = defaultMaxOutputLines
                          cancelToken = cancelToken }
                    match! runner spec with
                    | Error msg ->
                        do! postErrorClass graph focusId changes
                        return ActorFailed msg
                    | Ok output ->
                        let atExit = run.getGraph ()
                        match! postOps changes (outputChildOps atExit focusId output) with
                        | Ok () -> return ActorSucceeded
                        | Error msg -> return ActorFailed msg
            }
