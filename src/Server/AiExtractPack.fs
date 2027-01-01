namespace Gambol.Server

open System
open System.Xml.Linq
open Gambol.Shared

/// Write-only XML pack of a Zoom-rooted extract for CloudAgents.
[<RequireQualifiedAccess>]
module AiExtractPack =

    [<Literal>]
    let PromptClass = "prompt"

    let private nodeName = XName.Get "node"
    let private className = XName.Get "class"

    let private withPromptClass (classes: CssClasses) =
        if CssClass.contains PromptClass classes then
            classes
        else
            CssClass.toggle PromptClass classes

    let markFocus (graph: Graph) : Graph =
        match graph.focus with
        | None -> graph
        | Some focusId ->
            match Map.tryFind focusId graph.nodes with
            | None -> graph
            | Some node ->
                let marked =
                    { node with
                        cssClasses = withPromptClass node.cssClasses }
                { graph with
                    nodes = graph.nodes |> Map.add focusId marked }

    let private classAttribute (node: Node) =
        match CssClass.toList node.cssClasses with
        | [] -> None
        | names ->
            Some (XAttribute(className, String.concat " " names))

    type internal ExtractWalk =
        { tryFindNode: NodeId -> Node option
          afterSlice: unit -> unit }

    let private graphWalk
        (afterSlice: unit -> unit)
        (graph: Graph)
        : ExtractWalk =
        { tryFindNode = fun nodeId -> Map.tryFind nodeId graph.nodes
          afterSlice = afterSlice }

    let rec private writePresent
        (walk: ExtractWalk)
        (graph: Graph)
        (path: Set<NodeId>)
        (nodeId: NodeId)
        : XElement option =
        match walk.tryFindNode nodeId with
        | None -> None
        | Some node ->
            let kids =
                if Set.contains nodeId path then
                    []
                else
                    let path' = Set.add nodeId path
                    Graph.children graph nodeId
                    |> List.choose (fun child ->
                        let written = writePresent walk graph path' child.id
                        walk.afterSlice ()
                        written)
            let parts =
                [ match classAttribute node with
                  | Some attr -> yield box attr
                  | None -> ()
                  if not (String.IsNullOrEmpty node.text) then
                      yield box node.text
                  for kid in kids do
                      yield box kid ]
            Some (XElement(nodeName, Array.ofList parts))

    let internal writeWith
        (walk: ExtractWalk)
        (graph: Graph)
        (zoomId: NodeId)
        : Result<string, string> =
        match writePresent walk graph Set.empty zoomId with
        | None -> Error "document root not found"
        | Some root -> Ok (root.ToString(SaveOptions.DisableFormatting))

    let internal writeWithPace
        (afterSlice: unit -> unit)
        (graph: Graph)
        (zoomId: NodeId)
        : Result<string, string> =
        writeWith (graphWalk afterSlice graph) graph zoomId

    let write (graph: Graph) (zoomId: NodeId) : Result<string, string> =
        writeWithPace ServerRunRegistry.afterSlice graph zoomId

    let internal packExtractWithPace
        (afterSlice: unit -> unit)
        (graph: Graph)
        (zoomId: NodeId)
        (focusId: NodeId)
        : Result<string, string> =
        graph
        |> Graph.withFocus (Some focusId)
        |> markFocus
        |> fun extract -> writeWithPace afterSlice extract zoomId

    let packExtract
        (graph: Graph)
        (zoomId: NodeId)
        (focusId: NodeId)
        : Result<string, string> =
        packExtractWithPace
            ServerRunRegistry.afterSlice
            graph
            zoomId
            focusId
