module Gambol.Shared.Tests.ImportDocumentTests

open System
open Xunit
open Gambol.Shared
open GraphChildMapHelpers
open ParseApplyHelpers

let private requireOk label result =
    match result with
    | Ok value -> value
    | Error err -> failwith $"{label}: {err}"

let private replaceOps (ops: Op list) : Op list =
    ops
    |> List.choose (function
        | Op.Replace _ as op -> Some op
        | _ -> None)

let private applyChange (graph: Graph) (event: Ev) : Graph =
    let state = { graph = graph; eventId = EventId.zero }

    SpecialNodeTestHelpers.eventOps event
    |> List.fold
        (fun acc op ->
            match acc with
            | Error msg -> Error msg
            | Ok state ->
                match Op.apply op state with
                | ApplyResult.Changed next
                | ApplyResult.Unchanged next -> Ok next
                | ApplyResult.Invalid(_, error) -> Error error)
        (Ok state)
    |> function
        | Ok state -> state.graph
        | Error msg -> failwith msg

[<Fact>]
let ``planParseFile md heading nests sections under the file`` () =
    let text =
        "# Agent Instructions"
        + Environment.NewLine
        + Environment.NewLine
        + "## Workspace Purpose"
        + Environment.NewLine
        + "- item"
        + Environment.NewLine

    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "AGENTS.md",
            name = Filename.create "AGENTS.md",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)
    let graph = Graph.addDetachedNode file graph0

    let ops =
        ImportDocument.planParseFile graph fileId text
        |> requireOk "planParseFile"
    Assert.NotEmpty(replaceOps ops)

    let after = applyGraphOnly graph ops

    let top = Graph.children after fileId
    Assert.Equal(2, top.Length)
    Assert.Equal("Agent Instructions", after.nodes.[top.[0].id].text)
    Assert.Empty(Graph.children after top.[0].id)
    Assert.Equal("Workspace Purpose", after.nodes.[top.[1].id].text)
    Assert.NotEmpty(Graph.children after top.[1].id)

[<Fact>]
let ``planParseFile md heading applies md-head and md-list classes`` () =
    let text = "# section" + Environment.NewLine + "- item" + Environment.NewLine

    let focusId = NodeId.New()
    let graph0 = Graph.create ()
    let file =
        Node.Create(
            focusId,
            text = "notes.md",
            name = Filename.create "notes.md",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)

    let graph = Graph.addDetachedNode file graph0

    let ops =
        ImportDocument.planParseFile graph focusId text
        |> requireOk "planParseFile"

    let after = applyGraphOnly graph ops
    let top = Graph.children after focusId
    Assert.Equal(2, top.Length)
    let sectionId = top.[0].id
    let itemId = top.[1].id
    Assert.Empty(Graph.children after sectionId)

    Assert.True(
        CssClass.toList after.nodes.[sectionId].cssClasses
        |> List.contains "md-head")
    Assert.True(
        CssClass.toList after.nodes.[itemId].cssClasses
        |> List.contains "md-list")

    let written =
        DocumentFormat.writeArtifact after focusId "notes.md" None
        |> requireOk "writeArtifact"

    Assert.Equal(
        "# section"
        + Environment.NewLine
        + Environment.NewLine
        + "- item"
        + Environment.NewLine,
        written)

