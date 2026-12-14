namespace Gambol.Shared

open Thoth.Json.Core

type ServerCapabilities =
    { canGitSave: bool
      canFileStatus: bool }

type GitSaveResponse =
    { ok: bool
      detail: string
      error: string option }

type DesktopWorkspaceSyncResponse =
    { ok: bool
      uploaded: int
      downloaded: int
      detail: string
      error: string option
      jobId: string option
      state: string option
      skippedPaths: string list option
      uploadedPaths: string list option }

type DesktopWorkspaceDownloadJob =
    { id: string
      state: string
      detail: string
      started: string option
      finished: string option
      label: string
      pathStamps: (string * System.DateTime) list }

type DesktopPickFolderResponse =
    { cancelled: bool
      path: string option }

type AdminReport =
    { ok: bool
      detail: string }

type AdminToolInfo =
    { name: string
      description: string }

type AdminToolRequest =
    { toolName: string
      nodeId: NodeId }

[<RequireQualifiedAccess>]
module ServerCapabilities =
    let encode (capabilities: ServerCapabilities) : IEncodable =
        Encode.object
            [ "gitSave", Encode.bool capabilities.canGitSave
              "fileStatus", Encode.bool capabilities.canFileStatus ]

    let decoder: Decoder<ServerCapabilities> =
        Decode.object (fun get ->
            { canGitSave = get.Required.Field "gitSave" Decode.bool
              canFileStatus =
                get.Optional.Field "fileStatus" Decode.bool
                |> Option.defaultValue false })

[<RequireQualifiedAccess>]
module GitSaveResponse =
    let encode (response: GitSaveResponse) : IEncodable =
        let fields =
            [ "ok", Encode.bool response.ok
              "detail", Encode.string response.detail ]
        let fields =
            match response.error with
            | None -> fields
            | Some err -> fields @ [ "error", Encode.string err ]
        Encode.object fields

    let decoder: Decoder<GitSaveResponse> =
        Decode.object (fun get ->
            { ok = get.Required.Field "ok" Decode.bool
              detail = get.Optional.Field "detail" Decode.string |> Option.defaultValue ""
              error = get.Optional.Field "error" Decode.string })

[<RequireQualifiedAccess>]
module DesktopWorkspaceSyncResponse =
    let decoder: Decoder<DesktopWorkspaceSyncResponse> =
        Decode.object (fun get ->
            { ok =
                get.Optional.Field "ok" Decode.bool
                |> Option.defaultValue false
              uploaded =
                get.Optional.Field "uploaded" Decode.int
                |> Option.defaultValue 0
              downloaded =
                get.Optional.Field "downloaded" Decode.int
                |> Option.defaultValue 0
              detail =
                get.Optional.Field "detail" Decode.string
                |> Option.defaultValue ""
              error = get.Optional.Field "error" Decode.string
              jobId = get.Optional.Field "jobId" Decode.string
              state = get.Optional.Field "state" Decode.string
              skippedPaths =
                get.Optional.Field "skippedPaths" (Decode.list Decode.string)
              uploadedPaths =
                get.Optional.Field "uploadedPaths" (Decode.list Decode.string) })

[<RequireQualifiedAccess>]
module DesktopWorkspaceDownloadJob =
    let private decodePathStamp : Decoder<string * System.DateTime> =
        Decode.object (fun get ->
            get.Required.Field "relative" Decode.string,
            get.Required.Field "mtimeUtc" Decode.string)
        |> Decode.andThen (fun (relative, mtimeText) ->
            match System.DateTime.TryParse mtimeText with
            | true, dt ->
                Decode.succeed (relative, dt.ToUniversalTime())
            | _ -> Decode.fail ("invalid mtimeUtc: " + mtimeText))

    let decoder: Decoder<DesktopWorkspaceDownloadJob> =
        Decode.object (fun get ->
            { id = get.Required.Field "id" Decode.string
              state = get.Required.Field "state" Decode.string
              detail =
                get.Optional.Field "detail" Decode.string
                |> Option.defaultValue ""
              started = get.Optional.Field "started" Decode.string
              finished = get.Optional.Field "finished" Decode.string
              label =
                get.Optional.Field "label" Decode.string
                |> Option.defaultValue ""
              pathStamps =
                get.Optional.Field
                    "pathStamps"
                    (Decode.list decodePathStamp)
                |> Option.defaultValue [] })

[<RequireQualifiedAccess>]
module AdminReport =
    let encode (report: AdminReport) : IEncodable =
        Encode.object
            [ "ok", Encode.bool report.ok
              "detail", Encode.string report.detail ]

    let decoder: Decoder<AdminReport> =
        Decode.object (fun get ->
            { ok = get.Required.Field "ok" Decode.bool
              detail = get.Required.Field "detail" Decode.string })

[<RequireQualifiedAccess>]
module AdminToolInfo =
    let encode (info: AdminToolInfo) : IEncodable =
        Encode.object
            [ "name", Encode.string info.name
              "description", Encode.string info.description ]

    let encodeList (items: AdminToolInfo list) : IEncodable =
        items |> List.map encode |> Encode.list

    let decoder: Decoder<AdminToolInfo> =
        Decode.object (fun get ->
            { name = get.Required.Field "name" Decode.string
              description = get.Required.Field "description" Decode.string })

    let decodeList: Decoder<AdminToolInfo list> =
        Decode.list decoder

[<RequireQualifiedAccess>]
module AdminToolRequest =
    let private encodeNodeId (nodeId: NodeId) : IEncodable =
        Encode.guid nodeId.Value

    let private decodeNodeId: Decoder<NodeId> =
        Decode.guid |> Decode.map NodeId

    let encode (request: AdminToolRequest) : IEncodable =
        Encode.object
            [ "toolName", Encode.string request.toolName
              "nodeId", encodeNodeId request.nodeId ]

    let decoder: Decoder<AdminToolRequest> =
        Decode.object (fun get ->
            { toolName = get.Required.Field "toolName" Decode.string
              nodeId = get.Required.Field "nodeId" decodeNodeId })

[<RequireQualifiedAccess>]
module DesktopPickFolderResponse =
    let decoder: Decoder<DesktopPickFolderResponse> =
        Decode.object (fun get ->
            { cancelled =
                get.Optional.Field "cancelled" Decode.bool
                |> Option.defaultValue false
              path = get.Optional.Field "path" Decode.string })
