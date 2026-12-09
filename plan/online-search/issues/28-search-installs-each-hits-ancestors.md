# 28 — Search installs each hit's ancestors
**Status**: refactor
One job: A person who picks a found node in the Find dialog gets that node as the zoom root, and that node's ancestors stay Resident after the dialog closes. The Find search adds each hit's ancestor chain to the residency with the found nodes. The reason is item 4 **Want-fulfillment** in [Search spec](../spec.md): hit Headers ride the Want answer `nodes` list, and this ticket adds each ancestor Header on that same list.

Type: coding
Blockers: none

## Inputs

### Working

[x] `installWantAnswer` in `src/Shared/ResidentProjection.fs` has the signature `Map<NodeId, ChildNode list> -> Node list -> Graph -> Result<Graph, string>`.
[x] `SearchActor.reply` in `src/Server/SearchActor.fs` has the signature `(unit -> Graph) -> SearchPicture.Request -> SearchPicture.Reply`.
[x] `SearchActor.oneReply` in `src/Server/SearchActor.fs` has the signature `Walk -> SearchPicture.Reply`. `Walk` carries `text`, `zoomRoot`, `graph`, `matchKey`, and `count`.
[x] `SearchActor.hitIds` in `src/Server/SearchActor.fs` is private. It calls `ViewModelSearch.startSearch`, `ViewModelSearch.withResultCap`, and `ViewModelSearch.takeResults`, then maps each row to `hit.nodeId`.
[x] `SearchActor.reply` returns `oneReply`. `oneReply` sets `ids` to `hitIds`.
[x] `Api.searchReply` in `src/Server/Api.fs` has the signature `SearchActorDoor -> SearchPicture.Request -> GraphAtEvent -> Async<IResult>`. `Api.postSearch` in the same file calls `searchReply`.
[x] `SearchPicture.encodeReplyWithNodes` in `src/Shared/SearchPicture.fs` has the signature `Reply -> Node list -> Encode`. `SearchPicture.decodeWantNodes` in the same file is a `Decoder<Node list>` for the reply `nodes` field.
[x] `SearchDialog.installCarried` in `src/Client/SearchDialog.fs` is private. It has the signature `Node list -> VM -> VM`. It calls `ResidentProjection.installWantAnswer` with `Map.empty`, the carried Header list, and `model.graph`.
[x] `SearchDialog.applyServerReply` in `src/Client/SearchDialog.fs` has the signature `int -> SearchPicture.Reply -> Node list -> VM -> VM * Effect list`. It calls `installCarried`, then `SearchPicture.keepReplyExcluding`, then updates `SearchDialogState.serverHitIds`.
[x] `wantNodes` in `src/Client/SearchPictureClient.fs` is private. It decodes `SearchPicture.decodeWantNodes` from the HTTP body. `onBody` in the same file dispatches `applyServerReply` with that list. `SearchPictureClient.runSearch` posts to `/{file}/search`.
[x] `ViewModelSearch.searchPickSetRoot` in `src/Shared/ViewModelSearch.fs` has the signature `NodeSearchResult -> VM -> VM * Effect list`. It sets `zoomRoot`, `zoomIngress`, `siteMap`, `nextSiteId`, `selectedNodes`, and `mode` to `Selecting`.
[x] `findRootOp` in `src/Client/UpdateOps.fs` calls `SearchDialog.openSearchDialogWithOnPick` with `"Find"` and `ViewModelSearch.searchPickSetRoot`.
[x] `SearchDialog.runSearchSelectionOp` in `src/Client/SearchDialog.fs` stores `s.returnTo` on the model, calls `resetSearchResults`, then calls `s.onPick hit` with that model. `findRootOp` stored `ViewModelSearch.searchPickSetRoot` as `onPick`.
[x] `SearchDialog.closeSearchDialogOp` in `src/Client/SearchDialog.fs` calls `rememberSearchQuery`, `resetSearchResults`, and returns `{ model with mode = s.returnTo }` with effect `CancelSearchQuietGap`. It leaves `model.graph` as it is.
[x] `resetSearchResults` in `src/Client/SearchDialog.fs` sets `searchCache` to `None`. It leaves the residency Graph as it is.
[x] `searchPickSetRoot` reads `GraphChildren.get` for children. `GraphChildren.get` returns `[]` when the `childMap` key is absent. For that empty list it calls `Graph.tryFindParentAndIndex` in `src/Shared/GraphOps.fs`, which delegates to `GraphQuery.tryFindParentAndIndex`. That function reads `graph.parentByChild`. A missing parent yields the hit id as `zoomRoot`.
[x] `Api.searchReply` builds the Want answer `nodes` list with `answer.ids |> List.choose (fun id -> Map.tryFind id state.graph.nodes)`. An ancestor Header is on that list only when the ancestor id is in `answer.ids`.
[x] `answer.ids` come from `SearchActor.reply`, which returns `SearchActor.oneReply` with `ids = hitIds walk`.
[x] `Graph` in `src/Shared/Model.fs` stores children in `childMap`. `parentByChild` and `ownerParentByChild` are derived indexes. The comment on `parentByChild` names the structural parent and index.
[x] `Graph.fromNodes` in `src/Shared/GraphBuild.fs` has the signature `NodeId -> Map<NodeId, Node> -> Map<NodeId, ChildNode list> -> Graph`. `buildParentMaps` fills `parentByChild` and `ownerParentByChild` from `childMap`.
[x] `installWantAnswer` merges each `nodes` Header into `graph.nodes`, merges `edges` into `childMap`, then calls `Graph.fromNodes graph.root mergedNodes mergedChildMap`.
[x] `SearchDialog.installCarried` passes `Map.empty` for edges. A Header installed that way adds no `childMap` key. `Graph.fromNodes` adds a `parentByChild` entry for that id only when an edge already lists it.
[x] `ResidentProjection.ownerAncestorIds` in `src/Shared/ResidentProjection.fs` is private. It walks `graph.ownerParentByChild` from a start id toward the root and returns owner-ancestor ids.
[x] `UpdatePaste.ancestorIds` in `src/Client/UpdatePaste.fs` is private. It walks `Graph.tryFindParentAndIndex` from a node toward the root and returns structural parent ids. The start id stays off that list.
[x] `GraphQuery.tryFindParentAndIndex` in `src/Shared/GraphQuery.fs` has the signature `NodeId -> Graph -> (NodeId * int) option`. It is one parent step.
[x] `GraphQuery.enclosing` in `src/Shared/GraphQuery.fs` walks `ownerParentByChild` for an owner-chain query.
[x] `Api.postSearch` is the only caller of `Api.searchReply` in `src/Server/Api.fs`.
[x] `SearchActor.reply` is called from `Api.searchReply` and from tests in `tests/Server.Tests/SearchActorTests.fs`.
[x] `SearchActor.oneReply` is called from `SearchActor.reply`.
[x] `SearchPicture.encodeReplyWithNodes` is called from `Api.searchReply`.
[x] `SearchDialog.applyServerReply` is called from `SearchPictureClient.onBody` and from `tests/Server.Tests/SearchDialogTests.fs`.
[x] `SearchDialog.installCarried` is called from `SearchDialog.applyServerReply`.
[x] `ResidentProjection.installWantAnswer` is called from `SearchDialog.installCarried`, from `SyncLogic.graphAfterWant` in `src/Shared/SyncLogic.fs`, and from tests in `tests/Shared.Tests/WantTests.fs` and `tests/Shared.Tests/SyncLogicTests.fs`.
[x] ``dialog appends a server hit that was not resident`` in `tests/Server.Tests/SearchDialogTests.fs` calls `SearchDialog.applyServerReply` with a reply id list and a carried Header list, then asserts `SearchDialog.currentSearchResults` lists the client hit and the server-only hit.
[x] ``same text adds server hits and an empty reply keeps local rows`` in `tests/Server.Tests/SearchDialogTests.fs` calls `SearchDialog.applyServerReply` and reads `SearchDialog.currentSearchResults` after an empty reply.
[x] ``server search returns the hits and their Want nodes`` in `tests/Server.Tests/SearchActorTests.fs` posts to `POST /ambit/search` and asserts the reply `ids` and the decoded `nodes` Header for the hit child.
[x] ``reply walks from the request start`` in `tests/Server.Tests/SearchActorTests.fs` calls `SearchActor.reply` with `request.startId` set to the zoom node and asserts hit order.
[x] ``searchPickSetRoot leaf fallback zooms parent and selects target`` in `tests/Shared.Tests/ViewModelTests.fs` calls `ViewModelSearch.searchPickSetRoot` and asserts `zoomRoot` is the parent when the hit has no children.
[x] ``searchPickSetRoot with children zooms target and selects first child`` in `tests/Shared.Tests/ViewModelTests.fs` calls `ViewModelSearch.searchPickSetRoot` and asserts `zoomRoot` is the hit when it has children.
[x] ``searchPickSetRoot reframes outside prior zoom when hit is not under zoom root`` in `tests/Shared.Tests/ViewModelTests.fs` calls `ViewModelSearch.searchPickSetRoot` on a graph built with a full parent chain already Resident.
[x] `UpdatePaste.ancestorIds` in `src/Client/UpdatePaste.fs` already walks each structural parent from a node id with `Graph.tryFindParentAndIndex`. That walk is the copy-from for the ancestor-chain helper. The server Graph has the parent edges. The client residency Graph does not gain those edges from a Header-only install.

