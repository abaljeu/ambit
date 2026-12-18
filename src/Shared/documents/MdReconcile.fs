namespace Gambol.Shared

open System

/// Md warm import via nested SpanNode + shared outline LCS.
/// Blank lines absorb into neighboring bound node spans (no blank nodes).
[<RequireQualifiedAccess>]
module MdReconcile =

    let private toNodesRead (r: MdReadResult) =
        OutlineDocument.nodesRead r.documentRootId r.nodes r.childMap

    let private toSpanTree text nodeIds =
        MdOutline.spanTree true text nodeIds

    let private toAlignTree text nodeIds =
        MdOutline.spanTree false text nodeIds

    let private finishNodes documentRootId contextGraph (nodes, childMap) =
        toNodesRead (
            MdRead.finishRead documentRootId contextGraph nodes childMap)

    let private readColdImpl text graph documentRootId =
        MdRead.read text documentRootId graph
        |> Result.map toNodesRead

    let private fromAligned
        editedText
        contextGraph
        documentRootId
        aligned
        =
        MdRead.rebuildFromAligned
            editedText
            documentRootId
            contextGraph
            aligned
        |> Result.map (finishNodes documentRootId contextGraph)

    /// Positional id reuse when outline matches. Always re-parse — never
    /// copyDocumentFromGraph (ParseFile no-op when graph drifted from file).
    let private rebuildUnchanged previousText contextGraph documentRootId =
        MdWrite.previousOutlineIds previousText contextGraph documentRootId
        |> Result.bind (fun prevIds ->
            let outline = MdOutline.parseOutlineLines previousText

            if List.length outline <> List.length prevIds then
                Error "previous outline id count does not match outline"
            else
                let aligned =
                    List.map2
                        (fun (line: MdOutline.OutlineLine) idOpt ->
                            line.depth, line.text, idOpt)
                        outline
                        prevIds

                fromAligned previousText contextGraph documentRootId aligned)

    let private readWarm
        (diffTexts: OutlineDiffTexts)
        (editedText: string)
        (contextGraph: Graph)
        (documentRootId: NodeId)
        (previousText: string)
        =
        // Compare outlines (blanks omitted), not raw bytes. writeFresh may insert
        // blank separators so export≠disk even when the outline matches. Outline
        // inequality always takes LCS so a disk reorder cannot no-op.
        let prevOutline = MdOutline.parseOutlineLines previousText
        let editOutline = MdOutline.parseOutlineLines editedText

        if prevOutline = editOutline then
            rebuildUnchanged previousText contextGraph documentRootId
        else
            MdWrite.previousOutlineIds previousText contextGraph documentRootId
            |> Result.bind (fun prevIds ->
                let aligned =
                    OutlineDocumentWarm.alignWarmEdit
                        diffTexts
                        toAlignTree
                        previousText
                        editedText
                        prevIds

                fromAligned editedText contextGraph documentRootId aligned)

    let handler (diffTexts: OutlineDiffTexts) : DocumentHandler = {
        DocumentHandler.parse =
            fun text _graph _documentRootId -> Ok(toSpanTree text [])
        DocumentHandler.readCold = readColdImpl
        DocumentHandler.readWarm = readWarm diffTexts
        DocumentHandler.write =
            fun graph documentRootId previousText ->
                match previousText with
                | None -> MdRead.writeArtifact graph documentRootId None
                | Some prev ->
                    MdRead.writeArtifactWarm diffTexts graph documentRootId prev
    }

    let reconcile
        (diffTexts: OutlineDiffTexts)
        (previousText: string)
        (contextGraph: Graph)
        (documentRootId: NodeId)
        (editedText: string)
        : Result<MdReadResult, string> =
        readWarm diffTexts editedText contextGraph documentRootId previousText
        |> Result.map (fun r ->
            MdRead.finishRead
                documentRootId
                contextGraph
                r.nodes
                r.childMap)
