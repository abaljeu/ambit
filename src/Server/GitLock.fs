namespace Gambol.Server

open System
open System.IO
open Gambol.Shared

[<RequireQualifiedAccess>]
module GitLock =

    let private outsideError = "Path is outside the Workspace tree."

    let private workspaceError = "This tool runs on a Workspace Node."

    type private LockFile =
        { name: string
          path: string }

    type private RepoTree =
        { repoDir: string
          gitFinal: string option
          locks: LockFile list }

    let private trimSep (path: string) =
        path.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar)

    let private withSep (path: string) =
        trimSep path + string Path.DirectorySeparatorChar

    let private isUnder (root: string) (path: string) =
        let rootSep = withSep (Path.GetFullPath root)
        let pathSep = withSep (Path.GetFullPath path)
        pathSep.StartsWith(rootSep, StringComparison.OrdinalIgnoreCase)

    let private isReparsePoint (path: string) =
        try
            File.GetAttributes(path).HasFlag FileAttributes.ReparsePoint
        with _ ->
            false

    let private finalDirectory (path: string) : Result<string, string> =
        let full = Path.GetFullPath path
        if not (Directory.Exists full) && not (isReparsePoint full) then
            Ok full
        else
            try
                match Directory.ResolveLinkTarget(full, true) with
                | null -> Ok full
                | info -> Ok info.FullName
            with _ ->
                Error outsideError

    let private finalFile (path: string) : Result<string, string> =
        try
            match File.ResolveLinkTarget(path, true) with
            | null -> Ok (Path.GetFullPath path)
            | info -> Ok info.FullName
        with _ ->
            Error outsideError

    let private admitPath (dataDir: string) (path: string) =
        match finalDirectory path with
        | Error detail -> Error detail
        | Ok landed ->
            if isUnder dataDir landed then
                Ok (Path.GetFullPath path)
            else
                Error outsideError

    let private lockName (gitDir: string) (path: string) =
        Path.GetRelativePath(gitDir, path).Replace('\\', '/')

    let private enumerateLocks (gitDir: string) =
        try
            Directory.EnumerateFiles(
                gitDir,
                "*.lock",
                SearchOption.AllDirectories)
            |> Seq.toList
            |> Ok
        with _ ->
            Error outsideError

    let private toLockFile
        (gitDir: string)
        (gitFinal: string)
        (path: string)
        : Result<LockFile, string> =
        match finalFile path with
        | Error detail -> Error detail
        | Ok landed when isUnder gitFinal landed ->
            Ok { name = lockName gitDir path; path = path }
        | Ok _ -> Error outsideError

    let private sortLocks (locks: LockFile list) =
        locks
        |> List.sortWith (fun left right ->
            String.Compare(
                left.name,
                right.name,
                StringComparison.Ordinal))

    let private collectLocks (gitDir: string) (gitFinal: string) =
        match enumerateLocks gitDir with
        | Error detail -> Error detail
        | Ok paths ->
            let rec take acc rest =
                match rest with
                | [] -> Ok (sortLocks (List.rev acc))
                | path :: tail ->
                    match toLockFile gitDir gitFinal path with
                    | Error detail -> Error detail
                    | Ok lockFile -> take (lockFile :: acc) tail
            take [] paths

    let private gitContents (repoDir: string) =
        let gitDir = Path.Combine(repoDir, ".git")
        let missing =
            not (Directory.Exists gitDir) && not (isReparsePoint gitDir)
        if missing then
            Ok None
        else
            match finalDirectory gitDir with
            | Error detail -> Error detail
            | Ok landed when not (isUnder repoDir landed) ->
                Error outsideError
            | Ok gitFinal ->
                match collectLocks gitDir gitFinal with
                | Error detail -> Error detail
                | Ok locks -> Ok (Some (gitFinal, locks))

    let private repoDirOf (ctx: AdminToolContext) =
        if ctx.nodeId = Graph.rootId then
            match
                DocumentPersistPath.repositoryRoot
                    ctx.dataDir
                    ctx.graph
                    ctx.nodeId
            with
            | None -> Error outsideError
            | Some path -> admitPath ctx.dataDir path
        else
            match
                DocumentPartition.artifactDirectoryRelative
                    ctx.graph
                    ctx.nodeId
            with
            | None -> Error outsideError
            | Some relative ->
                match
                    DocumentPersistPath.resolveUnderDataDir
                        ctx.dataDir
                        relative
                with
                | Error _ -> Error outsideError
                | Ok path -> admitPath ctx.dataDir path

    let private resolve (ctx: AdminToolContext) : Result<RepoTree, string> =
        match Map.tryFind ctx.nodeId ctx.graph.nodes with
        | Some node when node.kind = Special Workspace ->
            match repoDirOf ctx with
            | Error detail -> Error detail
            | Ok repoDir ->
                match gitContents repoDir with
                | Error detail -> Error detail
                | Ok None ->
                    Ok
                        { repoDir = repoDir
                          gitFinal = None
                          locks = [] }
                | Ok (Some (gitFinal, locks)) ->
                    Ok
                        { repoDir = repoDir
                          gitFinal = Some gitFinal
                          locks = locks }
        | _ -> Error workspaceError

    let workspaceTreeScope : AdminToolScope =
        { admitNode = fun ctx -> resolve ctx |> Result.map ignore }

    let private readText (path: string) =
        try
            Some (File.ReadAllText(path).Trim())
        with _ ->
            None

    let private processCwd (procDir: string) =
        try
            match Directory.ResolveLinkTarget(Path.Combine(procDir, "cwd"), true) with
            | null -> None
            | info -> Some info.FullName
        with _ ->
            None

    let private cwdMatches (repoDir: string) (cwd: string) =
        let gitDir = Path.Combine(repoDir, ".git")
        let sameRepo =
            String.Equals(
                trimSep (Path.GetFullPath repoDir),
                trimSep (Path.GetFullPath cwd),
                StringComparison.OrdinalIgnoreCase)
        sameRepo || isUnder gitDir cwd

    let private gitProcess (procDir: string) (repoDir: string) =
        let name = Path.GetFileName procDir
        let pid = name |> Seq.forall Char.IsDigit && name <> ""
        pid
        && readText (Path.Combine(procDir, "comm")) = Some "git"
        && match processCwd procDir with
           | None -> false
           | Some cwd -> cwdMatches repoDir cwd

    let osGitProcessLive (repoDir: string) =
        if not (Directory.Exists "/proc") then
            false
        else
            try
                Directory.EnumerateDirectories("/proc")
                |> Seq.exists (fun procDir -> gitProcess procDir repoDir)
            with _ ->
                false

    let private noRepo () =
        { ok = true; detail = "Git repository: none." }

    let private liveSentence () =
        { ok = true
          detail = "Git process is live. Lock left in place." }

    let private lockPhrase (locks: LockFile list) =
        match locks with
        | [] -> "none"
        | _ ->
            locks
            |> List.map (fun lockFile -> lockFile.name)
            |> String.concat ", "

    let private statusDetail (locks: LockFile list) (live: bool) =
        let proc = if live then "live" else "none"
        "Git lock: " + lockPhrase locks + ". Git process: " + proc + "."

    let private isLive (repoDir: string) =
        GitRun.callInFlight repoDir || osGitProcessLive repoDir

    let private stays (gitFinal: string) (lockFile: LockFile) =
        match finalFile lockFile.path with
        | Ok landed -> isUnder gitFinal landed
        | Error _ -> false

    let private deleteLocks
        (dataDir: string)
        (gitFinal: string)
        (locks: LockFile list)
        =
        if locks |> List.forall (stays gitFinal) then
            locks
            |> List.iter (fun lockFile ->
                File.Delete lockFile.path
                ErrorLog.append
                    dataDir
                    "GIT-LOCK"
                    ("cleared stale lock " + lockFile.name))
            true
        else
            false

    let private clearIdle
        (dataDir: string)
        (gitFinal: string)
        (locks: LockFile list)
        =
        match locks with
        | [] -> { ok = true; detail = "Git lock: none." }
        | _ when deleteLocks dataDir gitFinal locks ->
            { ok = true
              detail = "Cleared stale git lock: " + lockPhrase locks + "." }
        | _ -> { ok = false; detail = outsideError }

    let private runGitStatus (ctx: AdminToolContext) =
        match resolve ctx with
        | Error detail -> { ok = false; detail = detail }
        | Ok tree ->
            match tree.gitFinal with
            | None -> noRepo ()
            | Some _ ->
                { ok = true
                  detail = statusDetail tree.locks (isLive tree.repoDir) }

    let private runClearGitLock (ctx: AdminToolContext) =
        match resolve ctx with
        | Error detail -> { ok = false; detail = detail }
        | Ok tree ->
            match tree.gitFinal with
            | None -> noRepo ()
            | Some gitFinal ->
                if osGitProcessLive tree.repoDir then
                    liveSentence ()
                else
                    GitRun.withCallGate (fun () ->
                        if GitRun.callInFlight tree.repoDir then
                            liveSentence ()
                        else
                            clearIdle ctx.dataDir gitFinal tree.locks)

    let gitStatusTool : AdminTool =
        { name = "Git status"
          description =
            "Names each git lock file and whether a git process is live."
          scope = workspaceTreeScope
          runTool = runGitStatus }

    let clearGitLockTool : AdminTool =
        { name = "Clear git lock"
          description =
            "Removes git lock files when no git process is live."
          scope = workspaceTreeScope
          runTool = runClearGitLock }
