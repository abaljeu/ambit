module Gambol.Shared.Tests.DocumentColdParseTests

open System
open Xunit
open Gambol.Shared
open GraphChildMapHelpers

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err -> failwith $"{label}: {err}"

let private stubRoot (name: string) =
    let documentRootId = NodeId.New()
    let graph0 = Graph.create ()

    let file =
        Node.Create(
            documentRootId,
            text = name,
            name = Filename.create name,
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)

    let graph =
        Graph.addDetachedNode file graph0
        |> appendKids graph0.root [ ChildNode.owner documentRootId ]

    documentRootId, graph

[<Fact>]
let ``planParseFile rejects file with no server body`` () =
    let rootId, graph0 = stubRoot "absent.txt"
    let graph =
        Graph.fromNodes
            graph0.root
            (Map.add
                rootId
                (Node.withDocumentState PullingFile graph0.nodes.[rootId])
                graph0.nodes)
            graph0.childMap
    match ImportDocument.planParseFile graph rootId "body" with
    | Ok _ -> Assert.Fail("expected absent server file to be rejected")
    | Error error -> Assert.Equal("no file on server", error)

[<Fact>]
let ``planApplyCold paste path uses Plain indent nesting`` () =
    let text = "parent" + Environment.NewLine + "\tchild" + Environment.NewLine
    let rootId, graph = stubRoot "paste.txt"

    let ops =
        DocumentColdParse.planApplyCold
            graph
            rootId
            DocumentColdParse.PasteRelativePath
            text
        |> requireOk "planApplyCold"

    let topLevelIds, nested =
        DocumentColdParse.peelDocumentRootOps rootId ops

    Assert.Equal(1, topLevelIds.Length)
    let parentId = topLevelIds.Head

    let childIds =
        nested
        |> List.tryPick (function
            | Op.Replace(id, _, children) when id = parentId ->
                Some(children |> List.map (fun c -> c.id))
            | _ -> None)

    match childIds with
    | None -> failwith "expected child under parent"
    | Some ids -> Assert.Equal(1, ids.Length)

[<Fact>]
let ``PasteRelativePath classifies as Plain`` () =
    match DocumentFormat.classifyCodec DocumentColdParse.PasteRelativePath with
    | Ok DocumentCodec.Plain -> ()
    | Ok other -> failwith $"expected Plain, got {other}"
    | Error err -> failwith err

[<Fact>]
let ``planApplyCold on empty string yields no top-level peel`` () =
    let rootId, graph = stubRoot "empty.txt"

    let ops =
        DocumentColdParse.planApplyCold
            graph
            rootId
            DocumentColdParse.PasteRelativePath
            ""
        |> requireOk "planApplyCold empty"

    let topLevelIds, _ =
        DocumentColdParse.peelDocumentRootOps rootId ops

    Assert.True(List.isEmpty topLevelIds)

[<Fact>]
let ``planApplyCold rejects oversized text before graph materialization`` () =
    let rootId, graph = stubRoot "large.csv"
    let actualCodeUnits = DocumentParseLimits.maxInputCodeUnits + 1
    let text = String('x', actualCodeUnits)

    match
        DocumentColdParse.planApplyCold
            graph
            rootId
            "large.csv"
            text
    with
    | Ok _ -> Assert.Fail("expected oversized parse to fail")
    | Error err ->
        Assert.Equal(
            DocumentParseLimits.errorForCodeUnits actualCodeUnits,
            err)

/// Mirrors Client UpdatePaste.pasteNodesSelecting after planPasteOps.
let private applySelectModeExternalPaste
    (graph: Graph)
    (parentId: NodeId)
    (selStart: int)
    (selected: ChildNode list)
    (pastedText: string)
    : Result<Graph, string> =
    match DocumentColdParse.planPasteOps pastedText with
    | Error e -> Error e
    | Ok(topLevelIds, nested) ->
        let insertChildren =
            ChildNode.owners topLevelIds

        let parentChildren = Graph.children graph parentId
        let replaceOp =
            ChildListWire.edit
                parentId
                parentChildren
                selStart
                selected.Length
                selStart
                insertChildren

        let change =
            { id = EventId.zero
              submissionId = Guid.NewGuid()
              authority = Authority "Browser"
              commandName = ""
              body = EventBody.Change (nested @ [ replaceOp ]) }

        let state =
            { graph = graph
              eventId = EventId.zero }

        match SpecialNodeTestHelpers.applyChange change state with
        | ApplyResult.Changed s -> Ok s.graph
        | ApplyResult.Unchanged _ -> Error "paste applied as Unchanged"
        | ApplyResult.Invalid(_, msg) -> Error msg

