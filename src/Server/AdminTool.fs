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

    let private findTool (tools: AdminTool list) (toolName: string) =
        tools
        |> List.tryFind (fun tool -> sameToolName tool.name toolName)

    let private actorResultOf (report: AdminReport) =
        if report.ok then ActorReport report.detail
        else ActorFailed report.detail

    let apply
        (tools: AdminTool list)
        (dataDir: string)
        (graph: Graph)
        (nodeId: NodeId)
        (toolName: string)
        : ActorResult =
        match findTool tools toolName with
        | None -> ActorFailed "Admin tool: none."
        | Some tool ->
            let context =
                { dataDir = dataDir
                  graph = graph
                  nodeId = nodeId }
            match tool.scope.admitNode context with
            | Error detail -> ActorFailed detail
            | Ok () -> actorResultOf (tool.runTool context)

    let actorOrder
        (tools: AdminTool list)
        (dataDir: string)
        (toolName: string)
        (nodeId: NodeId)
        : Result<ActorOrder, string> =
        match findTool tools toolName with
        | None -> Error "Admin tool: none."
        | Some _ ->
            Ok
                { actor =
                    fun run _ ->
                        async.Return (
                            apply
                                tools
                                dataDir
                                (run.getGraph ())
                                nodeId
                                toolName)
                  actorNodeId = nodeId
                  actorName = toolName }

    let listToolInfo (tools: AdminTool list) : AdminToolInfo list =
        tools
        |> List.map (fun tool ->
            { name = tool.name
              description = tool.description })
