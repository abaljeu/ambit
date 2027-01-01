namespace Gambol.Server

open System
open System.Globalization
open System.IO
open System.Threading.Tasks

[<RequireQualifiedAccess>]
module DailyGitSave =

    [<Literal>]
    let commitMessage = "gambol: daily autosave"

    [<Literal>]
    let stampFileName = "gambol.git-save-day"

    let stampPath (dataDir: string) =
        Path.Combine(Bookkeeping.systemDir dataDir, stampFileName)

    let formatUtcDay (utc: DateTime) =
        utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)

    let shouldRunToday (stampText: string option) (utcDay: string) =
        match stampText with
        | Some text when text.Trim() = utcDay -> false
        | _ -> true

    let repoRoots
        (dataDirIsRepo: bool)
        (dataDir: string)
        (childRepos: string list)
        : string list =
        let head = if dataDirIsRepo then [ dataDir ] else []
        head @ childRepos

    let tryReadStamp (dataDir: string) : string option =
        let path = stampPath dataDir
        try
            if File.Exists path then Some(File.ReadAllText path) else None
        with _ ->
            None

    let writeStamp (dataDir: string) (utcDay: string) : Result<unit, string> =
        let path = stampPath dataDir
        try
            Directory.CreateDirectory(Bookkeeping.systemDir dataDir) |> ignore
            let tmpPath = path + ".tmp"
            File.WriteAllText(tmpPath, utcDay)
            File.Move(tmpPath, path, true)
            Ok ()
        with ex ->
            Error ex.Message

    let private listImmediateDirs (dataDir: string) : Result<string list, string> =
        try
            Directory.GetDirectories dataDir |> Array.toList |> Ok
        with ex ->
            Error ex.Message

    let discoverRepoRoots (dataDir: string) : Result<string list, string> =
        match listImmediateDirs dataDir with
        | Error err -> Error err
        | Ok children ->
            let childRepos = children |> List.filter WorkspaceGit.isRepo
            Ok(repoRoots (GitSave.isRepo dataDir) dataDir childRepos)

    let private isDataDirRoot (dataDir: string) (root: string) =
        let dataFull = Path.GetFullPath dataDir
        let rootFull = Path.GetFullPath root
        String.Equals(dataFull, rootFull, StringComparison.Ordinal)

    let private commitRoot (dataDir: string) (root: string) =
        if isDataDirRoot dataDir root then
            GitSave.commitAll root commitMessage
        else
            WorkspaceGit.commitAll root commitMessage None

    let internal walkWithPace
        (afterSlice: unit -> unit)
        (dataDir: string)
        : Result<unit, string> =
        match discoverRepoRoots dataDir with
        | Error err -> Error err
        | Ok roots ->
            let rec go remaining =
                match remaining with
                | [] -> Ok ()
                | root :: rest ->
                    match commitRoot dataDir root with
                    | Error err -> Error err
                    | Ok _ ->
                        afterSlice ()
                        go rest
            go roots

    let walk (dataDir: string) : Result<unit, string> =
        walkWithPace ServerRunRegistry.afterSlice dataDir

    let internal tryRunWithPace
        (afterSlice: unit -> unit)
        (dataDir: string)
        (utcNow: DateTime)
        : Result<bool, string> =
        let day = formatUtcDay utcNow
        if not (shouldRunToday (tryReadStamp dataDir) day) then
            Ok false
        else
            match walkWithPace afterSlice dataDir with
            | Error err -> Error err
            | Ok () ->
                match writeStamp dataDir day with
                | Error err -> Error err
                | Ok () -> Ok true

    let tryRun (dataDir: string) (utcNow: DateTime) : Result<bool, string> =
        tryRunWithPace ServerRunRegistry.afterSlice dataDir utcNow

    /// Background git only. Does not wait on or call DbAgent / FileAgent.
    let start (dataDir: string) (utcNow: DateTime) : Task =
        task {
            match tryRun dataDir utcNow with
            | Ok _ -> ()
            | Error err -> eprintfn "[DailyGitSave] %s" err
        }

    let register (this: AmbitApp) =
        this.Lifetime.ApplicationStarted.Register(fun () ->
            Task.Run(fun () -> start this.DataDir DateTime.UtcNow)
            |> ignore)
        |> ignore