[<Fact>]
let ``live-parent planApplyCold peel is empty when siblings exist`` () =
    let g0 = Graph.create ()
    let parentId = NodeId.New()
    let keepId = NodeId.New()
    let selectedId = NodeId.New()

    let parent =
        Node.Create(
            parentId,
            text = "parent",
            owner = g0.root)

    let keep = Node.Create(keepId, text = "keep", owner = parentId)
    let selected = Node.Create(selectedId, text = "selected", owner = parentId)

    let graph =
        addDetachedMany [ parent; keep; selected ] g0
        |> appendKids g0.root [ ChildNode.owner parentId ]
        |> setChildren
            parentId
            [ ChildNode.owner keepId
              ChildNode.owner selectedId ]

    let pasted = "alpha" + Environment.NewLine + "beta" + Environment.NewLine

    let planned =
        DocumentColdParse.planApplyCold
            graph
            parentId
            DocumentColdParse.PasteRelativePath
            pasted
        |> requireOk "planApplyCold"

    let topLevelIds, _ =
        DocumentColdParse.peelDocumentRootOps parentId planned

    Assert.True(
        topLevelIds.IsEmpty,
        "documents why paste must not cold-plan against the live parent")

[<Fact>]
let ``select-mode external multiline paste keeps non-selected siblings`` () =
    let g0 = Graph.create ()
    let parentId = NodeId.New()
    let keepId = NodeId.New()
    let selectedId = NodeId.New()

    let parent =
        Node.Create(
            parentId,
            text = "parent",
            owner = g0.root)

    let keep = Node.Create(keepId, text = "keep", owner = parentId)
    let selected = Node.Create(selectedId, text = "selected", owner = parentId)

    let graph =
        addDetachedMany [ parent; keep; selected ] g0
        |> appendKids g0.root [ ChildNode.owner parentId ]
        |> setChildren
            parentId
            [ ChildNode.owner keepId
              ChildNode.owner selectedId ]

    let pasted = "alpha" + Environment.NewLine + "beta" + Environment.NewLine
    let selectedChild = ChildNode.owner selectedId

    match
        applySelectModeExternalPaste
            graph
            parentId
            1
            [ selectedChild ]
            pasted
    with
    | Error err -> Assert.Fail($"expected paste apply to succeed: {err}")
    | Ok after ->
        let children = Graph.children after parentId
        let texts =
            children
            |> List.map (fun c -> after.nodes.[c.id].text)

        Assert.Contains("keep", texts)
        Assert.Contains("alpha", texts)
        Assert.Contains("beta", texts)
        Assert.DoesNotContain("selected", texts)
        Assert.Equal(keepId, children.Head.id)

[<Fact>]
let ``planApplyCold md heading emits SetClasses md-head`` () =
    let text = "# Title" + Environment.NewLine + "body" + Environment.NewLine
    let rootId, graph = stubRoot "notes.md"

    let after =
        DocumentColdParse.readArtifactCold "notes.md" text rootId graph
        |> requireOk "readArtifactCold"

    let headId = (Graph.children after rootId).Head.id
    Assert.True(
        CssClass.toList after.nodes.[headId].cssClasses
        |> List.contains "md-head")

    let ops =
        DocumentColdParse.planOpsFromGraphs graph rootId after

    let topLevelIds, nested =
        DocumentColdParse.peelDocumentRootOps rootId ops

    Assert.Equal(2, topLevelIds.Length)
    Assert.Equal(headId, topLevelIds.Head)
    Assert.Empty(Graph.children after headId)

    let headClasses =
        nested
        |> List.tryPick (function
            | Op.SetClasses(id, _, classes) when id = headId ->
                Some(CssClass.toList classes)
            | _ -> None)

    match headClasses with
    | None -> failwith "expected SetClasses for heading node"
    | Some classes -> Assert.Contains("md-head", classes)

let private pasteNested (text: string) =
    match DocumentColdParse.planPasteOps text with
    | Ok(_, nested) -> nested
    | Error err -> failwith $"planPasteOps: {err}"

let private hasClass (name: string) (ops: Op list) =
    ops
    |> List.exists (function
        | Op.SetClasses(_, _, classes) ->
            CssClass.toList classes |> List.contains name
        | _ -> false)

let private newTexts (ops: Op list) =
    ops
    |> List.choose (function
        | Op.NewNode(_, text) -> Some text
        | _ -> None)