[<Fact>]
let ``planParseFile md reorder updates child order`` () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let nl = Environment.NewLine
    let orderA = "# Title" + nl + "alpha" + nl + "beta" + nl
    let orderB = "# Title" + nl + "beta" + nl + "alpha" + nl
    let file =
        Node.Create(
            fileId,
            text = "notes.md",
            name = Filename.create "notes.md",
            owner = graph0.root,
            kind = Special File,
            documentState = Current)
    let graph1 = Graph.addDetachedNode file graph0
    let idx = Graph.fileTreeInsertIndex graph1 Graph.rootId
    let graph2 =
        Graph.replace Graph.rootId idx [] [ ChildNode.owner fileId ] graph1
        |> requireOk "root->file"
    let cold =
        MdRead.read orderA fileId graph2
        |> requireOk "cold"
    let graph =
        DocumentFormat.mergeReadResult
            true
            graph2
            {
                DocumentNodesRead.documentRootId = fileId
                DocumentNodesRead.nodes = cold.nodes
                DocumentNodesRead.childMap = cold.childMap
            }
        |> requireOk "merge cold"
    let top = Graph.children graph fileId
    let titleId = top.[0].id
    let alphaId = top.[1].id
    let betaId = top.[2].id
    Assert.Empty(Graph.children graph titleId)

    let ops =
        ImportDocument.planParseFile graph fileId orderB
        |> requireOk "planParseFile"

    Assert.False(List.isEmpty ops, "reorder must produce ops")

    let state0 =
        { graph = graph; eventId = EventId.zero }
    let after =
        match
            SpecialNodeTestHelpers.applyChange
                { id = EventId.zero
                  submissionId = Guid.NewGuid()
                  authority = Authority "Browser"
                  commandName = ""
                  body = EventBody.Change ops }
                state0
        with
        | ApplyResult.Changed s -> s.graph
        | ApplyResult.Unchanged _ -> failwith "expected Changed"
        | ApplyResult.Invalid(_, err) -> failwith err

    Assert.Equal<string list>(
        [ "Title"; "beta"; "alpha" ],
        Graph.children after fileId
        |> List.map (fun c -> after.nodes.[c.id].text))
    Assert.Equal(titleId, (Graph.children after fileId).[0].id)
    Assert.Equal(betaId, (Graph.children after fileId).[1].id)
    Assert.Equal(alphaId, (Graph.children after fileId).[2].id)

[<Fact>]
let ``planParseFile plain keeps id on line text edit`` () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let aId = NodeId.New()
    let bId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "readme.txt",
            name = Filename.create "readme.txt",
            owner = graph0.root,
            kind = Special File,
            documentState = Current)
    let aNode = Node.Create(aId, text = "alpha", owner = fileId)
    let bNode = Node.Create(bId, text = "beta", owner = fileId)
    let graph =
        addDetachedMany [ file; aNode; bNode ] graph0
        |> setChildren
            fileId
            [ ChildNode.owner aId
              ChildNode.owner bId ]

    let ops =
        ImportDocument.planParseFile
            graph
            fileId
            ("ALPHA" + Environment.NewLine + "beta" + Environment.NewLine)
        |> requireOk "planParseFile"

    Assert.False(List.isEmpty ops)

    let after = applyChange graph {
        id = EventId.zero
        submissionId = Guid.NewGuid()
        authority = Authority "Browser"
        commandName = ""
        body = EventBody.Change ops
    }

    Assert.Equal(aId, (Graph.children after fileId).Head.id)
    Assert.Equal("ALPHA", after.nodes.[aId].text)
    Assert.Equal(bId, (Graph.children after fileId).[1].id)
    Assert.Equal(Current, after.nodes.[fileId].documentState.AsEnum)

[<Fact>]
let ``planParseFile blank input marks Unparsed file Current`` () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "readme.txt",
            name = Filename.create "readme.txt",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)

    let graph = Graph.addDetachedNode file graph0

    let ops =
        ImportDocument.planParseFile graph fileId "  \n"
        |> requireOk "planParseFile blank"
    applyParseThenCurrent graph fileId ops |> ignore

[<Fact>]
let ``planParseFile rejects binary image extension`` () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "cat.jpg",
            name = Filename.create "cat.jpg",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)

    let graph = Graph.addDetachedNode file graph0

    match ImportDocument.planParseFile graph fileId "not an image" with
    | Ok _ -> failwith "expected binary parse to fail"
    | Error err -> Assert.Equal(DocumentBinary.parseError, err)

[<Fact>]
let ``planParseFile rejects NUL content on unknown extension`` () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "mystery.bin",
            name = Filename.create "mystery.bin",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)

    let graph = Graph.addDetachedNode file graph0

    let text = "hdr" + string '\000' + "tail"

    match ImportDocument.planParseFile graph fileId text with
    | Ok _ -> failwith "expected binary parse to fail"
    | Error err -> Assert.Equal(DocumentBinary.parseError, err)

[<Fact>]
let ``planParseFile unparsed marks Current`` () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "readme.txt",
            name = Filename.create "readme.txt",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)

    let graph = Graph.addDetachedNode file graph0

    let ops =
        ImportDocument.planParseFile
            graph
            fileId
            ("alpha" + Environment.NewLine)
        |> requireOk "planParseFile"
    let parsed, after = applyParseThenCurrent graph fileId ops
    Assert.False(List.isEmpty (Graph.children parsed fileId))
    Assert.False(List.isEmpty (Graph.children after fileId))

