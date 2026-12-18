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

    type private DavCall = {
        landFile: WorkspaceDavPath.WorkspaceFileLand
        isAuthenticated: HttpRequest -> bool
        dataDir: string
    }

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
                match WorkspaceDavPath.resolve call.dataDir label pathTail with
                | Error e -> return Results.BadRequest(e)
                | Ok resolved ->
                    match ctx.Request.Method.ToUpperInvariant() with
                    | "PROPFIND" ->
                        return WorkspaceDavMethods.handlePropfind resolved ctx.Request
                    | "GET" -> return WorkspaceDavMethods.handleGet resolved
                    | "PUT" ->
                        return! WorkspaceDavMethods.handlePut call.landFile resolved ctx.Request
                    | "MKCOL" -> return WorkspaceDavMethods.handleMkcol resolved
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
                match WorkspaceDavPath.resolve dataDir label relative with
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
                            WorkspaceDavMethods.handlePrepare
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
                            WorkspaceDavMethods.handleFinish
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

    let registerRoutes (this: AmbitApp) (landFile: WorkspaceDavPath.WorkspaceFileLand) =
        let host = {
            app = this
            call = {
                landFile = landFile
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
