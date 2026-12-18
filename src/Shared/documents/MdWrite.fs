namespace Gambol.Shared

open System
open System.Text

[<RequireQualifiedAccess>]
module MdWrite =

    let private nl = Environment.NewLine

    type private SerializedLine = {
        nodeId: NodeId option
        depth: int
        kind: MdLineKind
        content: string
        parentKind: MdLineKind
        numberIndex: int
        hashes: int
        topHeading: bool
    }

    let private lineContent (graph: Graph) (child: ChildNode) =
        match Map.tryFind child.id graph.nodes with
        | None -> None
        | Some node -> Some node.text

    let private classList (graph: Graph) (nodeId: NodeId) =
        match Map.tryFind nodeId graph.nodes with
        | Some node -> CssClass.toList node.cssClasses
        | None -> []

    let private kindOfNode (graph: Graph) (nodeId: NodeId) : MdLineKind =
        let classes = classList graph nodeId

        if List.contains "md-head" classes then MdLineKind.Head
        elif List.contains "md-list-star" classes then MdLineKind.StarItem
        elif List.contains "md-list" classes then MdLineKind.ListItem
        elif List.contains "md-number" classes then MdLineKind.NumberItem
        elif List.contains "md-table" classes then MdLineKind.Table
        else MdLineKind.Plain

    let private headHashes (graph: Graph) (nodeId: NodeId) (fallback: int) =
        classList graph nodeId
        |> List.tryPick (fun name ->
            if name.StartsWith "md-level-" then
                match Int32.TryParse(name.Substring 9) with
                | true, n -> Some n
                | _ -> None
            else
                None)
        |> Option.defaultValue fallback

    let private isTopHeading (graph: Graph) (nodeId: NodeId) =
        classList graph nodeId |> List.contains "md-h1"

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

    let private serializedLine
        (graph: Graph)
        (parentId: NodeId)
        (child: ChildNode)
        (depth: int)
        (kind: MdLineKind)
        (content: string)
        =
        {
            nodeId = Some child.id
            depth = depth
            kind = kind
            content = content
            parentKind = kindOfNode graph parentId
            numberIndex =
                if kind = MdLineKind.NumberItem then
                    numberAmong graph parentId child.id
                else
                    0
            hashes =
                if kind = MdLineKind.Head then
                    headHashes graph child.id depth
                else
                    0
            topHeading = isTopHeading graph child.id
        }

    let private serializeLines (graph: Graph) (documentRootId: NodeId) =
        let rec visit parentId active listDepth acc child =
            match lineContent graph child with
            | None -> acc
            | Some text ->
                let kind = kindOfNode graph child.id
                let tails, rest =
                    plainTails graph text (GraphChildren.get graph child.id)
                let depth, active', listDepth' = lineDepth kind active listDepth
                let content = joinTailText graph text tails
                let line = serializedLine graph parentId child depth kind content
                let nextList = if isListRun kind then listDepth' + 1 else 0

                rest
                |> List.fold (visit child.id active' nextList) (line :: acc)

        let rec walkFile acc children =
            match children with
            | [] -> List.rev acc
            | child :: rest ->
                let acc' = visit documentRootId 0 0 acc child

                if isTopHeading graph child.id then
                    match acc' with
                    | line :: older ->
                        let tails, remain = plainTails graph line.content rest
                        let joined = joinTailText graph line.content tails
                        walkFile ({ line with content = joined } :: older) remain
                    | [] -> walkFile acc' rest
                else
                    walkFile acc' rest

        match Map.tryFind documentRootId graph.nodes with
        | None -> []
        | Some _ ->
            GraphChildren.get graph documentRootId
            |> walkFile []

    /// Md blanks are not nodes; empty graph rows must not project as blank lines.
    let private isSubstantive (line: SerializedLine) =
        not (String.IsNullOrWhiteSpace line.content)

    let private mapPreviousLines (previousText: string) (graph: Graph) (documentRootId: NodeId) =
        let serialized =
            serializeLines graph documentRootId
            |> List.filter isSubstantive
            |> List.toArray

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

    let private activeHeadingBefore (lines: SerializedLine list) (index: int) =
        lines
        |> List.take index
        |> List.tryFindBack (fun line ->
            line.kind = MdLineKind.Head && not line.topHeading)
        |> Option.map (fun line -> line.depth)
        |> Option.defaultValue 0

    let private indentPrefix (line: SerializedLine) (lines: SerializedLine list) (index: int) =
        let active = activeHeadingBefore lines index
        let steps = max 0 (line.depth - active - 1)
        String.replicate (steps * 2) " "

    let private formatLine (line: SerializedLine) (lines: SerializedLine list) (index: int) =
        match line.kind with
        | MdLineKind.Head -> String.replicate line.hashes "#" + " " + line.content
        | MdLineKind.ListItem -> indentPrefix line lines index + "- " + line.content
        | MdLineKind.StarItem -> indentPrefix line lines index + "* " + line.content
        | MdLineKind.NumberItem ->
            indentPrefix line lines index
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
        let allLines = serializeLines graph documentRootId
        let lines = allLines |> List.filter isSubstantive
        let sb = StringBuilder()

        lines
        |> List.fold
            (fun prevKind line ->
                if needsPreBlank prevKind line.kind line.parentKind then
                    sb.Append(nl) |> ignore

                let idx =
                    List.findIndex (fun l -> l.nodeId = line.nodeId) allLines

                sb.Append(formatLine line allLines idx).Append(nl) |> ignore
                Some line.kind)
            None
        |> ignore

        Ok(sb.ToString())

    type private WarmLines = {
        allLines: SerializedLine list
        expected: SerializedLine list
        byId: Map<NodeId, SerializedLine * int>
        prevEntities: MdOutline.PrevEntity list
    }

    let private indexOfNode
        (allLines: SerializedLine list)
        (nodeId: NodeId option)
        =
        List.findIndex (fun (l: SerializedLine) -> l.nodeId = nodeId) allLines

    let private warmById
        (allLines: SerializedLine list)
        (expected: SerializedLine list)
        =
        expected
        |> List.choose (fun line ->
            line.nodeId
            |> Option.map (fun id ->
                id, (line, indexOfNode allLines line.nodeId)))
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

    let private formatEdit
        (warm: WarmLines)
        (edit: OutlineReconcile.OutlineLine)
        =
        match edit.nodeId with
        | Some id ->
            match Map.tryFind id warm.byId with
            | Some(line, idx) -> formatLine line warm.allLines idx
            | None -> edit.text
        | None ->
            match sameTextLine warm.expected edit with
            | Some line ->
                let idx = indexOfNode warm.allLines line.nodeId
                formatLine line warm.allLines idx
            | None -> edit.text

    let private kindOfEdit
        (warm: WarmLines)
        (edit: OutlineReconcile.OutlineLine)
        =
        match edit.nodeId with
        | Some id ->
            match Map.tryFind id warm.byId with
            | Some(line, _) -> line.kind, line.parentKind
            | None -> MdLineKind.Plain, MdLineKind.Plain
        | None ->
            sameTextLine warm.expected edit
            |> Option.map (fun l -> l.kind, l.parentKind)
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
        let allLines = serializeLines graph documentRootId
        let expected = allLines |> List.filter isSubstantive
        let edited = editedLines expected

        let prevEntities =
            MdOutline.buildPrevEntities previousText
            |> keyedPrevEntities edited

        let warm = {
            allLines = allLines
            expected = expected
            byId = warmById allLines expected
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
