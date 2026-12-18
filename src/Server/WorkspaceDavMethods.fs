namespace Gambol.Server

open System
open System.IO
open System.Threading.Tasks
open Microsoft.AspNetCore.Http
open Gambol.Shared

/// PROPFIND, GET, PUT, MKCOL, and the push commit handlers.
[<RequireQualifiedAccess>]
module WorkspaceDavMethods =

    let private xmlEscape (s: string) =
        s.Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")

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
        elif WorkspaceDavPath.touchesGit relative then Ok true
        else GitCheckIgnore.isEffectivelyIgnored workspaceRoot relative

    let private responseXml (label: string) (e: WorkspaceDavPath.Entry) =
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

    let private multistatusXml (label: string) (entries: WorkspaceDavPath.Entry list) =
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

    let private rejectIfIgnored (resolved: WorkspaceDavPath.Resolved) =
        match isOmitted resolved.workspaceRoot resolved.relative with
        | Error e -> Error e
        | Ok true -> Error "ignored"
        | Ok false -> Ok ()

    let internal handlePropfind (resolved: WorkspaceDavPath.Resolved) (req: HttpRequest) =
        match WorkspaceDavPath.collectEntries resolved (WorkspaceDavPath.parseDepth req) with
        | Error "not_found" -> Results.NotFound()
        | Error e -> Results.Problem(detail = e, statusCode = 500)
        | Ok entries ->
            Results.Content(
                multistatusXml resolved.label entries,
                "application/xml; charset=utf-8",
                statusCode = 207)

    let internal handleGet (resolved: WorkspaceDavPath.Resolved) =
        match rejectIfIgnored resolved with
        | Error "ignored" -> Results.NotFound()
        | Error e -> Results.Problem(detail = e, statusCode = 500)
        | Ok () ->
            match WorkspaceDavPath.tryEntryInfo resolved.fullPath with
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

    let internal handlePut
        (landFile: WorkspaceDavPath.WorkspaceFileLand)
        (resolved: WorkspaceDavPath.Resolved)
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
                    landFile resolved.label resolved.relative (fun () ->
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

    let internal handleMkcol (resolved: WorkspaceDavPath.Resolved) =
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

    let internal handlePrepare
        (dataDir: string)
        (labelRaw: string)
        (clientHint: string option)
        =
        match WorkspaceDavPath.parseLabel labelRaw with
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

    let internal handleFinish
        (dataDir: string)
        (labelRaw: string)
        (clientHint: string option)
        =
        match WorkspaceDavPath.parseLabel labelRaw with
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
