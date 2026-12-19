namespace Gambol.Shared

open System
open System.Text

[<RequireQualifiedAccess>]
module MdWrite =

    let private nl = Environment.NewLine

    type private SerializedLine = {
        nodeId: NodeId option
        depth: int
        listIndent: int
        kind: MdLineKind
        content: string
        parentKind: MdLineKind
        numberIndex: int
        hasSubstantiveDescendant: bool
        hashCount: int
    }

    let private lineContent (graph: Graph) (child: ChildNode) =
        match Map.tryFind child.id graph.nodes with
        | None -> None
        | Some node -> Some node.text

    let private kindOfNode (graph: Graph) (nodeId: NodeId) : MdLineKind =
        match Map.tryFind nodeId graph.nodes with
        | None -> MdLineKind.Plain
        | Some node ->
            let classes = CssClass.toList node.cssClasses

            if List.contains "md-head" classes then MdLineKind.Head
            elif List.contains "md-list-star" classes then MdLineKind.StarItem
            elif List.contains "md-list" classes then MdLineKind.ListItem
            elif List.contains "md-number" classes then MdLineKind.NumberItem
            elif List.contains "md-table" classes then MdLineKind.Table
            else MdLineKind.Plain

    let private isListRun kind =
        match kind with
        | MdLineKind.ListItem | MdLineKind.StarItem | MdLineKind.NumberItem -> true
        | _ -> false

    let private endsSentence (text: string) =
        if text.Length = 0 then
            false
        else
            let ch = text.[text.Length - 1]
            ch = '.' || ch = '?' || ch = '!'

    /// Childless plain children join only while the line already ends a sentence.
    /// A following paragraph under a heading stays its own file line.
    let private plainTails
        (graph: Graph)
        (parentText: string)
        (children: ChildNode list)
        =
        let rec take (acc: ChildNode list) (joined: string) (rest: ChildNode list) =
            match rest with
            | child :: more when endsSentence joined ->
                let kind = kindOfNode graph child.id
                let kids = GraphChildren.get graph child.id

                match lineContent graph child with
                | Some text when kind = MdLineKind.Plain && kids = [] ->
                    take (child :: acc) (joined + " " + text) more
                | _ -> List.rev acc, rest
            | _ -> List.rev acc, rest

        take [] parentText children

    let private joinTailText (graph: Graph) (baseText: string) (tails: ChildNode list) =
        let extra =
            tails
            |> List.choose (fun child -> lineContent graph child)
            |> String.concat " "

        if List.isEmpty tails || extra = "" then baseText
        elif baseText = "" then extra
        else baseText + " " + extra

    let private numberAmong (graph: Graph) (parentId: NodeId) (nodeId: NodeId) =
        GraphChildren.get graph parentId
        |> List.filter (fun child -> kindOfNode graph child.id = MdLineKind.NumberItem)
        |> List.tryFindIndex (fun child -> child.id = nodeId)
        |> Option.map (fun index -> index + 1)
        |> Option.defaultValue 1

    let private lineDepth (kind: MdLineKind) (active: int) (listDepth: int) =
        if kind = MdLineKind.Head then
            let depth = active + 1
            depth, depth, 0
        elif isListRun kind then
            active + 1 + listDepth, active, listDepth
        else
            active + 1, active, 0

    let rec private hasSubstantiveDescendant (graph: Graph) (children: ChildNode list) =
        children
        |> List.exists (fun child ->
            match lineContent graph child with
            | None -> false
            | Some text ->
                not (String.IsNullOrWhiteSpace text)
                || hasSubstantiveDescendant graph (GraphChildren.get graph child.id))

    type private VisitContext = {
        parentId: NodeId
        active: int
        listDepth: int
    }

    let private buildSerializedLine (graph: Graph) (ctx: VisitContext) (childId: NodeId) text =
        let kind = kindOfNode graph childId
        let children = GraphChildren.get graph childId
        let tails, rest =
            if kind = MdLineKind.Head then [], children
            else plainTails graph text children
        let depth, active', listDepth' = lineDepth kind ctx.active ctx.listDepth
        let hasSub =
            kind = MdLineKind.Head && depth = 1 && hasSubstantiveDescendant graph rest
        let numberIndex =
            if kind = MdLineKind.NumberItem then numberAmong graph ctx.parentId childId else 0
        let line = {
            nodeId = Some childId
            depth = depth
            listIndent = listDepth'
            kind = kind
            content = joinTailText graph text tails
            parentKind = kindOfNode graph ctx.parentId
            numberIndex = numberIndex
            hasSubstantiveDescendant = hasSub
            hashCount = 0
        }
        let nextCtx = {
            parentId = childId
            active = active'
            listDepth = if isListRun kind then listDepth' + 1 else 0
        }
        line, nextCtx, rest

    let private serializeLines (graph: Graph) (documentRootId: NodeId) =
        let rec visit ctx acc child =
            match lineContent graph child with
            | None -> acc
            | Some text ->
                let line, nextCtx, rest =
                    buildSerializedLine graph ctx child.id text

                List.fold (visit nextCtx) (line :: acc) rest

        match Map.tryFind documentRootId graph.nodes with
        | None -> []
        | Some _ ->
            let rootCtx = { parentId = documentRootId; active = 0; listDepth = 0 }
            GraphChildren.get graph documentRootId
            |> List.fold (visit rootCtx) []
            |> List.rev

    /// Md blanks are not nodes; empty graph rows must not project as blank lines.
    let private isSubstantive (line: SerializedLine) =
        not (String.IsNullOrWhiteSpace line.content)

    let private headingHashes
        (isFirstDepth1Head: bool)
        (nextLine: SerializedLine option)
        (line: SerializedLine)
        =
        if line.depth > 1 then
            min 6 (line.depth + 1)
        elif line.hasSubstantiveDescendant then
            2
        elif isFirstDepth1Head then
            1
        else
            match nextLine with
            | Some next when next.kind <> MdLineKind.Head -> 1
            | _ -> 2

    let private assignHeadingHashes (lines: SerializedLine list) =
        let rec loop seenDepth1 acc remaining =
            match remaining with
            | [] -> List.rev acc
            | line :: rest ->
                let nextLine = List.tryHead rest

                if line.kind = MdLineKind.Head then
                    let isFirst = not seenDepth1 && line.depth = 1
                    let count = headingHashes isFirst nextLine line
                    let seen' = seenDepth1 || line.depth = 1
                    loop seen' ({ line with hashCount = count } :: acc) rest
                else
                    loop seenDepth1 (line :: acc) rest

        loop false [] lines

    let private substantiveLines (graph: Graph) (documentRootId: NodeId) =
        serializeLines graph documentRootId
        |> List.filter isSubstantive
        |> assignHeadingHashes

    let private mapPreviousLines (previousText: string) (graph: Graph) (documentRootId: NodeId) =
        let serialized = substantiveLines graph documentRootId |> List.toArray

        MdOutline.parseOutlineLines previousText
        |> List.mapi (fun i line ->
            let nodeId =
                match Array.tryItem i serialized with
                | Some s -> s.nodeId
                | None -> None

            line, nodeId)

    let previousOutlineIds
        (previousText: string)
        (graph: Graph)
        (documentRootId: NodeId)
        : Result<NodeId option list, string> =
        mapPreviousLines previousText graph documentRootId
        |> List.map snd
        |> Ok

    let private indentPrefix (line: SerializedLine) =
        String.replicate (line.listIndent * 2) " "

    let private formatLine (line: SerializedLine) =
        match line.kind with
        | MdLineKind.Head -> String.replicate line.hashCount "#" + " " + line.content
        | MdLineKind.ListItem -> indentPrefix line + "- " + line.content
        | MdLineKind.StarItem -> indentPrefix line + "* " + line.content
        | MdLineKind.NumberItem ->
            indentPrefix line
            + string line.numberIndex
            + ". "
            + line.content
        | MdLineKind.Table -> line.content
        | MdLineKind.Plain | MdLineKind.Blank -> line.content

    let private needsPreBlank
        (prevKind: MdLineKind option)
        (kind: MdLineKind)
        (parentKind: MdLineKind)
        =
        match kind with
        | MdLineKind.Head -> prevKind.IsSome
        | kind when isListRun kind ->
            match prevKind with
            | Some prev when isListRun prev -> false
            | Some _ -> true
            | None -> false
        | MdLineKind.Table ->
            match prevKind with
            | Some MdLineKind.Table when parentKind <> MdLineKind.Table -> true
            | _ -> false
        | MdLineKind.Plain
        | MdLineKind.Blank
        | MdLineKind.ListItem
        | MdLineKind.StarItem
        | MdLineKind.NumberItem -> false

    let private writeFresh (graph: Graph) (documentRootId: NodeId) =
        let lines = substantiveLines graph documentRootId
        let sb = StringBuilder()

        lines
        |> List.fold
            (fun prevKind line ->
                if needsPreBlank prevKind line.kind line.parentKind then
                    sb.Append(nl) |> ignore

                sb.Append(formatLine line).Append(nl) |> ignore
                Some line.kind)
            None
        |> ignore

        Ok(sb.ToString())

    type private WarmLines = {
        expected: SerializedLine list
        byId: Map<NodeId, SerializedLine>
        prevEntities: MdOutline.PrevEntity list
    }

    let private warmById (expected: SerializedLine list) =
        expected
        |> List.choose (fun line ->
            line.nodeId |> Option.map (fun id -> id, line))
        |> Map.ofList

    let private editedLines (expected: SerializedLine list) =
        expected
        |> List.map (fun line ->
            OutlineReconcile.writeLine line.depth line.content line.nodeId)

    let private keyedPrevEntities
        (edited: OutlineReconcile.OutlineLine list)
        (entities: MdOutline.PrevEntity list)
        =
        let prevLines = entities |> List.map (fun e -> e.line)
        let keyed = OutlineReconcile.assignPrevHardKeys edited prevLines

        List.zip entities keyed
        |> List.map (fun (e, line) -> { e with line = line })

    let private sameTextLine
        (expected: SerializedLine list)
        (edit: OutlineReconcile.OutlineLine)
        =
        expected
        |> List.tryFind (fun l ->
            l.content = edit.text && l.depth = edit.depth)

    let private resolveEdit
        (warm: WarmLines)
        (edit: OutlineReconcile.OutlineLine)
        : SerializedLine option =
        match edit.nodeId with
        | Some id -> Map.tryFind id warm.byId
        | None -> sameTextLine warm.expected edit

    let private formatEdit
        (warm: WarmLines)
        (edit: OutlineReconcile.OutlineLine)
        =
        resolveEdit warm edit
        |> Option.map formatLine
        |> Option.defaultValue edit.text

    let private kindOfEdit
        (warm: WarmLines)
        (edit: OutlineReconcile.OutlineLine)
        =
        resolveEdit warm edit
        |> Option.map (fun line -> line.kind, line.parentKind)
        |> Option.defaultValue (MdLineKind.Plain, MdLineKind.Plain)

    let private keepChunk (ent: MdOutline.PrevEntity) (formatted: string) =
        let chunk =
            if formatted = ent.substantive.content then
                ent.substantive.raw
            else
                formatted + ent.substantive.ending

        chunk
        + (ent.trailing
           |> List.map (fun b -> b.raw)
           |> String.concat "")

    let private emitWarmStep
        (warm: WarmLines)
        (prevKind: MdLineKind option)
        step
        =
        match step with
        | OutlineDocumentWarm.EmitKeep(pi, edit) ->
            let ent = warm.prevEntities.[pi]
            let formatted = formatEdit warm edit
            let kind, _ = kindOfEdit warm edit
            Some kind, keepChunk ent formatted
        | OutlineDocumentWarm.EmitInsert edit ->
            let kind, parentKind = kindOfEdit warm edit

            let prefix =
                if needsPreBlank prevKind kind parentKind then
                    nl
                else
                    ""

            Some kind, prefix + formatEdit warm edit + nl

    let private writeWarmImpl
        (diffTexts: OutlineDiffTexts)
        (graph: Graph)
        (documentRootId: NodeId)
        (previousText: string)
        =
        let expected = substantiveLines graph documentRootId
        let edited = editedLines expected

        let prevEntities =
            MdOutline.buildPrevEntities previousText
            |> keyedPrevEntities edited

        let warm = {
            expected = expected
            byId = warmById expected
            prevEntities = prevEntities
        }

        let previous = prevEntities |> List.map (fun e -> e.line)
        let plan = OutlineDocumentWarm.writePlan diffTexts previous edited
        Ok(OutlineDocumentWarm.executeWritePlan plan (emitWarmStep warm) None)

    /// When previousText is Some, LCS warm write requires writeWarm.
    let write
        (graph: Graph)
        (documentRootId: NodeId)
        (_complement: MdComplement)
        (previousText: string option)
        : Result<string, string> =
        match Map.tryFind documentRootId graph.nodes with
        | None -> Error "document root not found"
        | Some _ ->
            match previousText with
            | None -> writeFresh graph documentRootId
            | Some _ ->
                Error "warm artifact write requires MdDocument.writeWarm"

    let writeWarm
        (diffTexts: OutlineDiffTexts)
        (graph: Graph)
        (documentRootId: NodeId)
        (_complement: MdComplement)
        (previousText: string)
        : Result<string, string> =
        match Map.tryFind documentRootId graph.nodes with
        | None -> Error "document root not found"
        | Some _ -> writeWarmImpl diffTexts graph documentRootId previousText
