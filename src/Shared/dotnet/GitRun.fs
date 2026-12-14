namespace Gambol.Shared

open System
open System.Diagnostics
open System.IO

/// Sole entry point for invoking the `git` process from .NET hosts/tests.
[<RequireQualifiedAccess>]
module GitRun =

    let private callGate = obj ()

    let private inFlight =
        System.Collections.Generic.Dictionary<string, int>(
            System.StringComparer.Ordinal)

    let private repoKey (repoDir: string) =
        if String.IsNullOrWhiteSpace repoDir then
            Path.GetFullPath "."
        else
            Path.GetFullPath repoDir

    let private adjust (key: string) (delta: int) =
        let found, count = inFlight.TryGetValue key
        let next = (if found then count else 0) + delta
        if next > 0 then
            inFlight[key] <- next
        elif found then
            inFlight.Remove key |> ignore

    /// One gate covers the in-flight count. The git process runs outside it.
    let withCallGate (action: unit -> 'a) : 'a =
        lock callGate action

    let noteCallStart (repoDir: string) =
        let key = repoKey repoDir
        withCallGate (fun () -> adjust key 1)

    let noteCallFinish (repoDir: string) =
        let key = repoKey repoDir
        withCallGate (fun () -> adjust key -1)

    let callInFlight (repoDir: string) =
        let key = repoKey repoDir
        withCallGate (fun () ->
            let found, count = inFlight.TryGetValue key
            found && count > 0)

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

    /// Common case: run git in workDir. Ok trimmed stdout when exit 0.
    let gitExec (workDir: string) (arguments: string) : Result<string, string> =
        let repo = repoKey workDir
        noteCallStart repo
        try
            match
                ProcessExec.runCapture
                    "git"
                    arguments
                    (ProcessExec.withWorkingDirectory workDir)
                    None
            with
            | Ok(0, stdout, _) -> Ok(stdout.Trim())
            | Ok(_, stdout, stderr) -> Error(combineOutput stdout stderr)
            | Error e -> Error e
        finally
            noteCallFinish repo

    /// Capture exit code + trimmed streams; configure owns cwd/args/env/stdin.
    let gitCapture
        (configure: ProcessStartInfo -> unit)
        (writeStdin: (StreamWriter -> unit) option)
        : Result<int * string * string, string> =
        let started = [| false |]
        let repo = [| "" |]
        let wrapped (psi: ProcessStartInfo) =
            configure psi
            let key = repoKey psi.WorkingDirectory
            noteCallStart key
            repo[0] <- key
            started[0] <- true
        try
            match ProcessExec.runCapture "git" "" wrapped writeStdin with
            | Ok(code, stdout, stderr) ->
                Ok(code, stdout.Trim(), stderr.Trim())
            | Error e -> Error e
        finally
            if started[0] then
                noteCallFinish repo[0]

    let isAvailable () : bool =
        match gitExec (Path.GetTempPath()) "--version" with
        | Ok _ -> true
        | Error _ -> false