/// After upload/M, File is Unparsed but still owns prior children. Parse must
/// warm-reconcile against that owner (not cold-replan Owners).
[<Fact>]
let ``planParseFile Unparsed with prior children warms and keeps line ids`` () =
    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let aId = NodeId.New()
    let bId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "readme.txt",
            name = Filename.create "readme.txt",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)
    let aNode = Node.Create(aId, text = "alpha", owner = fileId)
    let bNode = Node.Create(bId, text = "beta", owner = fileId)
    let graph =
        addDetachedMany [ file; aNode; bNode ] graph0
        |> setChildren
            fileId
            [ ChildNode.owner aId
              ChildNode.owner bId ]

    let ops =
        ImportDocument.planParseFile
            graph
            fileId
            ("ALPHA" + Environment.NewLine + "beta" + Environment.NewLine)
        |> requireOk "planParseFile"

    let _, after = applyParseThenCurrent graph fileId ops
    Assert.Equal(aId, (Graph.children after fileId).Head.id)
    Assert.Equal("ALPHA", after.nodes.[aId].text)
    Assert.Equal(bId, (Graph.children after fileId).[1].id)
    Assert.Equal("beta", after.nodes.[bId].text)

/// Plain text projection cannot express Owner vs Ref. Warm plain reparse of a
/// file that Owned a URL once and Refs it elsewhere must keep the Ref — not
/// promote both outline hits to Owner (dual-Own → History 400).
[<Fact>]
let ``planParseFile Current warm plain defers matching Ref`` () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        { graph = graph0; eventId = EventId.zero }
    let withWs =
        wsOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            state0
    let noteId, noteOps =
        FileNodeOps.planCreateOwnedFile withWs.graph workspaceId "note.txt"
    let withNote =
        noteOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            withWs
    let sectionAId = NodeId.New()
    let sectionBId = NodeId.New()
    let urlId = NodeId.New()
    let urlText =
        "https://learn.microsoft.com/en-us/windows-hardware/test/hlk/getstarted/step-2--install-client"
    let sectionA =
        Node.Create(sectionAId, text = "SectionA", owner = noteId)
    let sectionB =
        Node.Create(sectionBId, text = "SectionB", owner = noteId)
    let urlNode = Node.Create(urlId, text = urlText, owner = sectionAId)
    let noteNode = withNote.graph.nodes.[noteId]
    let graph =
        addDetachedMany [ sectionA; sectionB; urlNode ] withNote.graph
        |> Graph.addDetachedNode (Node.withDocumentState Current noteNode)
        |> setChildren
            noteId
            [ ChildNode.owner sectionAId
              ChildNode.owner sectionBId ]
        |> setChildren sectionAId [ ChildNode.owner urlId ]
        |> setChildren sectionBId [ ChildNode.reference urlId ]

    // Force warm LCS (not whenUnchanged copy): tweak a non-ref line.
    let editedBody =
        "SectionA!"
        + Environment.NewLine
        + "\t"
        + urlText
        + Environment.NewLine
        + "SectionB"
        + Environment.NewLine
        + "\t"
        + urlText
        + Environment.NewLine

    let ops =
        ImportDocument.planParseFile graph noteId editedBody
        |> requireOk "planParseFile"

    let change =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    let state =
        { graph = graph; eventId = EventId.zero }

    match SpecialNodeTestHelpers.applyChange change state with
    | ApplyResult.Invalid(_, msg) ->
        Assert.True(
            false,
            "warm plain must defer matching Ref; got: " + msg)
    | ApplyResult.Unchanged _ -> failwith "expected Changed"
    | ApplyResult.Changed after ->
        match ChangeValidation.validateOwnership after.graph with
        | Error msg ->
            Assert.True(false, "ownership broken after warm plain: " + msg)
        | Ok () ->
            Assert.Equal("SectionA!", after.graph.nodes.[sectionAId].text)
            Assert.Equal(sectionAId, after.graph.ownerParentByChild.[urlId])
            let underB =
                Graph.children after.graph sectionBId
                |> List.filter (fun c -> c.id = urlId)
            Assert.Equal(1, underB.Length)
            Assert.Equal(Ownership.Ref, underB.Head.ref)
            let ownerEdges =
                after.graph.childMap
                |> Map.toList
                |> List.collect (fun (_, kids) ->
                    kids
                    |> List.filter (fun c ->
                        c.ref = Ownership.Owner && c.id = urlId))
            Assert.Equal(1, ownerEdges.Length)

