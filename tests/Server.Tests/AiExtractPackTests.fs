module Gambol.Server.Tests.AiExtractPackTests

open System
open System.Xml.Linq
open Xunit
open Gambol.Shared
open Gambol.Server

let private owned = ChildNode.owners

let private requireOk label r =
    match r with
    | Ok v -> v
    | Error e -> failwith $"{label}: {e}"

let private parseXml text = XElement.Parse text

let private classList (el: XElement) =
    match el.Attribute(XName.Get "class") with
    | null -> []
    | attr ->
        attr.Value.Split(
            [| ' ' |],
            StringSplitOptions.RemoveEmptyEntries)
        |> Array.toList

let private ownText (el: XElement) =
    el.Nodes()
    |> Seq.choose (function
        | :? XText as t -> Some t.Value
        | _ -> None)
    |> String.concat ""

let private findByOwnText (root: XElement) (text: string) =
    seq {
        yield root
        yield! root.Descendants()
    }
    |> Seq.tryFind (fun el -> ownText el = text)

let private zoomWithChild childText =
    let zoomId = NodeId.New()
    let childId = NodeId.New()
    let child = Node.Create(childId, text = childText)
    let zoom = Node.Create(zoomId, text = "zoom")
    let graph =
        Graph.fromExtracted
            zoomId
            (Map.ofList [ zoomId, zoom; childId, child ])
            (Map.ofList
                [ zoomId, owned [ childId ]
                  childId, [] ])
    graph, zoomId, childId

[<Fact>]
let ``pack string is XML with node elements`` () =
    let graph, zoomId, childId = zoomWithChild "visible"
    let text =
        AiExtractPack.packExtract graph zoomId childId
        |> requireOk "pack"
    let root = parseXml text
    Assert.Equal("node", root.Name.LocalName)
    Assert.Equal("zoom", ownText root)
    Assert.Contains("visible", text)

[<Fact>]
let ``Focus node element carries prompt class`` () =
    let graph, zoomId, childId = zoomWithChild "visible"
    let text =
        AiExtractPack.packExtract graph zoomId childId
        |> requireOk "pack"
    let root = parseXml text
    let focusEl = findByOwnText root "visible"
    Assert.True(focusEl.IsSome)
    Assert.Contains(AiExtractPack.PromptClass, classList focusEl.Value)
    Assert.DoesNotContain(AiExtractPack.PromptClass, classList root)

[<Fact>]
let ``Zoom Focus marks the Zoom root element`` () =
    let graph, zoomId, _ = zoomWithChild "visible"
    let text =
        AiExtractPack.packExtract graph zoomId zoomId
        |> requireOk "pack"
    let root = parseXml text
    Assert.Contains(AiExtractPack.PromptClass, classList root)

[<Fact>]
let ``existing cssClasses stay on the Focus copy`` () =
    let zoomId = NodeId.New()
    let focusId = NodeId.New()
    let prior = CssClass.ofList [ "h1" ]
    let focus =
        Node.Create(
            focusId,
            text = "prompt",
            cssClasses = prior)
    let zoom = Node.Create(zoomId, text = "zoom")
    let graph =
        Graph.fromExtracted
            zoomId
            (Map.ofList [ zoomId, zoom; focusId, focus ])
            (Map.ofList
                [ zoomId, owned [ focusId ]
                  focusId, [] ])
    let text =
        AiExtractPack.packExtract graph zoomId focusId
        |> requireOk "pack"
    let focusEl = findByOwnText (parseXml text) "prompt"
    Assert.True(focusEl.IsSome)
    Assert.Contains("h1", classList focusEl.Value)
    Assert.Contains(AiExtractPack.PromptClass, classList focusEl.Value)
    Assert.Equal(prior, graph.nodes.[focusId].cssClasses)
    Assert.False(
        CssClass.contains AiExtractPack.PromptClass
            graph.nodes.[focusId].cssClasses)

[<Fact>]
let ``original graph node cssClasses stay unchanged`` () =
    let graph, zoomId, childId = zoomWithChild "visible"
    let before = graph.nodes.[childId].cssClasses
    let marked =
        graph
        |> Graph.withFocus (Some childId)
        |> AiExtractPack.markFocus
    AiExtractPack.packExtract graph zoomId childId
    |> requireOk "pack"
    |> ignore
    Assert.Equal(before, graph.nodes.[childId].cssClasses)
    Assert.False(
        CssClass.contains AiExtractPack.PromptClass
            graph.nodes.[childId].cssClasses)
    Assert.True(
        CssClass.contains AiExtractPack.PromptClass
            marked.nodes.[childId].cssClasses)

