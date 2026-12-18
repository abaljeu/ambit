namespace Gambol.Shared

open System

type MdComplement = {
    cssClassesByNodeId: Map<NodeId, CssClasses>
}

[<RequireQualifiedAccess>]
type MdLineKind =
    | Blank
    | Head
    | ListItem
    | StarItem
    | NumberItem
    | Table
    | Plain

[<RequireQualifiedAccess>]
module MdOutline =

    type internal OutlineLine = {
        depth: int
        text: string
        kind: MdLineKind
        tableHeader: bool
        takesChildren: bool
    }

    let private listIndentSteps (line: string) : int =
        let ws = DocumentOutlineOps.leadingWhitespace line
        let tabs = ws |> Seq.filter ((=) '\t') |> Seq.length
        let spaces = ws |> Seq.filter ((=) ' ') |> Seq.length
        tabs + spaces / 2

    let parseAtxHeading (content: string) : (int * string) option =
        let rec countHashes (i: int) (acc: int) =
            if i >= content.Length then acc
            elif content.[i] = '#' then countHashes (i + 1) (acc + 1)
            else acc

        let hashCount = countHashes 0 0

        if hashCount = 0 || hashCount > 6 then
            None
        elif hashCount = 1 && (content.Length = 1 || content.[1] <> ' ') then
            None
        else
            let bodyStart =
                if content.Length > hashCount && content.[hashCount] = ' ' then
                    hashCount + 1
                else
                    hashCount

            Some(hashCount, content.Substring bodyStart)

    let private numberedBody (rest: string) : string option =
        let rec digits i =
            if i < rest.Length && System.Char.IsDigit rest.[i] then
                digits (i + 1)
            else
                i

        let n = digits 0

        if
            n > 0
            && n + 1 < rest.Length
            && rest.[n] = '.'
            && rest.[n + 1] = ' '
        then
            Some(rest.Substring(n + 2))
        else
            None

    let parseMarker (content: string) : (MdLineKind * int * string) option =
        let wsLen = DocumentOutlineOps.leadingWhitespace content |> String.length
        let rest = content.Substring wsLen
        let steps = listIndentSteps content

        if rest.StartsWith "- " then
            Some(MdLineKind.ListItem, steps, rest.Substring 2)
        elif rest.StartsWith "* " then
            Some(MdLineKind.StarItem, steps, rest.Substring 2)
        else
            match numberedBody rest with
            | Some body -> Some(MdLineKind.NumberItem, steps, body)
            | None -> None

    let private normalizeHeadingDepth (activeHeading: int) (depth: int) =
        if depth > activeHeading + 1 then activeHeading + 1 else depth

    let private isSentenceStop (text: string) (i: int) =
        let ch = text.[i]

        (ch = '.' || ch = '?' || ch = '!')
        && i + 1 < text.Length
        && text.[i + 1] = ' '
        && i + 2 < text.Length

    let private nextSentenceCut (text: string) (start: int) =
        let rec find i =
            if i >= text.Length then None
            elif isSentenceStop text i then Some(i + 2)
            else find (i + 1)

        find start

    /// First piece stays on the file-line node. Later pieces are sentence tails.
    let splitLineSentences (kind: MdLineKind) (text: string) : (string * int) list =
        let splits =
            match kind with
            | MdLineKind.ListItem
            | MdLineKind.StarItem
            | MdLineKind.NumberItem
            | MdLineKind.Plain -> true
            | MdLineKind.Head | MdLineKind.Table | MdLineKind.Blank -> false

        if not splits || text = "" then
            [ text, 0 ]
        else
            let rec cuts start acc =
                match nextSentenceCut text start with
                | None -> List.rev acc
                | Some next -> cuts next (next :: acc)

            let rec parts prev (cs: int list) acc =
                match cs with
                | [] -> List.rev ((text.Substring prev, prev) :: acc)
                | c :: rest ->
                    let sentence = text.Substring(prev, c - 1 - prev)
                    parts c rest ((sentence, prev) :: acc)

            parts 0 (cuts 0 []) []

    let private outlineOf
        (depth: int)
        (text: string)
        (kind: MdLineKind)
        (tableHeader: bool)
        (takesChildren: bool)
        =
        {
            depth = depth
            text = text
            kind = kind
            tableHeader = tableHeader
            takesChildren = takesChildren
        }

    let private classifyContent
        (active: int)
        (afterBlank: bool)
        (openTable: int option)
        (content: string)
        =
        match parseAtxHeading content with
        | Some(1, body) ->
            outlineOf 1 body MdLineKind.Head false false, 0, None
        | Some(hashDepth, body) ->
            let depth = normalizeHeadingDepth active (hashDepth - 1)
            outlineOf depth body MdLineKind.Head false true, depth, None
        | None ->
            match parseMarker content with
            | Some(kind, steps, body) ->
                outlineOf (active + 1 + steps) body kind false true, active, None
            | None ->
                let trimmed = content.TrimEnd()

                if trimmed.StartsWith "|" then
                    match openTable with
                    | Some headerDepth when not afterBlank ->
                        outlineOf (headerDepth + 1) trimmed MdLineKind.Table false true,
                        active,
                        openTable
                    | _ ->
                        let depth = active + 2
                        outlineOf depth trimmed MdLineKind.Table true true, active, Some depth
                else
                    outlineOf (active + 1) content MdLineKind.Plain false true, active, None

    let internal parseOutlineLines (text: string) : OutlineLine list =
        let contents =
            DocumentOutlineOps.splitRawLines text
            |> List.map (fun line -> line.content)

        let rec loop active afterBlank openTable acc lines =
            match lines with
            | [] -> List.rev acc
            | content :: rest when String.IsNullOrWhiteSpace content ->
                loop active true openTable acc rest
            | content :: rest ->
                let line, active', open' =
                    classifyContent active afterBlank openTable content

                loop active' false open' (line :: acc) rest

        loop 0 false None [] contents

    /// Flatten file text to outline lines (blanks omitted).
    let flattenText (text: string) : (int * string * MdLineKind) list =
        parseOutlineLines text
        |> List.map (fun line -> line.depth, line.text, line.kind)

    let private lineEndInArtifact
        (spanned: (TextSpan * string) array)
        (normalized: string)
        (lineIndex: int)
        =
        if lineIndex + 1 < spanned.Length then
            (fst spanned.[lineIndex + 1]).start
        else
            normalized.Length

    let private absorbedSpan
        (spanned: (TextSpan * string) array)
        (normalized: string)
        (substantiveFileIndices: int array)
        (flatIndex: int)
        : TextSpan =
        let fileIndex = substantiveFileIndices.[flatIndex]
        let isBlank i = String.IsNullOrWhiteSpace(snd spanned.[i])

        let start =
            if flatIndex = 0 then
                (fst spanned.[0]).start
            else
                (fst spanned.[fileIndex]).start

        let rec forward j end_ =
            if j < spanned.Length && isBlank j then
                forward (j + 1) (lineEndInArtifact spanned normalized j)
            else
                end_

        let end_ =
            forward
                (fileIndex + 1)
                (lineEndInArtifact spanned normalized fileIndex)

        { TextSpan.start = start; end_ = end_ }

    let private makeOutlineSpan
        (line: OutlineLine)
        (span: TextSpan)
        (text: string)
        (nodeId: NodeId option)
        =
        if line.takesChildren then
            OutlineDocument.flatLine line.depth span text None nodeId
        else
            OutlineDocument.flatLeafLine line.depth span text None nodeId

    let private sentenceSpanLines
        (expand: bool)
        (fileIndex: int)
        (spanned: (TextSpan * string) array)
        (line: OutlineLine)
        (span: TextSpan)
        (nodeId: NodeId option)
        =
        let parts = splitLineSentences line.kind line.text

        match parts with
        | (first, _) :: (_ :: _ as tails) when expand ->
            let parent = makeOutlineSpan line span first nodeId
            let contentStart = (fst spanned.[fileIndex]).start

            let kids =
                tails
                |> List.map (fun (text, offset) ->
                    let childSpan: TextSpan = {
                        TextSpan.start = contentStart + offset
                        end_ = contentStart + offset + text.Length
                    }

                    OutlineDocument.flatLine (line.depth + 1) childSpan text None None)

            parent :: kids
        | _ ->
            [ makeOutlineSpan line span line.text nodeId ]

    let private fileSpanLines
        (expand: bool)
        (normalized: string)
        (spanned: (TextSpan * string) array)
        (outline: OutlineLine list)
        (nodeIds: NodeId option list)
        =
        let substantive =
            spanned
            |> Array.indexed
            |> Array.choose (fun (i, (_, content)) ->
                if String.IsNullOrWhiteSpace content then None else Some i)

        let ids = nodeIds |> List.toArray

        outline
        |> List.mapi (fun i line ->
            let fileIndex = substantive.[i]
            let span = absorbedSpan spanned normalized substantive i

            let nodeId =
                match Array.tryItem i ids with
                | Some id -> id
                | None -> None

            sentenceSpanLines expand fileIndex spanned line span nodeId)
        |> List.collect id

    /// Build a SpanNode tree matching MdRead nesting (Fable-safe).
    let spanTree
        (expandSentences: bool)
        (text: string)
        (nodeIds: NodeId option list)
        : SpanNode =
        let normalized = text.Replace("\r\n", "\n").Replace("\r", "\n")
        let spanned = OutlineDocument.lineSpans normalized |> List.toArray
        let outline = parseOutlineLines normalized
        let lines = fileSpanLines expandSentences normalized spanned outline nodeIds

        let rootSpan: TextSpan = {
            TextSpan.start = 0
            end_ = normalized.Length
        }

        OutlineDocument.nestByDepth rootSpan lines

    type internal PrevEntity = {
        line: OutlineReconcile.OutlineLine
        substantive: DocumentOutlineOps.RawLine
        trailing: DocumentOutlineOps.RawLine list
        kind: MdLineKind
    }

    let internal buildPrevEntities (previousText: string) : PrevEntity list =
        let rawLines = DocumentOutlineOps.splitRawLines previousText
        let outline = parseOutlineLines previousText

        let substantiveRaw =
            rawLines
            |> List.mapi (fun i raw -> i, raw)
            |> List.choose (fun (i, raw) ->
                if String.IsNullOrWhiteSpace raw.content then None
                else Some i)

        substantiveRaw
        |> List.mapi (fun flatIdx rawIdx ->
            let line = outline.[flatIdx]
            let trailing =
                let nextSub =
                    substantiveRaw
                    |> List.tryItem (flatIdx + 1)
                    |> Option.defaultValue rawLines.Length

                [ rawIdx + 1 .. nextSub - 1 ]
                |> List.map (fun i -> rawLines.[i])

            {
                line = OutlineReconcile.writeLine line.depth line.text None
                substantive = rawLines.[rawIdx]
                trailing = trailing
                kind = line.kind
            })
