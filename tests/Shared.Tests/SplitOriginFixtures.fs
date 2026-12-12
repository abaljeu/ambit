module SplitOriginFixtures

open Gambol.Shared
open Gambol.Shared.ViewModel

let private requireOk label r =
    match r with
    | Ok v -> v
    | Error e -> failwith $"{label}: {e}"

let zoomHelloSib () : Graph * SiteMap * NodeId * NodeId * NodeId =
    let g0 = Graph.create ()
    let g1, zoomIds = ModelBuilder.createNodes [ "zoom" ] g0
    let zoomId = zoomIds.[0]
    let g2, childIds = ModelBuilder.createNodes [ "hello"; "sib" ] g1
    let helloId, sibId = childIds.[0], childIds.[1]
    let g3 =
        Graph.replace g2.root 0 [] (ChildNode.owners [ zoomId ]) g2
        |> requireOk "root"
    let graph =
        Graph.replace zoomId 0 [] (ChildNode.owners [ helloId; sibId ]) g3
        |> requireOk "zoom"
    let siteMap, _ = buildSiteMapFrom graph zoomId (Sid 0)
    graph, siteMap, zoomId, helloId, sibId

let middleSplitOps helloId sibId parentId (graph: Graph) suffixId =
    let before = Graph.children graph parentId
    [ Op.NewNode(suffixId, "lo")
      ChildListWire.insertAt parentId before 1 [ ChildNode.owner suffixId ]
      Op.SetText(helloId, "hello", "hel") ]
