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
        hashCount: int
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

    /// `#` is depth 1. `##` through `######` sit at hash count − 1.
    let private headingOutlineDepth (hashCount: int) =
        if hashCount = 1 then 1 else hashCount - 1

    /// A `#` heading takes no children. `##` through `######` keep children.
    let internal takesNoChildren (line: OutlineLine) =
        line.kind = MdLineKind.Head && line.hashCount = 1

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
    /// A heading line stays one piece.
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

    let private outlineLine (depth: int) (text: string) (kind: MdLineKind) = {
        depth = depth
        text = text
        kind = kind
        tableHeader = false
        hashCount = 0
    }

    let private classifyContent
        (active: int)
        (afterBlank: bool)
        (openTable: int option)
        (content: string)
        =
        match parseAtxHeading content with
        | Some(hashCount, body) ->
            let depth =
                normalizeHeadingDepth active (headingOutlineDepth hashCount)
            let line = {
                outlineLine depth body MdLineKind.Head with
                    hashCount = hashCount
            }
            let active' = if takesNoChildren line then 0 else depth
            line, active', None
        | None ->
            match parseMarker content with
            | Some(kind, steps, body) ->
                outlineLine (active + 1 + steps) body kind, active, None
            | None ->
                let trimmed = content.TrimEnd()

                if trimmed.StartsWith "|" then
                    match openTable with
                    | Some headerDepth when not afterBlank ->
                        outlineLine (headerDepth + 1) trimmed MdLineKind.Table,
                        active,
                        openTable
                    | _ ->
                        let depth = active + 2
                        let header = {
                            outlineLine depth trimmed MdLineKind.Table with
                                tableHeader = true
                        }
                        header, active, Some depth
                else
                    outlineLine (active + 1) content MdLineKind.Plain, active, None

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