### Reference

[x] Item 4 **Want-fulfillment** and item 2 **Append** in the Search spec named in the One job line. Hit Headers ride the Want answer `nodes` list. The client adds those nodes to the residency Graph and then lists the hits.
[x] [23 — Server search works](23-server-search-works.md) is done. The Server returns Find hit Headers on the Want answer `nodes` list. The client adds those Headers to the residency Graph.
[x] [26 — Resumed typing finds server hits locally](26-resumed-typing-finds-server-hits-locally.md) is defined. That ticket records the same rule: an ancestor Header is on the Want answer `nodes` list only when that ancestor id is itself a hit. Blockers on this ticket stay none.
[x] Alan, 2026-12-08. Two ways put a hit's ancestors on the client. The search adds each hit's ancestor chain to the residency with the found nodes. A pick fetches that chain only for the chosen hit.
[x] This ticket takes the search add. The search add carries an ancestor Header for every hit, including a hit the person does not pick. The ancestors are Resident before the pick, so they stay Resident when the dialog closes. The pick fetch starts at the pick, so those ancestors are absent when the dialog closes and the zoom root changes.
[x] The cap of 200 counts hits. Ancestor Headers are not hits. `answer.ids` stays the hit ids from `SearchActor.hitIds`.
[x] [Size limit](../../context/size-limit.md) allows 8 source files and 4 tests.
[x] [Want nodes for hits](../../doc/current/want-nodes.md). Hit Headers ride the existing Want answer `nodes` list. There is no new package. `installWantAnswer` merges `nodes` and `childMap`. The result adds no `childMap` key only to carry a hit Header.

