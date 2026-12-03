namespace Gambol.Server

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json
open System.Threading.Tasks
open Microsoft.AspNetCore.Http
open Gambol.Shared

/// WebDAV Class 1: `/ambit/dav/{label}/…` → `DataDir/{label}/…`.
[<RequireQualifiedAccess>]
module WorkspaceWebDav =

    /// Label, relative path, and the byte write. The lock lives in the caller.
    type WorkspaceFileLand =
        string
            -> string
            -> (unit -> Result<unit, string>)
            -> Result<unit, string>

    type private DavCall = {
        land: WorkspaceFileLand
        isAuthenticated: HttpRequest -> bool
        dataDir: string
    }

    type private Depth =
        | Depth0
        | Depth1
        | DepthInfinity

    type private Resolved =
        { label: string
          relative: string
          workspaceRoot: string
          fullPath: string }

    type private Entry =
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

    let private xmlEscape (s: string) =
        s.Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")

    let private touchesGit (relative: string) =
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

    let private parseLabel (label: string) : Result<string, string> =
        match Filename.create label with
        | Filename.Ok name -> Ok name
        | _ -> Error "invalid_label"

    let private resolve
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

    let private parseDepth (req: HttpRequest) =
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

    let private hrefOf (label: string) (relative: string) (isColl: bool) =
        let baseHref = "/ambit/dav/" + Uri.EscapeDataString(label)
        let path =
            if relative = "" then baseHref + "/"
            else
                relative.Split('/')
                |> Array.map Uri.EscapeDataString
                |> fun parts -> baseHref + "/" + String.Join("/", parts)
        if isColl && not (path.EndsWith("/", StringComparison.Ordinal)) then
            path + "/"
        else
            path

    let private httpDate (utc: DateTime) =
        utc.ToUniversalTime().ToString("R")

    let private isOmitted
        (workspaceRoot: string)
        (relative: string)
        : Result<bool, string> =
        if relative = "" then Ok false
        elif touchesGit relative then Ok true
        else GitCheckIgnore.isEffectivelyIgnored workspaceRoot relative

    let private tryEntryInfo (fullPath: string) =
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

    let private collectEntries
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

    let private responseXml (label: string) (e: Entry) =
        let href = xmlEscape (hrefOf label e.relative e.isCollection)
        let rt =
            if e.isCollection then
                "<D:resourcetype><D:collection/></D:resourcetype>"
            else
                "<D:resourcetype/>"
        String.Concat(
            "<D:response><D:href>",
            href,
            "</D:href><D:propstat><D:prop>",
            rt,
            "<D:getlastmodified>",
            httpDate e.mtimeUtc,
            "</D:getlastmodified><D:getcontentlength>",
            string e.length,
            "</D:getcontentlength></D:prop>",
            "<D:status>HTTP/1.1 200 OK</D:status>",
            "</D:propstat></D:response>")

    let private multistatusXml (label: string) (entries: Entry list) =
        String.Concat(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>",
            "<D:multistatus xmlns:D=\"DAV:\">",
            String.Concat(entries |> List.map (responseXml label)),
            "</D:multistatus>")

    let private ensureParents (fullPath: string) =
        try
            let parent = Path.GetDirectoryName fullPath
            if not (String.IsNullOrEmpty parent) then
                Directory.CreateDirectory parent |> ignore
            Ok ()
        with ex ->
            Error ex.Message

    let private rejectIfIgnored (resolved: Resolved) =
        match isOmitted resolved.workspaceRoot resolved.relative with
        | Error e -> Error e
        | Ok true -> Error "ignored"
        | Ok false -> Ok ()

    let private handlePropfind (resolved: Resolved) (req: HttpRequest) =
        match collectEntries resolved (parseDepth req) with
        | Error "not_found" -> Results.NotFound()
        | Error e -> Results.Problem(detail = e, statusCode = 500)
        | Ok entries ->
            Results.Content(
                multistatusXml resolved.label entries,
                "application/xml; charset=utf-8",
                statusCode = 207)

    let private handleGet (resolved: Resolved) =
        match rejectIfIgnored resolved with
        | Error "ignored" -> Results.NotFound()
        | Error e -> Results.Problem(detail = e, statusCode = 500)
        | Ok () ->
            match tryEntryInfo resolved.fullPath with
            | None -> Results.NotFound()
            | Some(true, _, _) -> Results.BadRequest("is a collection")
            | Some(false, _, _) ->
                match WorkspaceFileMedia.openFileResult resolved.fullPath with
                | Error e -> Results.Problem(detail = e, statusCode = 500)
                | Ok result -> result

    let private trySourceMtime (req: HttpRequest) =
        match req.Headers.TryGetValue(WorkspaceDavClient.SourceMtimeHeaderName) with
        | true, values ->
            values
            |> Seq.tryHead
            |> Option.bind (fun text ->
                match DateTimeOffset.TryParse text with
                | true, dto -> Some dto.UtcDateTime
                | _ -> None)
        | _ -> None

    let private readAllBytes (req: HttpRequest) = task {
        use buffer = new MemoryStream()
        do! req.Body.CopyToAsync(buffer)
        return buffer.ToArray()
    }

    let private writeLandedFile fullPath (bytes: byte[]) mtime =
        match ensureParents fullPath with
        | Error err -> Error err
        | Ok () ->
            try
                File.WriteAllBytes(fullPath, bytes)
                match mtime with
                | Some utc ->
                    try
                        File.SetLastWriteTimeUtc(fullPath, utc)
                    with _ ->
                        ()
                | None -> ()
                Ok ()
            with ex ->
                Error ex.Message

    let private handlePut
        (land: WorkspaceFileLand)
        (resolved: Resolved)
        (req: HttpRequest)
        =
        task {
            match rejectIfIgnored resolved with
            | Error "ignored" ->
                return
                    Results.Json(
                        {| error = "ignored by .gitignore" |},
                        statusCode = 403)
            | Error e ->
                return Results.Problem(detail = e, statusCode = 500)
            | Ok () when Directory.Exists resolved.fullPath ->
                return Results.Conflict("is a collection")
            | Ok () ->
                let! bytes = readAllBytes req
                let existed = File.Exists resolved.fullPath
                let written =
                    land resolved.label resolved.relative (fun () ->
                        writeLandedFile
                            resolved.fullPath
                            bytes
                            (trySourceMtime req))
                match written with
                | Error msg ->
                    return Results.Problem(detail = msg, statusCode = 500)
                | Ok () ->
                    let href =
                        hrefOf resolved.label resolved.relative false
                    return
                        if existed then Results.NoContent()
                        else Results.Created(href, null)
        }

    let private handleMkcol (resolved: Resolved) =
        match rejectIfIgnored resolved with
        | Error "ignored" ->
            Results.Json(
                {| error = "ignored by .gitignore" |},
                statusCode = 403)
        | Error e -> Results.Problem(detail = e, statusCode = 500)
        | Ok () when
            File.Exists resolved.fullPath
            || Directory.Exists resolved.fullPath
            ->
            Results.StatusCode(405)
        | Ok () ->
            try
                Directory.CreateDirectory resolved.workspaceRoot |> ignore
                let parent = Path.GetDirectoryName resolved.fullPath
                if
                    not (String.IsNullOrEmpty parent)
                    && not (Directory.Exists parent)
                then
                    Results.Conflict("parent missing")
                else
                    Directory.CreateDirectory resolved.fullPath |> ignore
                    Results.Created(
                        hrefOf resolved.label resolved.relative true,
                        null)
            with ex ->
                Results.Problem(detail = ex.Message, statusCode = 500)

    let private handlePrepare
        (dataDir: string)
        (labelRaw: string)
        (clientHint: string option)
        =
        match parseLabel labelRaw with
        | Error e -> Results.BadRequest(e)
        | Ok label ->
            let root = Path.GetFullPath(Path.Combine(dataDir, label))
            match WorkspaceGit.ensureInit root with
            | Error e -> Results.Problem(detail = e, statusCode = 500)
            | Ok () ->
                match
                    WorkspaceGit.jitCommitBeforeWorkspacePush
                        root
                        clientHint
                with
                | Error e -> Results.Problem(detail = e, statusCode = 500)
                | Ok () -> Results.Json {| result = "ok" |}

    let private handleFinish
        (dataDir: string)
        (labelRaw: string)
        (clientHint: string option)
        =
        match parseLabel labelRaw with
        | Error e -> Results.BadRequest(e)
        | Ok label ->
            let root = Path.GetFullPath(Path.Combine(dataDir, label))
            match WorkspaceGit.ensureInit root with
            | Error e -> Results.Problem(detail = e, statusCode = 500)
            | Ok () ->
                match
                    WorkspaceGit.commitAll
                        root
                        "gambol: webdav push"
                        clientHint
                with
                | Error e -> Results.Problem(detail = e, statusCode = 500)
                | Ok msg ->
                    let head =
                        match WorkspaceGit.tryHead root with
                        | Ok h -> h
                        | Error _ -> None
                    Results.Json {| result = msg; head = head |}

    let private dispatch
        (call: DavCall)
        (ctx: HttpContext)
        (label: string)
        (pathTail: string)
        : Task<IResult> =
        task {
            if not (String.IsNullOrEmpty pathTail) then
                HttpResponseLog.noteTargetRelative ctx pathTail
            if not (call.isAuthenticated ctx.Request) then
                return Results.Unauthorized()
            else
                match resolve call.dataDir label pathTail with
                | Error e -> return Results.BadRequest(e)
                | Ok resolved ->
                    match ctx.Request.Method.ToUpperInvariant() with
                    | "PROPFIND" ->
                        return handlePropfind resolved ctx.Request
                    | "GET" -> return handleGet resolved
                    | "PUT" ->
                        return! handlePut call.land resolved ctx.Request
                    | "MKCOL" -> return handleMkcol resolved
                    | _ -> return Results.StatusCode(405)
        }

    let private dispatchOpaque
        (call: DavCall)
        (ctx: HttpContext)
        (token: string)
        : Task<IResult> =
        task {
            match WorkspaceDavClient.decodeResourceToken token with
            | Error e -> return Results.BadRequest(e)
            | Ok(label, relative) ->
                return! dispatch call ctx label relative
        }

    let private decodeGrantRequest (req: HttpRequest) = task {
        try
            use! json = JsonDocument.ParseAsync(req.Body)
            let root = json.RootElement
            return
                Ok(
                    root.GetProperty("resource").GetString(),
                    root.GetProperty("size").GetInt64(),
                    root.GetProperty("sha256").GetString(),
                    root.GetProperty("sourceMtimeTicks").GetInt64())
        with _ ->
            return Error "invalid_upload_grant_request"
    }

    let private resourceToken (resource: string) =
        if String.IsNullOrEmpty resource then
            Error "invalid_resource_token"
        else
            WorkspaceDavClient.decodeResourceToken resource

    let private grantRejection (size: int64) (sha256: string) (ticks: int64) =
        if size < 0L || size > WorkspaceSyncLimits.maxFileBytes then
            Some(
                Results.Json(
                    {| error = "upload_body_too_large" |},
                    statusCode = 413))
        elif
            String.IsNullOrEmpty sha256
            || sha256.Length <> 64
            || not (sha256 |> Seq.forall Uri.IsHexDigit)
        then
            Some(Results.BadRequest("invalid_upload_digest"))
        elif ticks <> 0L && ticks > DateTime.MaxValue.Ticks then
            Some(Results.BadRequest("invalid_upload_mtime"))
        else
            None

    let private issuedCapability
        (secret: string)
        (req: HttpRequest)
        (claim: UploadCapability.Claim)
        =
        let capability = UploadCapability.issue secret claim
        let uploadUrl =
            string req.Scheme
            + "://"
            + string req.Host
            + "/ambit/direct-upload"
        Results.Json {| uploadUrl = uploadUrl; capability = capability |}

    let private grantResult
        dataDir
        user
        secret
        (req: HttpRequest)
        (decoded: Result<string * int64 * string * int64, string>)
        : IResult =
        match decoded with
        | Error e -> Results.BadRequest(e)
        | Ok(resource, size, sha256, ticks) ->
            match resourceToken resource with
            | Error e -> Results.BadRequest(e)
            | Ok(label, relative) ->
                match resolve dataDir label relative with
                | Error e -> Results.BadRequest(e)
                | Ok _ ->
                    match grantRejection size sha256 ticks with
                    | Some rejected -> rejected
                    | None ->
                        issuedCapability
                            secret
                            req
                            { user = user
                              label = label
                              relative = relative
                              size = size
                              sha256 = sha256.ToLowerInvariant()
                              sourceMtimeTicks = ticks
                              expiresUnix =
                                DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeSeconds()
                              nonce = Guid.NewGuid() }

    let private issueGrant dataDir user secret (req: HttpRequest) = task {
        let! decoded = decodeGrantRequest req
        return grantResult dataDir user secret req decoded
    }

    let private directCapability (secret: string) user (req: HttpRequest) =
        match req.Headers.TryGetValue("Authorization") with
        | true, values when (string values.[0]).StartsWith("GambolUpload ") ->
            let token = (string values.[0]).Substring("GambolUpload ".Length)
            UploadCapability.validate secret user DateTimeOffset.UtcNow token
        | _ -> Error "invalid_upload_capability"

    let private directUpload (call: DavCall) user secret (ctx: HttpContext) = task {
        match directCapability secret user ctx.Request with
        | Error e -> return Results.Json({| error = e |}, statusCode = 401)
        | Ok claim when
            not ctx.Request.ContentLength.HasValue
            || ctx.Request.ContentLength.Value <> claim.size
            ->
            HttpResponseLog.noteTargetRelative ctx claim.relative
            return Results.BadRequest("upload_size_mismatch")
        | Ok claim ->
            HttpResponseLog.noteTargetRelative ctx claim.relative
            use body = new MemoryStream()
            do! ctx.Request.Body.CopyToAsync(body)
            let bytes = body.ToArray()
            let digest = SHA256.HashData bytes |> Convert.ToHexString
            if not (digest.Equals(claim.sha256, StringComparison.OrdinalIgnoreCase)) then
                return Results.BadRequest("upload_digest_mismatch")
            else
                ctx.Request.Body <- new MemoryStream(bytes)
                ctx.Request.Method <- HttpMethods.Put
                if claim.sourceMtimeTicks > 0L then
                    let mtime = DateTime(claim.sourceMtimeTicks, DateTimeKind.Utc)
                    ctx.Request.Headers[WorkspaceDavClient.SourceMtimeHeaderName] <-
                        mtime.ToString("O")
                return!
                    dispatch
                        { call with isAuthenticated = fun _ -> true }
                        ctx
                        claim.label
                        claim.relative
    }

    type private DavHost = {
        app: AmbitApp
        call: DavCall
        user: string
        secret: string
        methods: string[]
        clientHint: HttpRequest -> string option
    }

    let private mapUploadRoutes (host: DavHost) =
        host.app.MapPost(
            "/ambit/upload-capability",
            Func<HttpRequest, Task<IResult>>(fun req ->
                if host.call.isAuthenticated req then
                    issueGrant host.call.dataDir host.user host.secret req
                else
                    Task.FromResult<IResult>(Results.Unauthorized()))
        )
        |> ignore
        host.app.MapPost(
            "/ambit/direct-upload",
            Func<HttpContext, Task<IResult>>(fun ctx ->
                directUpload host.call host.user host.secret ctx)
        )
        |> ignore

    let private mapCommitRoutes (host: DavHost) =
        host.app.MapPost(
            "/ambit/dav/{label}/_prepare-push",
            Func<HttpRequest, string, Task<IResult>>(fun req label ->
                task {
                    if not (host.call.isAuthenticated req) then
                        return Results.Unauthorized()
                    else
                        return
                            handlePrepare
                                host.call.dataDir
                                label
                                (host.clientHint req)
                })
        )
        |> ignore
        host.app.MapPost(
            "/ambit/dav/{label}/_finish-commit",
            Func<HttpRequest, string, Task<IResult>>(fun req label ->
                task {
                    if not (host.call.isAuthenticated req) then
                        return Results.Unauthorized()
                    else
                        return
                            handleFinish
                                host.call.dataDir
                                label
                                (host.clientHint req)
                })
        )
        |> ignore

    let private mapMethodRoutes (host: DavHost) =
        host.app.MapMethods(
            "/ambit/dav-resource/{token}",
            [| "PROPFIND"; "GET"; "MKCOL" |],
            Func<HttpContext, string, Task<IResult>>(fun ctx token ->
                dispatchOpaque host.call ctx token)
        )
        |> ignore
        host.app.MapMethods(
            "/ambit/dav/{label}/{*path}",
            host.methods,
            Func<HttpContext, string, string, Task<IResult>>(
                fun ctx label path ->
                    dispatch host.call ctx label path)
        )
        |> ignore
        host.app.MapMethods(
            "/ambit/dav/{label}",
            host.methods,
            Func<HttpContext, string, Task<IResult>>(fun ctx label ->
                dispatch host.call ctx label "")
        )
        |> ignore

    let registerRoutes (this: AmbitApp) (landFile: WorkspaceFileLand) =
        let host = {
            app = this
            call = {
                land = landFile
                isAuthenticated = this.Auth.IsAuthenticated
                dataDir = this.DataDir
            }
            user = this.Auth.ExpectedUser
            secret = this.Auth.ExpectedPass
            methods = [| "PROPFIND"; "GET"; "PUT"; "MKCOL" |]
            clientHint =
                fun req ->
                    match req.Headers.TryGetValue(ClientIdentity.HeaderName) with
                    | true, values -> ClientIdentity.tryFromValues values
                    | _ -> None
        }
        mapUploadRoutes host
        mapCommitRoutes host
        mapMethodRoutes host
