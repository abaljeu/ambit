namespace Gambol.Shared

/// Shared outline helpers: nest flat lines into SpanNode trees (cold / Fable-safe).
/// Warm LCS helpers live in OutlineDocumentWarm (Diff injected).
[<RequireQualifiedAccess>]
module OutlineDocument =

    [<RequireQualifiedAccess>]
    type FlatOutlineLine = {
        depth: int
        span: TextSpan
        text: string
        hardKey: string option
        nodeId: NodeId option
        takesChildren: bool
    }

    let flatLine
        depth
        (span: TextSpan)
        text
        hardKey
        nodeId
        : FlatOutlineLine =
        {
            FlatOutlineLine.depth = depth
            span = span
            text = text
            hardKey = hardKey
            nodeId = nodeId
            takesChildren = true
        }

    let flatLeafLine
        depth
        (span: TextSpan)
        text
        hardKey
        nodeId
        : FlatOutlineLine =
        { flatLine depth span text hardKey nodeId with takesChildren = false }

    type private Frame = {
        depth: int
        node: SpanNode
        childrenRev: SpanNode list
    }

    let private closeFrame (f: Frame) : SpanNode =
        let kids = List.rev f.childrenRev
        let end_ =
            match kids with
            | [] -> f.node.span.end_
            | _ ->
                max f.node.span.end_ (List.last kids).span.end_

        {
            SpanNode.span = { f.node.span with TextSpan.end_ = end_ }
            text = f.node.text
            hardKey = f.node.hardKey
            nodeId = f.node.nodeId
            children = kids
        }

    let private attachNode
        (node: SpanNode)
        (stack: Frame list)
        (topsRev: SpanNode list)
        =
        match stack with
        | parent :: prest ->
            let parent' = {
                parent with
                    childrenRev = node :: parent.childrenRev
            }

            parent' :: prest, topsRev
        | [] -> [], node :: topsRev

    let rec private closeTo
        (depth: int)
        (stack: Frame list)
        (topsRev: SpanNode list)
        =
        match stack with
        | f :: rest when f.depth >= depth ->
            let stack', tops' = attachNode (closeFrame f) rest topsRev
            closeTo depth stack' tops'
        | _ -> stack, topsRev

    let rec private flushFrames (st: Frame list) (tops: SpanNode list) =
        match st with
        | [] -> List.rev tops
        | f :: rest ->
            let stack', tops' = attachNode (closeFrame f) rest tops
            flushFrames stack' tops'

    /// Nest depth-ordered lines under a synthetic root (parent encloses descendants).
    let nestByDepth (rootSpan: TextSpan) (lines: FlatOutlineLine list) : SpanNode =
        let toNode (line: FlatOutlineLine) : SpanNode = {
            SpanNode.span = line.span
            text = line.text
            hardKey = line.hardKey
            nodeId = line.nodeId
            children = []
        }

        let foldLine (stack, topsRev) (line: FlatOutlineLine) =
            let stack', tops' = closeTo line.depth stack topsRev
            let node = toNode line

            if line.takesChildren then
                { depth = line.depth; node = node; childrenRev = [] } :: stack', tops'
            else
                attachNode node stack' tops'

        let stack, topsRev = List.fold foldLine ([], []) lines
        let children = flushFrames stack topsRev
        let end_ =
            match children with
            | [] -> rootSpan.end_
            | _ -> max rootSpan.end_ (List.last children).span.end_

        {
            SpanNode.span = { rootSpan with TextSpan.end_ = end_ }
            text = ""
            hardKey = None
            nodeId = None
            children = children
        }

    /// Offsets for lines of a `\n`-normalized artifact.
    let lineSpans (normalized: string) : (TextSpan * string) list =
        if normalized.Length = 0 then
            []
        else
            let lines = normalized.Split('\n')
            let _, acc =
                lines
                |> Array.fold
                    (fun (offset, acc) line ->
                        let span: TextSpan = {
                            TextSpan.start = offset
                            end_ = offset + line.Length
                        }

                        let next =
                            if offset + line.Length < normalized.Length then
                                offset + line.Length + 1
                            else
                                offset + line.Length

                        next, (span, line) :: acc)
                    (0, [])

            List.rev acc

    let private emptySpan: TextSpan = {
        TextSpan.start = 0
        end_ = 0
    }

    /// Nest flat (depth, text, hardKey) rows into a SpanNode tree using artifact line spans.
    let nestFlatLines
        (artifactForSpans: string)
        (flats: (int * string * string option) list)
        (nodeIds: NodeId option list)
        : SpanNode =
        let spanned = lineSpans artifactForSpans |> List.toArray
        let nodeIds = nodeIds |> List.toArray

        let lines =
            flats
            |> List.mapi (fun i (depth, content, hardKey) ->
                let span =
                    match Array.tryItem i spanned with
                    | Some(s, _) -> s
                    | None -> emptySpan

                let nodeId =
                    match Array.tryItem i nodeIds with
                    | Some id -> id
                    | None -> None

                flatLine depth span content hardKey nodeId)

        let rootSpan: TextSpan = {
            TextSpan.start = 0
            end_ = artifactForSpans.Length
        }

        nestByDepth rootSpan lines

    /// Tab-indented artifact from outline rows, then nestFlatLines.
    let nestOutlineRows
        (flats: (int * string * string option) list)
        (nodeIds: NodeId option list)
        : SpanNode =
        let artifact =
            flats
            |> List.map (fun (depth, body, _) ->
                String.replicate depth "\t" + body)
            |> String.concat "\n"

        nestFlatLines artifact flats nodeIds

    let nodesRead
        (documentRootId: NodeId)
        (nodes: Map<NodeId, Node>)
        (childMap: Map<NodeId, ChildNode list>)
        : DocumentNodesRead =
        {
            DocumentNodesRead.documentRootId = documentRootId
            nodes = nodes
            childMap = childMap
        }