/// Warm plain must keep a prior Ref to a foreign-owned node (text projection
/// must not promote it to Owner under the parse parent).
[<Fact>]
let ``planParseFile Current warm plain keeps foreign Ref`` () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        { graph = graph0; eventId = EventId.zero }
    let withWs =
        wsOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            state0
    let noteId, noteOps =
        FileNodeOps.planCreateOwnedFile withWs.graph workspaceId "note.txt"
    let withNote =
        noteOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            withWs
    let otherId, otherOps =
        FileNodeOps.planCreateOwnedFile withNote.graph workspaceId "other.txt"
    let withOther =
        otherOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            withNote
    let localId = NodeId.New()
    let foreignId = NodeId.New()
    let urlText = "https://example.com/shared-ref"
    let local = Node.Create(localId, text = "local", owner = noteId)
    let foreign = Node.Create(foreignId, text = urlText, owner = otherId)
    let noteNode = withOther.graph.nodes.[noteId]
    let otherNode = withOther.graph.nodes.[otherId]
    let graph =
        addDetachedMany [ local; foreign ] withOther.graph
        |> Graph.addDetachedNode (Node.withDocumentState Current noteNode)
        |> Graph.addDetachedNode (Node.withDocumentState Current otherNode)
        |> setChildren
            noteId
            [ ChildNode.owner localId
              ChildNode.reference foreignId ]
        |> setChildren otherId [ ChildNode.owner foreignId ]

    let editedBody =
        "local!"
        + Environment.NewLine
        + urlText
        + Environment.NewLine

    let ops =
        ImportDocument.planParseFile graph noteId editedBody
        |> requireOk "planParseFile"

    let change =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    let state =
        { graph = graph; eventId = EventId.zero }

    match SpecialNodeTestHelpers.applyChange change state with
    | ApplyResult.Invalid(_, msg) ->
        Assert.True(false, "warm plain must keep foreign Ref; got: " + msg)
    | ApplyResult.Unchanged _ -> failwith "expected Changed"
    | ApplyResult.Changed after ->
        match ChangeValidation.validateOwnership after.graph with
        | Error msg ->
            Assert.True(false, "ownership broken after keep Ref: " + msg)
        | Ok () ->
            Assert.Equal("local!", after.graph.nodes.[localId].text)
            Assert.Equal(otherId, after.graph.ownerParentByChild.[foreignId])
            let underNote =
                Graph.children after.graph noteId
                |> List.filter (fun c -> c.id = foreignId)
            Assert.Equal(1, underNote.Length)
            Assert.Equal(Ownership.Ref, underNote.Head.ref)

/// Current File Load + desktop-newer Amb body that carets a node already Owned
/// under a sibling File: reuse that Owner; claim no second edge (Owner or Ref)
/// under the parse File. Warm-update content; do not dual-Own.
/// Symptom without fix: History 400 "expected exactly one owner occurrence".
[<Fact>]
let ``planParseFile Current warm Amb reuses foreign owner without Ref`` () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        { graph = graph0; eventId = EventId.zero }
    let withWs =
        wsOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            state0
    let noteId, noteOps =
        FileNodeOps.planCreateOwnedFile withWs.graph workspaceId "note.txt"
    let withNote =
        noteOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            withWs
    let otherId, otherOps =
        FileNodeOps.planCreateOwnedFile withNote.graph workspaceId "other.txt"
    let withOther =
        otherOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            withNote
    let priorId = NodeId.New()
    let foreignId = NodeId.New()
    let prior = Node.Create(priorId, text = "prior", owner = noteId)
    let foreign = Node.Create(foreignId, text = "foreign", owner = otherId)
    let noteNode = withOther.graph.nodes.[noteId]
    let otherNode = withOther.graph.nodes.[otherId]
    let graph =
        addDetachedMany [ prior; foreign ] withOther.graph
        |> Graph.addDetachedNode (Node.withDocumentState Current noteNode)
        |> Graph.addDetachedNode (Node.withDocumentState Current otherNode)
        |> setChildren noteId [ ChildNode.owner priorId ]
        |> setChildren otherId [ ChildNode.owner foreignId ]

    let ambBody =
        "^"
        + AmbDocument.formatStableId foreignId
        + " stolen"
        + Environment.NewLine

    let ops =
        ImportDocument.planParseFile graph noteId ambBody
        |> requireOk "planParseFile"

    let change =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    let state =
        { graph = graph; eventId = EventId.zero }

    match SpecialNodeTestHelpers.applyChange change state with
    | ApplyResult.Invalid(_, msg) ->
        Assert.True(
            false,
            "Current warm Amb must reuse existing owner; got: " + msg)
    | ApplyResult.Unchanged _ -> failwith "expected Changed"
    | ApplyResult.Changed after ->
        match ChangeValidation.validateOwnership after.graph with
        | Error msg -> Assert.True(false, "ownership broken after parse: " + msg)
        | Ok () ->
            let owners =
                after.graph.childMap
                |> Map.toList
                |> List.collect (fun (parentId, kids) ->
                    kids
                    |> List.choose (fun c ->
                        if c.ref = Ownership.Owner && c.id = foreignId then
                            Some parentId
                        else
                            None))
            Assert.Equal(1, owners.Length)
            Assert.Equal(otherId, owners.Head)
            Assert.Equal(Ownership.Owner, (Graph.children after.graph otherId).Head.ref)
            Assert.Equal("stolen", after.graph.nodes.[foreignId].text)
            let underNote =
                Graph.children after.graph noteId
                |> List.filter (fun c -> c.id = foreignId)
            Assert.True(
                List.isEmpty underNote,
                "parse must not claim Owner or Ref under note for foreign-owned node")