[<Fact>]
let ``paste heading uses markdown path`` () =
    let text = "# Title" + Environment.NewLine + "body" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteMarkdownRelativePath,
        DocumentColdParse.pasteRelativePath text)
    let ops = pasteNested text
    Assert.True(hasClass "md-head" ops)
    Assert.Contains("Title", newTexts ops)

[<Fact>]
let ``paste two hash heading with no space uses markdown path`` () =
    let text = "##tight" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteMarkdownRelativePath,
        DocumentColdParse.pasteRelativePath text)
    let ops = pasteNested text
    Assert.True(hasClass "md-head" ops)
    Assert.Contains("tight", newTexts ops)

[<Fact>]
let ``paste blank line then heading uses markdown path`` () =
    let text =
        Environment.NewLine
        + "# Title"
        + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteMarkdownRelativePath,
        DocumentColdParse.pasteRelativePath text)
    Assert.True(hasClass "md-head" (pasteNested text))

[<Fact>]
let ``paste two dash lines uses markdown path`` () =
    let text = "- one" + Environment.NewLine + "- two" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteMarkdownRelativePath,
        DocumentColdParse.pasteRelativePath text)
    let ops = pasteNested text
    Assert.True(hasClass "md-list" ops)
    Assert.Contains("one", newTexts ops)
    Assert.Contains("two", newTexts ops)

[<Fact>]
let ``paste one dash line stays plain`` () =
    let text = "- milk" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteRelativePath,
        DocumentColdParse.pasteRelativePath text)
    let ops = pasteNested text
    Assert.False(hasClass "md-list" ops)
    Assert.Contains("- milk", newTexts ops)

[<Fact>]
let ``paste table line uses markdown path`` () =
    let text = "| a |" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteMarkdownRelativePath,
        DocumentColdParse.pasteRelativePath text)
    let ops = pasteNested text
    Assert.True(hasClass "md-table" ops)
    Assert.Contains("| a |", newTexts ops)

[<Fact>]
let ``paste hash include stays plain`` () =
    let text = "#include <stdio.h>" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteRelativePath,
        DocumentColdParse.pasteRelativePath text)
    let ops = pasteNested text
    Assert.False(hasClass "md-head" ops)
    Assert.Contains("#include <stdio.h>", newTexts ops)

[<Fact>]
let ``paste hash tag stays plain`` () =
    let text = "#tag" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteRelativePath,
        DocumentColdParse.pasteRelativePath text)
    let ops = pasteNested text
    Assert.False(hasClass "md-head" ops)
    Assert.Contains("#tag", newTexts ops)

[<Fact>]
let ``paste of a heading document is one md-head`` () =
    let text =
        "# Document formats"
        + "\n\nLabels: wayfinder:map\n\n## Destination\n\n"
        + "The remaining document formats for Workspace files after the "
        + "current file-model baseline, including XML read/write. "
        + "Recognize pasted markdown as markdown.\n"
    match DocumentColdParse.planPasteOps text with
    | Error err -> failwith $"planPasteOps: {err}"
    | Ok (topLevelIds, nested) ->
        Assert.Equal(3, topLevelIds.Length)
        let rootId = topLevelIds.[0]
        let destId = topLevelIds.[2]
        let textOf id =
            nested
            |> List.tryPick (function
                | Op.NewNode(nid, nodeText) when nid = id -> Some nodeText
                | _ -> None)
        let classesOf id =
            nested
            |> List.tryPick (function
                | Op.SetClasses(nid, _, classes) when nid = id ->
                    Some(CssClass.toList classes)
                | _ -> None)
        Assert.Equal(Some "Document formats", textOf rootId)
        Assert.Equal(Some "Destination", textOf destId)
        match classesOf rootId with
        | None -> failwith "expected md-head on the document heading"
        | Some classes -> Assert.Contains("md-head", classes)
        match classesOf destId with
        | None -> failwith "expected md-head on the Destination heading"
        | Some classes -> Assert.Contains("md-head", classes)
        let rootKids =
            nested
            |> List.tryPick (function
                | Op.Replace(nid, _, kids) when nid = rootId -> Some kids
                | _ -> None)
        Assert.True(rootKids.IsNone || rootKids.Value.IsEmpty)

[<Fact>]
let ``paste sentences only stay plain`` () =
    let text = "Hello there" + Environment.NewLine
    Assert.Equal(
        DocumentColdParse.PasteRelativePath,
        DocumentColdParse.pasteRelativePath text)
    Assert.False(hasClass "md-head" (pasteNested text))
