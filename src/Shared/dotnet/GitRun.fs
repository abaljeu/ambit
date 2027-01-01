namespace Gambol.Shared

open System
open System.Diagnostics
open System.IO
open System.Threading.Tasks

/// Sole entry point for invoking the `git` process from .NET hosts/tests.
[<RequireQualifiedAccess>]
module GitRun =

    let private combineOutput (stdout: string) (stderr: string) : string =
        let out = if isNull stdout then "" else stdout.Trim()
        let err = if isNull stderr then "" else stderr.Trim()
        if err = "" then out
        elif out = "" then err
        elif err.IndexOf(out, StringComparison.OrdinalIgnoreCase) >= 0 then
            err
        elif out.IndexOf(err, StringComparison.OrdinalIgnoreCase) >= 0 then
            out
        else
            out + Environment.NewLine + err

    type private RepoEntry = { sync: obj; queued: int }

    type private QueueWait =
        { key: string
          needed: int
          ready: TaskCompletionSource<unit> }

    type private RepoTable =
        { entries: Map<string, RepoEntry>
          waits: QueueWait list }

    type private RepoMessage =
        | Acquire of string * AsyncReplyChannel<obj>
        | Release of string * AsyncReplyChannel<unit>
        | WaitQueued of
            string * int * TaskCompletionSource<unit> * AsyncReplyChannel<unit>

    let private trimSeps (path: string) =
        path.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar)

    /// Canonical work-tree root. A `.git` directory path becomes its parent.
    let private canonicalRoot (path: string) : string =
        let start =
            if String.IsNullOrWhiteSpace path then
                Environment.CurrentDirectory
            else
                path
        let full = trimSeps (Path.GetFullPath start)
        let name = Path.GetFileName full
        if String.Equals(name, ".git", StringComparison.OrdinalIgnoreCase) then
            match Path.GetDirectoryName full with
            | null
            | "" -> full
            | parent -> trimSeps parent
        else
            full

    let private queuedOf (key: string) (entries: Map<string, RepoEntry>) =
        match Map.tryFind key entries with
        | Some entry -> entry.queued
        | None -> 0

    let private signalReady
        (key: string)
        (count: int)
        (waits: QueueWait list)
        =
        let ready, waiting =
            waits
            |> List.partition (fun wait ->
                wait.key = key && count >= wait.needed)
        ready |> List.iter (fun wait -> wait.ready.TrySetResult() |> ignore)
        waiting

    let private acquireEntry (key: string) (state: RepoTable) =
        let entry =
            match Map.tryFind key state.entries with
            | Some existing -> { existing with queued = existing.queued + 1 }
            | None -> { sync = obj (); queued = 1 }
        let entries = Map.add key entry state.entries
        let waits = signalReady key entry.queued state.waits
        entry.sync, { entries = entries; waits = waits }

    let private releaseEntry (key: string) (state: RepoTable) : RepoTable =
        match Map.tryFind key state.entries with
        | None -> state
        | Some entry when entry.queued > 1 ->
            let updated = { entry with queued = entry.queued - 1 }
            { state with entries = Map.add key updated state.entries }
        | Some _ ->
            { state with entries = Map.remove key state.entries }

    let private registerWait
        (key: string)
        (needed: int)
        (ready: TaskCompletionSource<unit>)
        (state: RepoTable)
        : RepoTable =
        if queuedOf key state.entries >= needed then
            ready.TrySetResult() |> ignore
            state
        else
            let wait = { key = key; needed = needed; ready = ready }
            { state with waits = wait :: state.waits }

    let private coordinator =
        MailboxProcessor<RepoMessage>.Start(fun inbox ->
            let rec loop state =
                async {
                    match! inbox.Receive() with
                    | Acquire(key, reply) ->
                        let sync, nextState = acquireEntry key state
                        reply.Reply sync
                        return! loop nextState
                    | Release(key, reply) ->
                        let nextState = releaseEntry key state
                        reply.Reply()
                        return! loop nextState
                    | WaitQueued(key, needed, ready, reply) ->
                        let nextState = registerWait key needed ready state
                        reply.Reply()
                        return! loop nextState
                }
            loop { entries = Map.empty; waits = [] })

    /// Tests wait until this many `withRepository` calls for root have started.
    let waitUntilQueued (repositoryRoot: string) (count: int) : Task =
        let key = canonicalRoot repositoryRoot
        let ready =
            TaskCompletionSource<unit>(
                TaskCreationOptions.RunContinuationsAsynchronously)
        coordinator.PostAndReply(fun reply ->
            WaitQueued(key, count, ready, reply))
        ready.Task

    /// Hold the reentrant lock for this repository root.
    let withRepository
        (repositoryRoot: string)
        (action: unit -> 'a)
        : 'a =
        let key = canonicalRoot repositoryRoot
        let sync =
            coordinator.PostAndReply(fun reply -> Acquire(key, reply))
        try
            lock sync action
        finally
            coordinator.PostAndReply(fun reply -> Release(key, reply))

    let private captureKey (psi: ProcessStartInfo) : string =
        match psi.Environment.TryGetValue "GIT_DIR" with
        | true, gitDir when not (String.IsNullOrWhiteSpace gitDir) ->
            gitDir
        | _ -> psi.WorkingDirectory

    /// Common case: run git in workDir. Ok trimmed stdout when exit 0.
    let gitExec (workDir: string) (arguments: string) : Result<string, string> =
        withRepository workDir (fun () ->
            match
                ProcessExec.runCapture
                    "git"
                    arguments
                    (ProcessExec.withWorkingDirectory workDir)
                    None
            with
            | Ok(0, stdout, _) -> Ok(stdout.Trim())
            | Ok(_, stdout, stderr) -> Error(combineOutput stdout stderr)
            | Error e -> Error e)

    /// Capture exit code + trimmed streams; configure owns cwd/args/env/stdin.
    let gitCapture
        (configure: ProcessStartInfo -> unit)
        (writeStdin: (StreamWriter -> unit) option)
        : Result<int * string * string, string> =
        let psi = ProcessExec.startInfo "git" ""
        configure psi
        withRepository (captureKey psi) (fun () ->
            match ProcessExec.runCapture "git" "" configure writeStdin with
            | Ok(code, stdout, stderr) ->
                Ok(code, stdout.Trim(), stderr.Trim())
            | Error e -> Error e)

    let isAvailable () : bool =
        match gitExec (Path.GetTempPath()) "--version" with
        | Ok _ -> true
        | Error _ -> false
