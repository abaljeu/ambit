namespace Gambol.Server

open System
open System.IO
open Microsoft.AspNetCore.Http
open Gambol.Shared

/// Workspace path resolution and the included-entry walk.
[<RequireQualifiedAccess>]
module WorkspaceDavPath =

    /// Label, relative path, and the byte write. The lock lives in the caller.
    type WorkspaceFileLand =
        string
            -> string
            -> (unit -> Result<unit, string>)
            -> Result<unit, string>

    type internal Depth =
        | Depth0
        | Depth1
        | DepthInfinity

    type internal Resolved =
        { label: string
          relative: string
          workspaceRoot: string
          fullPath: string }

    type internal Entry =
        { relative: string
          fullPath: string
          isCollection: bool
          mtimeUtc: DateTime
          length: int64 }

    type private ListedNode =
        { relative: string
          fullPath: string
          isCollection: bool }

    type private IncludedWalk =
        { workspaceRoot: string
          included: Set<string>
          depth: Depth }

    let internal touchesGit (relative: string) =
        relative.Split([| '/' |], StringSplitOptions.RemoveEmptyEntries)
        |> Array.exists (fun s ->
            String.Equals(s, ".git", StringComparison.OrdinalIgnoreCase))

    let private isUnderRoot (root: string) (candidate: string) =
        let r =
            Path.GetFullPath(root)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar)
        let c = Path.GetFullPath(candidate)
        c = r
        || c.StartsWith(
            r + string Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase)

    let internal parseLabel (label: string) : Result<string, string> =
        match Filename.create label with
        | Filename.Ok name -> Ok name
        | _ -> Error "invalid_label"

    let internal resolve
        (dataDir: string)
        (labelRaw: string)
        (pathTail: string)
        : Result<Resolved, string> =
        match parseLabel labelRaw with
        | Error e -> Error e
        | Ok label ->
            match WorkspaceSyncScope.normalizeRelative pathTail with
            | Error e -> Error e
            | Ok relative when touchesGit relative -> Error "invalid_path"
            | Ok relative ->
                try
                    let root =
                        Path.GetFullPath(Path.Combine(dataDir, label))
                    let full =
                        if relative = "" then root
                        else
                            let parts =
                                relative.Split(
                                    [| '/' |],
                                    StringSplitOptions.RemoveEmptyEntries)
                            Path.GetFullPath(
                                Path.Combine(Array.append [| root |] parts))
                    if not (isUnderRoot root full) then Error "invalid_path"
                    else
                        Ok
                            { label = label
                              relative = relative
                              workspaceRoot = root
                              fullPath = full }
                with ex ->
                    Error ex.Message

    let tryValidatePath
        (dataDir: string)
        (labelRaw: string)
        (pathTail: string)
        : Result<unit, string> =
        resolve dataDir labelRaw pathTail |> Result.map ignore

    let internal parseDepth (req: HttpRequest) =
        match req.Headers.TryGetValue("Depth") with
        | true, values ->
            match string values.[0] with
            | "0" -> Depth0
            | s when
                s.Equals("infinity", StringComparison.OrdinalIgnoreCase)
                ->
                DepthInfinity
            | _ -> Depth1
        | _ -> Depth1

    let internal tryEntryInfo (fullPath: string) =
        try
            if Directory.Exists fullPath then
                let di = DirectoryInfo(fullPath)
                Some(true, di.LastWriteTimeUtc, 0L)
            elif File.Exists fullPath then
                let fi = FileInfo(fullPath)
                Some(false, fi.LastWriteTimeUtc, fi.Length)
            else
                None
        with _ ->
            None

    let private childRelative (parentRel: string) (name: string) =
        if parentRel = "" then name else parentRel + "/" + name

    let private listedNode relative fullPath isCollection : ListedNode =
        { relative = relative
          fullPath = fullPath
          isCollection = isCollection }

    let private readDirChildren (parentRel: string) (parentFull: string) =
        let dirs =
            Directory.GetDirectories parentFull
            |> Array.toList
            |> List.choose (fun path ->
                let name = Path.GetFileName path
                if
                    String.Equals(
                        name,
                        ".git",
                        StringComparison.OrdinalIgnoreCase)
                then
                    None
                else
                    Some(listedNode (childRelative parentRel name) path true))
        let files =
            Directory.GetFiles parentFull
            |> Array.toList
            |> List.map (fun path ->
                listedNode
                    (childRelative parentRel (Path.GetFileName path))
                    path
                    false)
        dirs, files

    let private keepUncertainDirs
        (workspaceRoot: string)
        (uncertainDirs: ListedNode list)
        : Result<ListedNode list, string> =
        match uncertainDirs with
        | [] -> Ok []
        | _ ->
            let paths =
                uncertainDirs |> List.map (fun node -> node.relative)

            match GitCheckIgnore.classify workspaceRoot paths with
            | Error e -> Error e
            | Ok rows ->
                let ignored =
                    rows
                    |> List.choose (fun (path, ign) ->
                        if ign then Some path else None)
                    |> Set.ofList
                uncertainDirs
                |> List.filter (fun node ->
                    not (Set.contains node.relative ignored))
                |> Ok

    /// Immediate children: files from `listIncluded`; dirs kept if they have
    /// included descendants, else one batched classify for empty/uncertain dirs.
    let private listChildren
        (workspaceRoot: string)
        (included: Set<string>)
        (parent: ListedNode)
        : Result<ListedNode list, string> =
        try
            let dirs, files =
                readDirChildren parent.relative parent.fullPath
            let keptFiles =
                files
                |> List.filter (fun node ->
                    not (touchesGit node.relative)
                    && GitCheckIgnore.isIncludedIn
                        included
                        node.relative
                        false)
            let keptDirs, uncertainDirs =
                dirs
                |> List.filter (fun node -> not (touchesGit node.relative))
                |> List.partition (fun node ->
                    GitCheckIgnore.isIncludedIn included node.relative true)

            match keepUncertainDirs workspaceRoot uncertainDirs with
            | Error e -> Error e
            | Ok keptUncertain ->
                Ok(keptDirs @ keptUncertain @ keptFiles)
        with ex ->
            Error ex.Message

    let private toEntry (node: ListedNode) (mtime, len) : Entry =
        { relative = node.relative
          fullPath = node.fullPath
          isCollection = node.isCollection
          mtimeUtc = mtime
          length = len }

    /// `newestFirst` is the walk so far, last entry at the head.
    let private pacedEntries
        (newestFirst: Entry list)
        (here: Entry)
        (deeper: Entry list)
        =
        ServerRunRegistry.afterSlice ()
        deeper
        |> List.fold (fun acc entry -> entry :: acc) (here :: newestFirst)
        |> Ok

    let private forwardEntries (built: Result<Entry list, string>) =
        match built with
        | Error e -> Error e
        | Ok newestFirst -> Ok(List.rev newestFirst)

    let rec private walkIncluded
        (walk: IncludedWalk)
        (node: ListedNode)
        : Result<Entry list, string> =
        match walk.depth, node.isCollection with
        | Depth0, _
        | _, false -> Ok []
        | Depth1, true
        | DepthInfinity, true ->
            match
                listChildren walk.workspaceRoot walk.included node
            with
            | Error e -> Error e
            | Ok children ->
                children
                |> List.fold
                    (fun acc child ->
                        match acc with
                        | Error e -> Error e
                        | Ok newestFirst ->
                            appendIncluded walk newestFirst child)
                    (Ok [])
                |> forwardEntries

    and private appendIncluded
        (walk: IncludedWalk)
        (newestFirst: Entry list)
        (child: ListedNode)
        =
        match tryEntryInfo child.fullPath with
        | None -> Ok newestFirst
        | Some(_, mtime, len) ->
            let here = toEntry child (mtime, len)
            match walk.depth with
            | DepthInfinity when child.isCollection ->
                match
                    walkIncluded
                        { walk with depth = DepthInfinity }
                        child
                with
                | Error e -> Error e
                | Ok deeper -> pacedEntries newestFirst here deeper
            | _ -> pacedEntries newestFirst here []

    let internal collectEntries
        (resolved: Resolved)
        (depth: Depth)
        : Result<Entry list, string> =
        match tryEntryInfo resolved.fullPath with
        | None -> Error "not_found"
        | Some(isColl, mtime, len) ->
            let node =
                listedNode resolved.relative resolved.fullPath isColl
            let self = toEntry node (mtime, len)

            match depth, isColl with
            | Depth0, _
            | _, false -> Ok [ self ]
            | Depth1, true
            | DepthInfinity, true ->
                match
                    GitCheckIgnore.listIncluded
                        resolved.workspaceRoot
                        resolved.relative
                with
                | Error e -> Error e
                | Ok files ->
                    let walk = {
                        workspaceRoot = resolved.workspaceRoot
                        included = Set.ofList files
                        depth = depth
                    }
                    match walkIncluded walk node with
                    | Error e -> Error e
                    | Ok kids -> Ok(self :: kids)