## Do not load

[ ] A fetch of the ancestor chain on pick. The Reference tradeoff names that option. This ticket adds the chain in the search reply.
[ ] A new reply field. Ancestor Headers stay on the Want answer `nodes` list.
[ ] A `childMap` key added only to carry a Header. Want nodes for hits keeps that key off this reply.
[ ] The zoom rule in `searchPickSetRoot`. [Search zoom select](../../search-zoom-select/project.md) owns zoom framing on a Find pick.
[ ] The residency list after a changed search text. 26 — Resumed typing finds server hits locally owns that list.
[ ] The query expression and a Run line.
[ ] File search.
[ ] `plan/online-search/reports/`.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Expand: add ``search reply nodes list includes a non-hit ancestor Header`` in `tests/Server.Tests/SearchActorTests.fs`. The server Graph has a root, a middle parent, and a hit. The search text matches the hit. The middle parent is not a hit and is not the graph root. The test posts the search and reads the reply. `ids` contains the hit and omits the middle parent. The Want answer `nodes` list contains the middle parent's Header.
3. [x] Change: add `ancestorIds` in `src/Shared/GraphQuery.fs`. The copy-from is `UpdatePaste.ancestorIds`. The signature is `NodeId -> Graph -> NodeId list`. The walk calls `tryFindParentAndIndex` and collects each parent id. The start id stays off the list. The walk stops when `tryFindParentAndIndex` returns `None`.
4. [x] Change: `Api.searchReply` in `src/Server/Api.fs` builds the Want answer `nodes` list from `answer.ids` plus `GraphQuery.ancestorIds` of each hit on `state.graph`. One id once. `List.choose` with `Map.tryFind` on `state.graph.nodes` supplies the Headers. `encodeReplyWithNodes` gets that list. `answer.ids` stays the hit ids.
5. [x] Expand: add ``applyServerReply installs ancestor Headers on the residency Graph`` in `tests/Server.Tests/SearchDialogTests.fs`. The carried list has the hit Header and a middle parent Header. The middle parent id is not in the reply `ids`. The residency Graph lacks that parent before the call. After `SearchDialog.applyServerReply`, `model.graph.nodes` contains that parent Header.
6. [x] Expand: add ``pick after server hit keeps ancestor Headers Resident when dialog closes`` in `tests/Server.Tests/SearchDialogTests.fs`. The setup matches step 5. The hit has no `childMap` key and no `parentByChild` entry. `SearchDialog.runSearchSelectionOp` picks that hit with `ViewModelSearch.searchPickSetRoot`. The returned model has `zoomRoot` equal to the hit id, the mode left by `s.returnTo`, and the middle parent Header still in `model.graph.nodes`.

