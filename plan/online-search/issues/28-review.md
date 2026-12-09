Check: pass

# 28 — Search installs each hit's ancestors

Ticket: [[28-search-installs-each-hits-ancestors.md]]

Spec: [[../spec.md]]

Arch: [[../arch.md]]

The source under review is commit `abd70a41`. `origin/staging` is `68f8e9e4`. This file is that review.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure line is `GraphQuery.ancestorIds` at 7 lines, lines 344-350 of `src/Shared/GraphQuery.fs`. That count is under the 40-line limit in `.agents/rules/fsharp-source.md`. The scan printed no `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BARE_ID`, `BLANK_BLANK`, or `FILE` line.
- **Rules.** The diff matches `.agents/rules/core-api.md`, `.agents/rules/refer-by-name.md`, and `.agents/rules/writing-markdown.md`.
- **Judgement.** Duplicated Code. `GraphQuery.ancestorIds` in `src/Shared/GraphQuery.fs` copies `UpdatePaste.ancestorIds` in `src/Client/UpdatePaste.fs`. The ticket names that paste function as the copy-from. The new signature is `NodeId -> Graph -> NodeId list`. The paste helper is `Graph -> NodeId -> NodeId list`.

```fsharp
let ancestorIds (startId: NodeId) (graph: Graph) : NodeId list =
    let rec loop acc id =
        match tryFindParentAndIndex id graph with
        | None -> acc
        | Some (parentId, _) -> loop (parentId :: acc) parentId
    loop [] startId
```

## 2. Spec

- **Want-fulfillment.** Item 4 **Want-fulfillment** keeps hit Headers on the Want answer `nodes` list. `Api.searchReply` in `src/Server/Api.fs` builds that list from each hit id plus `GraphQuery.ancestorIds` of that hit on `state.graph`. `List.distinct` keeps one id once. `List.choose` with `Map.tryFind` on `state.graph.nodes` supplies the Headers. `SearchPicture.encodeReplyWithNodes` sends that list. `answer.ids` stays the hit ids from `SearchActor.reply`. `SearchPictureClient.wantNodes` reads the list with `SearchPicture.decodeWantNodes`. `SearchDialog.installCarried` calls `ResidentProjection.installWantAnswer` with `Map.empty`. A Header on that list is Resident: the Header is present in the Graph.
- **Append.** Item 2 **Append** keeps the residency hits and appends server hits after the client adds the carried nodes. `SearchDialog.applyServerReply` calls `installCarried` before `SearchPicture.keepReplyExcluding`. The exclude set is the client hit ids after that install. An ancestor Header whose text misses the query stays out of the hit list.
- **Cap.** The ticket Reference says the cap of 200 counts hits. `SearchActor.reply` still stops at `ViewModelSearch.searchHitCap`. Ancestor Headers are added after that reply.

## 3. Arch

- **Find and Move reply.** Section 3 **Find and Move reply** keeps `SearchActor.reply` as `(unit -> Graph) -> SearchPicture.Request -> SearchPicture.Reply`. The diff leaves that signature. The reply is still one list of hit ids.
- **Want nodes.** Section 3 **Want nodes** keeps hit Headers on the nodes list. `SearchDialog.installCarried` still passes `Map.empty`. The ancestor install adds a Header and adds no `childMap` key. `GraphQuery.ancestorIds` reads `tryFindParentAndIndex`.
- **Module map.** Module map 7 **Search door** is `Api.postSearch`. `postSearch` calls `searchReply`. `searchReply` calls `GraphQuery.ancestorIds` while it builds the Want answer `nodes` list. Module map 9 **Find and Move reply** stays `SearchActor.reply`.

## 4. Tests

- **Suite.** `scripts/agent-test.sh --full` ran as pid 2904. `scripts/check-test.sh 2904` printed `DONE` and `/tmp/ambit-full-suite-20261209-000154.log`. The log ends `full suite finished`.
- **Server.** Server.Tests passed 830, failed 0, skipped 1, total 831.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``.
- **Shared.** Shared.Tests passed 1953, failed 0, skipped 4, total 1957.
- **Shared skip.** ``listForPush without git still returns walk``.
- **Shared skip.** ``reuses existing owned path without duplicating``.
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``.
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``.
- **HTTP seam.** ``search reply nodes list includes a non-hit ancestor Header`` in `tests/Server.Tests/SearchActorTests.fs` posts to `POST /ambit/search`. `SearchPicture.decodeReply` reads `ids`. `SearchPicture.decodeWantNodes` reads the Want answer `nodes` list. The middle parent Header is on `nodes`. That parent id is absent from `ids`.
- **Install seam.** ``applyServerReply installs ancestor Headers on the residency Graph`` in `tests/Server.Tests/SearchDialogTests.fs` calls `SearchDialog.applyServerReply`. The carried list holds the hit Header and the middle parent Header. `reply.ids` omits that parent id. The returned `model.graph.nodes` contains that parent Header.
- **Pick seam.** ``pick after server hit keeps ancestor Headers Resident when dialog closes`` in `tests/Server.Tests/SearchDialogTests.fs` calls `SearchDialog.runSearchSelectionOp` with `ViewModelSearch.searchPickSetRoot`. The returned `model.zoomRoot` is the hit id, `model.mode` is `Selecting`, and `model.graph.nodes` holds the middle parent Header.
- **Helpers.** The HTTP test uses `newTempDir` and `createClientForDir` in `tests/Server.Tests/TestBackend.fs`, `StateEndpointTests.readFullState`, and `SpecialNodeTestHelpers.changeEventZero` in `tests/Shared.Tests/SpecialNodeTestHelpers.fs`. The dialog tests use `carriedAncestor` and `headerText` in `tests/Server.Tests/SearchDialogTests.fs`, and `VmTestHelpers.emptyModel` in `tests/Shared.Tests/VmTestHelpers.fs`.
- **Outputs.** The three named tests exist. Each checks the Outputs line that names it.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Accepted.** **Problem.** Item 4 **Want-fulfillment** says hit Headers ride the Want answer `nodes` list. Ancestor Headers now ride that same list. **Fix.** Add that ancestor sentence to item 4. **Weigh.** This review leaves the spec. A lock edit waits for Alan.
- **Accepted.** **Problem.** [Want nodes for hits](../../../doc/current/want-nodes.md) says hit Headers ride the Want answer `nodes` list. The page omits ancestor Headers. **Fix.** The document step for 28 — Search installs each hit's ancestors adds that sentence. **Weigh.** This review leaves that page. The ticket Status stays `refactor`.
- **Accepted.** **Problem.** `UpdatePaste.ancestorIds` in `src/Client/UpdatePaste.fs` walks the same structural parents as `GraphQuery.ancestorIds`. **Fix.** Call `GraphQuery.ancestorIds` from the paste helper when a later edit touches that file. **Weigh.** This review leaves `src/Client/UpdatePaste.fs`. The ticket Stop line stops an edit that needs a file outside Inputs.
- **Rejected.** **Problem.** [Online search](../project.md) still has `Stage: build`, and [Projects overview](../../index.md) still has a Stage column. [Project work](../../context/project-work.md) reads the next ticket from the tickets. **Fix.** Drop the Stage line and the Stage column in a pass that owns those files. **Weigh.** This review leaves the Stage line and the Stage column. The overview row for Online search still names [22 — Run sends = lines to Amble](22-run-sends-equals-lines-to-amble.md).
