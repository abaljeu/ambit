namespace Gambol.Shared

open System
open System.Collections.Generic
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

    let private gate = obj ()

    let private locks =
        Dictionary<string, obj>(StringComparer.Ordinal)

    let private queued =
        Dictionary<string, int>(StringComparer.Ordinal)

    let private queueWaits =
        ref ([]: (string * int * TaskCompletionSource<unit>) list)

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

    let private lockFor (key: string) : obj =
        lock gate (fun () ->
            match locks.TryGetValue key with
            | true, value -> value
            | false, _ ->
                let value = obj ()
                locks[key] <- value
                value)

    let private queuedCount (key: string) =
        match queued.TryGetValue key with
        | true, count -> count
        | false, _ -> 0

    let private signalQueued (key: string) =
        let count = queuedCount key
        let ready, waiting =
            queueWaits.Value
            |> List.partition (fun (waitKey, needed, _) ->
                waitKey = key && count >= needed)
        queueWaits.Value <- waiting
        ready
        |> List.iter (fun (_, _, ready) ->
            ready.TrySetResult() |> ignore)

    /// Tests wait until this many `withRepository` calls for root have started.
    let waitUntilQueued (repositoryRoot: string) (count: int) : Task =
        let key = canonicalRoot repositoryRoot
        lock gate (fun () ->
            if queuedCount key >= count then
                Task.CompletedTask
            else
                let ready =
                    TaskCompletionSource<unit>(
                        TaskCreationOptions.RunContinuationsAsynchronously)
                queueWaits.Value <-
                    (key, count, ready) :: queueWaits.Value
                ready.Task)

    /// Hold the reentrant lock for this repository root.
    let withRepository
        (repositoryRoot: string)
        (action: unit -> 'a)
        : 'a =
        let key = canonicalRoot repositoryRoot
        let sync = lockFor key
        lock gate (fun () ->
            queued[key] <- queuedCount key + 1
            signalQueued key)
        try
            lock sync action
        finally
            lock gate (fun () ->
                queued[key] <- queuedCount key - 1)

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