## Outputs

[x] `src/Shared/GraphQuery.fs` adds `ancestorIds`.
[x] `src/Server/Api.fs` changes `searchReply` so the Want answer `nodes` list carries each hit Header and each ancestor Header.
[x] That source list is 2 files. The size limit in Reference names 8.
[x] `tests/Server.Tests/SearchActorTests.fs` adds ``search reply nodes list includes a non-hit ancestor Header``.
[x] `tests/Server.Tests/SearchDialogTests.fs` adds ``applyServerReply installs ancestor Headers on the residency Graph``.
[x] `tests/Server.Tests/SearchDialogTests.fs` adds ``pick after server hit keeps ancestor Headers Resident when dialog closes``.
[x] That test list is 3 tests. The size limit in Reference names 4.
[x] ``search reply nodes list includes a non-hit ancestor Header`` in `tests/Server.Tests/SearchActorTests.fs`. Seam: `POST /ambit/search`. `SearchPicture.decodeReply` reads `ids`. `SearchPicture.decodeWantNodes` reads the Want answer `nodes` list. The middle parent Header is on `nodes` and that parent id is off `ids`.
[x] ``applyServerReply installs ancestor Headers on the residency Graph`` in `tests/Server.Tests/SearchDialogTests.fs`. Seam: `SearchDialog.applyServerReply`. The returned `model.graph.nodes` contains the middle parent Header when the carried list holds that Header and the reply `ids` omit that parent id.
[x] ``pick after server hit keeps ancestor Headers Resident when dialog closes`` in `tests/Server.Tests/SearchDialogTests.fs`. Seam: `SearchDialog.runSearchSelectionOp` with `ViewModelSearch.searchPickSetRoot` as `onPick`. The returned `model.zoomRoot` is the hit id, `model.mode` is `Selecting`, and `model.graph.nodes` still holds the middle parent Header.

## Stop when

[ ] Rewrite `28-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the edit adds a reply field other than the Want answer `nodes` list.
[ ] Stop when the edit adds a `childMap` key only to carry a Header.
[ ] Stop when the edit fetches ancestors on pick.
[ ] Stop when the edit changes the zoom rule in `searchPickSetRoot`.
[ ] Stop when the edit contradicts item 4 **Want-fulfillment**.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``search reply nodes list includes a non-hit ancestor Header``
  - `tests/Server.Tests`: ``applyServerReply installs ancestor Headers on the residency Graph``
  - `tests/Server.Tests`: ``pick after server hit keeps ancestor Headers Resident when dialog closes``
  - `tests/Server.Tests`: ``server search returns the hits and their Want nodes``
  - `tests/Shared.Tests`: ``searchPickSetRoot leaf fallback zooms parent and selects target``
[x] All executed tests pass.
[x] Rewrite `28-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