[<Fact>]
let ``node text is XML-escaped`` () =
    let graph, zoomId, childId = zoomWithChild "a <b> & c"
    let text =
        AiExtractPack.packExtract graph zoomId childId
        |> requireOk "pack"
    Assert.Contains("&lt;b&gt;", text)
    Assert.Contains("&amp;", text)
    let focusEl = findByOwnText (parseXml text) "a <b> & c"
    Assert.True(focusEl.IsSome)

[<Fact>]
let ``walk recurses present Ref and omits missing ids`` () =
    let zoomId = NodeId.New()
    let holderId = NodeId.New()
    let sharedId = NodeId.New()
    let leafId = NodeId.New()
    let missingId = NodeId.New()
    let leaf = Node.Create(leafId, text = "ref-leaf")
    let shared = Node.Create(sharedId, text = "shared-body")
    let holder = Node.Create(holderId, text = "holder")
    let zoom = Node.Create(zoomId, text = "zoom")
    let graph =
        Graph.fromExtracted
            zoomId
            (Map.ofList
                [ zoomId, zoom
                  holderId, holder
                  sharedId, shared
                  leafId, leaf ])
            (Map.ofList
                [ zoomId, owned [ holderId ]
                  holderId,
                    [ ChildNode.reference sharedId
                      ChildNode.owner missingId ]
                  sharedId, owned [ leafId ]
                  leafId, [] ])
    let text =
        AiExtractPack.packExtract graph zoomId holderId
        |> requireOk "pack"
    Assert.Contains("shared-body", text)
    Assert.Contains("ref-leaf", text)
    Assert.DoesNotContain(missingId.Value.ToString(), text)

[<Fact>]
let ``pack omits a folded child's descendants and keeps an expanded child's`` () =
    let zoomId = NodeId.New()
    let expandedId = NodeId.New()
    let expandedChildId = NodeId.New()
    let foldedId = NodeId.New()
    let foldedChildId = NodeId.New()
    let graph =
        Graph.fromExtracted
            zoomId
            (Map.ofList
                [ zoomId, Node.Create(zoomId, text = "zoom-root")
                  expandedId, Node.Create(expandedId, text = "expanded-row")
                  expandedChildId,
                    Node.Create(expandedChildId, text = "expanded-child")
                  foldedId, Node.Create(foldedId, text = "folded-row")
                  foldedChildId,
                    Node.Create(foldedChildId, text = "folded-child") ])
            (Map.ofList
                [ zoomId, owned [ expandedId; foldedId ]
                  expandedId, owned [ expandedChildId ]
                  expandedChildId, []
                  foldedId, owned [ foldedChildId ]
                  foldedChildId, [] ])
    let start : ActorStart =
        { zoomId = zoomId
          focusId = zoomId
          runDefinitionId = zoomId
          graphIds = [ zoomId; expandedId; expandedChildId; foldedId ]
          eventId = EventId.zero }
    let cut = CoreActorPool.actorGraphFrom graph start
    let text =
        AiExtractPack.packExtract cut start.zoomId start.focusId
        |> requireOk "pack"
    Assert.Contains("expanded-child", text)
    Assert.Contains("folded-row", text)
    Assert.DoesNotContain("folded-child", text)
    Assert.True(Map.containsKey foldedChildId graph.nodes)

[<Fact>]
let ``pack does not persist a file path`` () =
    let graph, zoomId, childId = zoomWithChild "visible"
    let text =
        AiExtractPack.packExtract graph zoomId childId
        |> requireOk "pack"
    match DocumentPartition.artifactFileRelative graph zoomId with
    | None -> ()
    | Some path -> Assert.DoesNotContain(path, text)
    Assert.DoesNotContain("[Focus]", text)

[<Fact>]
let ``writePresent sleeps between two children`` () =
    let zoomId = NodeId.New()
    let firstId = NodeId.New()
    let secondId = NodeId.New()
    let graph =
        Graph.fromExtracted
            zoomId
            (Map.ofList
                [ zoomId, Node.Create(zoomId, text = "zoom")
                  firstId, Node.Create(firstId, text = "first")
                  secondId, Node.Create(secondId, text = "second") ])
            (Map.ofList
                [ zoomId, owned [ firstId; secondId ]
                  firstId, []
                  secondId, [] ])
    let steps = ResizeArray<string>()
    let walk : AiExtractPack.ExtractWalk =
        { tryFindNode =
            fun id ->
                Map.tryFind id graph.nodes
                |> Option.map (fun node ->
                    steps.Add($"visit:{node.text}")
                    node)
          afterSlice = fun () -> steps.Add "pace" }
    let actual =
        AiExtractPack.writeWith walk graph zoomId
        |> requireOk "paced write"
    let baseline =
        AiExtractPack.writeWithPace ignore graph zoomId
        |> requireOk "baseline write"
    Assert.Equal<string list>(
        [ "visit:zoom"; "visit:first"; "pace"; "visit:second"; "pace" ],
        steps |> Seq.toList)
    Assert.Equal(baseline, actual)
