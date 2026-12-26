module ParseChunkTestHelpers

open Gambol.Shared

let nestedMarkdown (itemCount: int) =
    let items =
        [ 1..itemCount ]
        |> List.map (fun i -> sprintf "- item %d\n  - nested %d" i i)
        |> String.concat "\n"
    "# Title\n\n## Section\n\n" + items + "\n"

let outlineTexts (graph: Graph) (rootId: NodeId) =
    let rec walk nodeId =
        graph.nodes.[nodeId].text
        :: (Graph.children graph nodeId
            |> List.collect (fun child -> walk child.id))
    walk rootId

let private createdIds (before: Graph) (after: Graph) =
    after.nodes
    |> Map.toList
    |> List.choose (fun (nodeId, _) ->
        if Map.containsKey nodeId before.nodes then None
        else Some nodeId)

let detachedCreated (before: Graph) (after: Graph) =
    createdIds before after
    |> List.filter (fun nodeId ->
        not (Map.containsKey nodeId after.ownerParentByChild))

let replaceCount (chunks: Op list list) =
    chunks
    |> List.collect id
    |> List.sumBy (function
        | Op.Replace _ -> 1
        | _ -> 0)
