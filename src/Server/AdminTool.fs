namespace Gambol.Server

open System
open Gambol.Shared

type AdminToolContext =
    { dataDir: string
      graph: Graph
      nodeId: NodeId }

type AdminToolScope =
    { admitNode: AdminToolContext -> Result<unit, string> }

type AdminTool =
    { name: string
      description: string
      scope: AdminToolScope
      runTool: AdminToolContext -> AdminReport }

[<RequireQualifiedAccess>]
module AdminTool =

    let private sameToolName (left: string) (right: string) =
        String.Equals(left, right, StringComparison.Ordinal)

    let runRegisteredTool
        (tools: AdminTool list)
        (context: AdminToolContext)
        (toolName: string)
        : AdminReport =
        match
            tools
            |> List.tryFind (fun tool -> sameToolName tool.name toolName)
        with
        | None -> { ok = false; detail = "Admin tool: none." }
        | Some tool ->
            match tool.scope.admitNode context with
            | Error detail -> { ok = false; detail = detail }
            | Ok () -> tool.runTool context

    let listToolInfo (tools: AdminTool list) : AdminToolInfo list =
        tools
        |> List.map (fun tool ->
            { name = tool.name
              description = tool.description })