/// Current warm reparent within the File overlay: child drops under old parent
/// but is reclaimed as Owner under another overlay parent. Must not Delete→trash
/// then Replace-claim (dual Owner / History 400).
[<Fact>]
let ``planParseFile Current warm overlay reparent does not dual-Own`` () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "life"
    let state0 =
        { graph = graph0; eventId = EventId.zero }
    let applyOps (s: GraphAtEvent) ops =
        ops
        |> List.fold
            (fun st op ->
                match Op.apply op st with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            s
    let withWs = applyOps state0 wsOps
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile
            withWs.graph
            workspaceId
            "reparent.txt"
    let withFile = applyOps withWs fileOps
    let seededGraph =
        (Node.withDocumentState Unparsed withFile.graph.nodes.[fileId])
        |> fun n -> Graph.addDetachedNode n withFile.graph
    let seedBody =
        "Section"
        + Environment.NewLine
        + "\tItem"
        + Environment.NewLine
        + "Other"
        + Environment.NewLine
    let seedOps =
        ImportDocument.planParseFile seededGraph fileId seedBody
        |> requireOk "seed planParseFile"
    let _, seeded = applyParseThenCurrent seededGraph fileId seedOps

    let sectionId = (Graph.children seeded fileId).[0].id
    let otherId = (Graph.children seeded fileId).[1].id
    let itemId = (Graph.children seeded sectionId).Head.id
    // Move Item under Other (same texts → warm Keep ids; overlay reparent).
    let newBody =
        "Section"
        + Environment.NewLine
        + "Other"
        + Environment.NewLine
        + "\tItem"
        + Environment.NewLine
    let ops =
        ImportDocument.planParseFile seeded fileId newBody
        |> requireOk "planParseFile"

    let change =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    let state =
        { graph = seeded; eventId = EventId.zero }

    match SpecialNodeTestHelpers.applyChange change state with
    | ApplyResult.Invalid(_, msg) ->
        Assert.True(
            false,
            "Current warm overlay reparent must apply; got: " + msg)
    | ApplyResult.Unchanged _ -> failwith "expected Changed"
    | ApplyResult.Changed after ->
        match ChangeValidation.validateOwnership after.graph with
        | Error msg ->
            Assert.True(false, "ownership broken after warm reparent: " + msg)
        | Ok () ->
            Assert.Equal(otherId, after.graph.ownerParentByChild.[itemId])
            Assert.True(
                List.isEmpty (Graph.children after.graph sectionId),
                "Section must no longer own Item")
            let underTrash =
                Graph.children after.graph Graph.trashId
                |> List.exists (fun c -> c.id = itemId)
            Assert.False(
                underTrash,
                "reclaimed overlay child must not MoveToTrash")

/// Current warm reparse: prior owned child unmatched by the new artifact must
/// use Delete → TRASH (same as the Delete command), never silent Owner drop.
/// HITL class: Load 400 "owner chain does not reach root" after unmoored Owner.
[<Fact>]
let ``planParseFile Current warm unmatched owned child Deletes to trash`` () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "life"
    let state0 =
        { graph = graph0; eventId = EventId.zero }
    let applyOps (s: GraphAtEvent) ops =
        ops
        |> List.fold
            (fun st op ->
                match Op.apply op st with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            s
    let withWs = applyOps state0 wsOps
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile
            withWs.graph
            workspaceId
            "honda-civic-sale.txt"
    let withFile = applyOps withWs fileOps
    // Seed via parse so warm previousText matches outline ids.
    let seededGraph =
        (Node.withDocumentState Unparsed withFile.graph.nodes.[fileId])
        |> fun n -> Graph.addDetachedNode n withFile.graph
    let seedBody =
        "Listing Draft"
        + Environment.NewLine
        + "Marketplace Description Draft"
        + Environment.NewLine
    let seedOps =
        ImportDocument.planParseFile seededGraph fileId seedBody
        |> requireOk "seed planParseFile"
    let _, seeded = applyParseThenCurrent seededGraph fileId seedOps

    let listingId = (Graph.children seeded fileId).[0].id
    let midId = (Graph.children seeded fileId).[1].id
    // Drop Marketplace sibling; rename Listing. Unmatched mid → Delete→trash.
    let newBody =
        "Listing Draft (ready to post)" + Environment.NewLine
    let ops =
        ImportDocument.planParseFile seeded fileId newBody
        |> requireOk "planParseFile"

    let change =
        { id = EventId.zero
          submissionId = Guid.NewGuid()
          authority = Authority "Browser"
          commandName = ""
          body = EventBody.Change ops }
    let state =
        { graph = seeded; eventId = EventId.zero }

    match SpecialNodeTestHelpers.applyChange change state with
    | ApplyResult.Invalid(_, msg) ->
        Assert.True(
            false,
            "Current warm unmatched must apply; got: " + msg)
    | ApplyResult.Unchanged _ -> failwith "expected Changed"
    | ApplyResult.Changed after ->
        match ChangeValidation.validateOwnership after.graph with
        | Error msg ->
            Assert.True(false, "ownership broken after warm parse: " + msg)
        | Ok () ->
            let underFile = Graph.children after.graph fileId
            Assert.Equal(1, underFile.Length)
            Assert.Equal(
                "Listing Draft (ready to post)",
                after.graph.nodes.[underFile.Head.id].text)
            let rec ownerUnderTrash nodeId =
                match Map.tryFind nodeId after.graph.ownerParentByChild with
                | Some p when p = Graph.trashId -> true
                | Some p -> ownerUnderTrash p
                | None -> false

            // LCS may Keep either sibling in place; the unmatched one must
            // hit Delete → TRASH (never a silent Owner-edge drop).
            Assert.True(
                ownerUnderTrash listingId || ownerUnderTrash midId,
                "unmatched prior owned sibling must Delete to TRASH")
            Assert.True(
                underFile.Head.id = listingId
                || underFile.Head.id = midId,
                "File child should be a rematched prior line id")

/// Baseline: empty Unparsed (first parse) still cold-applies via History.
[<Fact>]
let ``planParseFile Unparsed plain upload body applies via History`` () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let state0 =
        { graph = graph0; eventId = EventId.zero }
    let withWs =
        wsOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            state0
    let noteId, noteOps =
        FileNodeOps.planCreateOwnedFile withWs.graph workspaceId "note.txt"
    let withNote =
        noteOps
        |> List.fold
            (fun s op ->
                match Op.apply op s with
                | ApplyResult.Changed n
                | ApplyResult.Unchanged n -> n
                | ApplyResult.Invalid(_, e) -> failwith e)
            withWs
    let graph =
        Graph.addDetachedNode
            (Node.withDocumentState Unparsed withNote.graph.nodes.[noteId])
            withNote.graph

    let ops =
        ImportDocument.planParseFile graph noteId ("NEW-EDIT" + Environment.NewLine)
        |> requireOk "planParseFile"

    applyParseThenCurrent graph noteId ops |> ignore

let private applyOpsState (s: GraphAtEvent) (ops: Op list) : GraphAtEvent =
    ops
    |> List.fold
        (fun st op ->
            match Op.apply op st with
            | ApplyResult.Changed n
            | ApplyResult.Unchanged n -> n
            | ApplyResult.Invalid(_, e) -> failwith e)
        s

/// Seed workspace + Unparsed parse target + two parents that dual-Own an
/// unrelated child (graph-invalid; not part of the parse File overlay).
let private graphWithUnrelatedDualOwner () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let withWs =
        applyOpsState
            { graph = graph0; eventId = EventId.zero }
            wsOps
    let parseFileId, parseOps =
        FileNodeOps.planCreateOwnedFile withWs.graph workspaceId "target.txt"
    let withParse = applyOpsState withWs parseOps
    let otherAId, otherAOps =
        FileNodeOps.planCreateOwnedFile withParse.graph workspaceId "a.txt"
    let withA = applyOpsState withParse otherAOps
    let otherBId, otherBOps =
        FileNodeOps.planCreateOwnedFile withA.graph workspaceId "b.txt"
    let withB = applyOpsState withA otherBOps
    let victimId = NodeId.New()
    let victim = Node.Create(victimId, text = "victim", owner = otherAId)
    let aNode = withB.graph.nodes.[otherAId]
    let bNode = withB.graph.nodes.[otherBId]
    let parseNode = withB.graph.nodes.[parseFileId]
    let graph =
        Graph.addDetachedNode victim withB.graph
        |> Graph.addDetachedNode (Node.withDocumentState Current aNode)
        |> Graph.addDetachedNode (Node.withDocumentState Current bNode)
        |> Graph.addDetachedNode (Node.withDocumentState Unparsed parseNode)
        |> setChildren otherAId [ ChildNode.owner victimId ]
        |> setChildren otherBId [ ChildNode.owner victimId ]
    parseFileId, victimId, graph

/// Pre-existing dual-Owner elsewhere must not block Parse of a different File.
[<Fact>]
let ``planParseFile succeeds despite unrelated dual-Owner on graph`` () =
    let parseFileId, victimId, graph = graphWithUnrelatedDualOwner ()
    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> Assert.True(false, "seed graph must be ownership-invalid")
    | Error (msg, nodeId) ->
        Assert.Contains("expected exactly one owner occurrence", msg)
        Assert.Equal(victimId, nodeId)

    let body = "hello from parse" + Environment.NewLine
    let ops =
        ImportDocument.planParseFile graph parseFileId body
        |> requireOk "planParseFile"
    applyParseThenCurrent graph parseFileId ops |> ignore

/// Dual-Owner of the File being parsed does not block applyChange: Replace parent
/// is not ownership-scoped; only Owner-edge-touched child ids are. Global validate
/// still sees the dual-Owner seed.
[<Fact>]
let ``planParseFile succeeds when parse File itself has dual Owner`` () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let withWs =
        applyOpsState
            { graph = graph0; eventId = EventId.zero }
            wsOps
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile withWs.graph workspaceId "dual.txt"
    let withFile = applyOpsState withWs fileOps
    let otherId, otherOps =
        FileNodeOps.planCreateOwnedFile withFile.graph workspaceId "host.txt"
    let withOther = applyOpsState withFile otherOps
    // Second Owner edge to the same File (invalid; Insert pick uses Ref instead).
    let file = withOther.graph.nodes.[fileId]
    let hostKids = Graph.children withOther.graph otherId
    let graph =
        Graph.addDetachedNode (Node.withDocumentState Unparsed file) withOther.graph
        |> setChildren otherId (hostKids @ [ ChildNode.owner fileId ])

    match ChangeValidation.validateOwnershipLocated graph with
    | Ok () -> Assert.True(false, "seed must be dual-Owner invalid")
    | Error (msg, _) ->
        Assert.Contains("expected exactly one owner occurrence", msg)

    let ops =
        ImportDocument.planParseFile
            graph
            fileId
            ("line" + Environment.NewLine)
        |> requireOk "planParseFile"
    applyParseThenCurrent graph fileId ops |> ignore

let private markDocumentCurrent id (state: GraphAtEvent) =
    let graph =
        Graph.setParseState id ParseState.Parsed state.graph
        |> requireOk "mark current"
    { state with graph = graph }

let private unparsedFileAfterInsertRef () =
    let graph0 = Graph.create ()
    let workspaceId, wsOps = FileNodeOps.planCreateWorkspace graph0 "home"
    let withWs =
        applyOpsState { graph = graph0; eventId = EventId.zero } wsOps
        |> markDocumentCurrent workspaceId
    let fileId, fileOps =
        FileNodeOps.planCreateOwnedFile withWs.graph workspaceId "refed.txt"
    let withFile = applyOpsState withWs fileOps
    let hostId, hostOps =
        FileNodeOps.planCreateOwnedFile withFile.graph workspaceId "host.txt"
    let withHost =
        applyOpsState withFile hostOps
        |> markDocumentCurrent hostId
    let insert =
        { parentId = hostId
          index = (Graph.children withHost.graph hostId).Length }
    let withRef =
        FileNodeOps.planInsertFileRefAtFocus insert fileId withHost.graph
        |> applyOpsState withHost
    let graph =
        (Node.withDocumentState Unparsed withRef.graph.nodes.[fileId])
        |> fun n -> Graph.addDetachedNode n withRef.graph
    graph, fileId

/// Insert Ref (valid) + Unparsed File parse → Current; Ref is not a second Owner.
[<Fact>]
let ``planParseFile after Insert Ref reaches Current`` () =
    let graph, fileId = unparsedFileAfterInsertRef ()

    match ChangeValidation.validateOwnershipLocated graph with
    | Error (msg, _) ->
        Assert.True(false, "Insert Ref must keep graph valid: " + msg)
    | Ok () -> ()

    let ops =
        ImportDocument.planParseFile
            graph
            fileId
            ("parsed" + Environment.NewLine)
        |> requireOk "planParseFile"
    applyParseThenCurrent graph fileId ops |> ignore

[<Fact>]
let ``second planParseFile of a carrier table applies`` () =
    let nl = Environment.NewLine
    let text =
        "| first | second | third |" + nl
        + "|-----|------|-----|" + nl
        + "|first | second | third |" + nl

    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "table.md",
            name = Filename.create "table.md",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)
    let graph = Graph.addDetachedNode file graph0

    let first =
        ImportDocument.planParseFile graph fileId text
        |> requireOk "planParseFile"
    let parsed = applyGraphOnly graph first
    let carrierId = (Graph.children parsed fileId).Head.id
    let headerId = (Graph.children parsed carrierId).Head.id
    Assert.Equal("", parsed.nodes.[carrierId].text)
    Assert.Equal("| first | second | third |", parsed.nodes.[headerId].text)

    let second =
        ImportDocument.planParseFile parsed fileId text
        |> requireOk "planParseFile"
    let again = applyGraphOnly parsed second

    Assert.Equal(carrierId, (Graph.children again fileId).Head.id)
    Assert.Equal("", again.nodes.[carrierId].text)
    Assert.Equal(headerId, (Graph.children again carrierId).Head.id)
    Assert.Equal("| first | second | third |", again.nodes.[headerId].text)

[<Fact>]
let ``second planParseFile of h1 followed by carrier table applies`` () =
    let nl = Environment.NewLine
    let text = "# H" + nl + "| a |" + nl + "|---|" + nl
    let edited = "# H" + nl + "| b |" + nl + "|---|" + nl

    let graph0 = Graph.create ()
    let fileId = NodeId.New()
    let file =
        Node.Create(
            fileId,
            text = "table-h1.md",
            name = Filename.create "table-h1.md",
            owner = graph0.root,
            kind = Special File,
            documentState = Unparsed)
    let graph = Graph.addDetachedNode file graph0

    let first =
        ImportDocument.planParseFile graph fileId text
        |> requireOk "planParseFile first"
    let parsed = applyGraphOnly graph first
    let top = Graph.children parsed fileId
    Assert.Equal(2, top.Length)
    let headId = top.[0].id
    let carrierId = top.[1].id
    let headerId = (Graph.children parsed carrierId).Head.id
    Assert.Equal("H", parsed.nodes.[headId].text)
    Assert.Empty(Graph.children parsed headId)
    Assert.Equal("", parsed.nodes.[carrierId].text)
    Assert.Equal("| a |", parsed.nodes.[headerId].text)

    let second =
        ImportDocument.planParseFile parsed fileId text
        |> requireOk "planParseFile second"
    let again = applyGraphOnly parsed second
    let topAgain = Graph.children again fileId
    Assert.Equal(headId, topAgain.[0].id)
    Assert.Empty(Graph.children again headId)
    Assert.Equal(carrierId, topAgain.[1].id)
    Assert.Equal(headerId, (Graph.children again carrierId).Head.id)

    let third =
        ImportDocument.planParseFile again fileId edited
        |> requireOk "planParseFile edited"
    let changed = applyGraphOnly again third
    let topChanged = Graph.children changed fileId
    Assert.Equal(headId, topChanged.[0].id)
    Assert.Empty(Graph.children changed headId)
    Assert.Equal(carrierId, topChanged.[1].id)
    Assert.Equal(headerId, (Graph.children changed carrierId).Head.id)
    Assert.Equal("| b |", changed.nodes.[headerId].text)
