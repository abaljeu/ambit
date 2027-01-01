# 14 — Carry each Node's child list on search replies and boot cache truncation
**Status**: try
One job: Every Server `/search` reply (for Find and Move Selected) and every `BootCache.truncationGraph` snapshot pairs each Resident Node Header with its `childMap` child-id list (`Loaded`), leaving uncached children as `Absent` child ids so no generator creates `Unloaded` Resident Nodes. Generator-side deactivation of `Unloaded` from [06 — Server sends each Node with its child list](plan/client-never-fails/issues/06-server-sends-child-list/06-server-sends-child-list-ticket.md) and story paths 8 **Not a complete Workspace**, 9 **Same package after bootstrap**, 21 **Edges in the answer**, and 22 **Nodes in the answer** in [Browser residency architecture](plan/browser-residency/arch.md) are the reason.

Type: coding
Blockers: none

## Inputs

### Working

[x] `Api.searchReply` in `src/Server/Api.fs` (lines 486–512) collects `answer.ids` plus `GraphQuery.ancestorIds id state.graph` as `Node list` only and encodes via `SearchPicture.encodeReplyWithNodes answer nodes` without `childMap`.
[x] `ResidentProjection.wantAnswer` (lines 294–313) and `ResidentProjection.visibleClosureGraph` (lines 356–365) in `src/Shared/ResidentProjection.fs` pair every returned Node Header with its `childMap` child-id list (`Loaded`).
[x] `SearchPicture.encodeReplyWithNodes` and `SearchPicture.decodeWantNodes` in `src/Shared/SearchPicture.fs` (lines 158–176) encode and decode `"nodes"` without `"childMap"` (`Api.searchReply` is the sole caller of `encodeReplyWithNodes`). `Serialization.encodeChildMap` and `Serialization.decodeChildMap` live in `src/Shared/Serialization.fs` (lines 233–251).
[x] `SearchPictureClient.onBody` in `src/Client/SearchPictureClient.fs` (lines 9–33) and `SearchDialog.installCarried` and `SearchDialog.applyServerReply` in `src/Client/SearchDialog.fs` (lines 55–93) install carried Headers with `Map.empty` edges (`Unloaded`). Five tests (six call sites) in `tests/Server.Tests/SearchDialogTests.fs` call `SearchDialog.applyServerReply`.
[x] `UpdateMove.tryMoveNodeFromTo` in `src/Client/UpdateMove.fs` (lines 134–143) reads `#edit-input` (`readEditInputValue ()` and `readEditInputCursor ()`) unconditionally even when `trySaveContext model.mode` is `None`.
[x] `BootCache.truncationGraph` in `src/Shared/BootCache.fs` (lines 284–292) calls `ResidentProjection.bootstrapGraph BootstrapScope.RootClosure savedZoom graph`, leaving Workspace boundaries and external `Ref` targets `Unloaded`.
[x] Existing tests: ``search reply nodes list includes a non-hit ancestor Header`` in `tests/Server.Tests/SearchActorTests.fs` (lines 354–410), ``pick after server hit keeps ancestor Headers Resident when dialog closes`` in `tests/Server.Tests/SearchDialogTests.fs` (lines 301–319), and ``truncationGraph drops Load-only nested Workspace children`` in `tests/Shared.Tests/BootCachePollTests.fs` (lines 124–151).

### Reference

[x] [Browser residency spec](plan/browser-residency/spec.md) Solution 1 **Bootstrap Graph** and Solution 4 **Edges plus Nodes**
[x] [Want nodes for hits](doc/current/want-nodes.md) (update in the `doc` step so search replies carry `childMap`)
[x] `GLOSSARY.md` terms Browser, Server, Graph, Node, Header, Children, Resident, Absent, Loaded, Unloaded, Want

## Do not load

[x] `BootCache.graphFingerprint` or `ResidentProjection.rootBootstrapGraph`.
[x] `Want.compose` walk order or `Update.fs` Poll triggers.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Replace `SearchPicture.encodeReplyWithNodes` and `SearchPicture.decodeWantNodes` in `src/Shared/SearchPicture.fs` with `type CarriedWant = { childMap: Map<NodeId, ChildNode list>; nodes: Node list }`, `emptyCarriedWant`, `encodeReplyWithWantAnswer (reply: Reply) (carried: CarriedWant)`, and `decodeCarriedWant: Decoder<CarriedWant>` (defaulting absent `"nodes"` or `"childMap"` fields to empty).
3. [x] Change `Api.searchReply` in `src/Server/Api.fs` to compute `let childMap, nodes = ResidentProjection.wantAnswer state.graph wantedIds` for `answer.ids` plus `GraphQuery.ancestorIds`, and encode via `SearchPicture.encodeReplyWithWantAnswer answer { childMap = childMap; nodes = nodes }`.
4. [x] Change `SearchDialog.installCarried` and `SearchDialog.applyServerReply` in `src/Client/SearchDialog.fs` (without leaving a legacy overload) to take `carried: SearchPicture.CarriedWant` and install both `carried.childMap` and `carried.nodes` via `ResidentProjection.installWantAnswer`, and update `src/Client/SearchPictureClient.fs` to decode `SearchPicture.decodeCarriedWant` and pass it to `applyServerReply`.
5. [x] Guard `readEditInputValue ()` and `readEditInputCursor ()` in `UpdateMove.tryMoveNodeFromTo` (`src/Client/UpdateMove.fs`) under `match model.selectedNodes, oldMode with | Some sel, Some _ -> ... | _ -> [], 0` so Move Selected does not touch `Browser.Dom` outside `Editing` mode.
6. [x] Change `BootCache.truncationGraph` in `src/Shared/BootCache.fs` to call `ResidentProjection.visibleClosureGraph savedZoom graph`.
7. [x] Update existing callers and assertions in `tests/Server.Tests/SearchActorTests.fs`, `tests/Server.Tests/SearchDialogTests.fs`, and `tests/Shared.Tests/BootCachePollTests.fs`, and add ``Move Selected to a server search hit succeeds with carried childMap`` and ``truncationGraph with savedZoom inside Workspace keeps every Resident Node Loaded``. Write `14-build.md`.

## Outputs

[x] `src/Shared/SearchPicture.fs` — `CarriedWant`, `emptyCarriedWant`, `encodeReplyWithWantAnswer`, and `decodeCarriedWant`.
[x] `src/Server/Api.fs` — `Api.searchReply` uses `ResidentProjection.wantAnswer` and `SearchPicture.encodeReplyWithWantAnswer`.
[x] `src/Client/SearchDialog.fs` — `installCarried` and `applyServerReply` take and install `SearchPicture.CarriedWant` (`childMap` edges alongside Headers).
[x] `src/Client/SearchPictureClient.fs` — decodes `SearchPicture.decodeCarriedWant` and passes it to `applyServerReply`.
[x] `src/Client/UpdateMove.fs` — `tryMoveNodeFromTo` reads DOM edit state only when `oldMode` is `Some _`.
[x] `src/Shared/BootCache.fs` — `BootCache.truncationGraph` calls `ResidentProjection.visibleClosureGraph savedZoom graph`.
[x] `tests/Server.Tests/SearchActorTests.fs` — ``search reply nodes list includes a non-hit ancestor Header`` (`server`) asserts `decodeCarriedWant` contains `middleId` and `hitId` child lists.
[x] `tests/Server.Tests/SearchDialogTests.fs` — updated `applyServerReply` callers, ``pick after server hit keeps ancestor Headers Resident when dialog closes`` (`server`) asserting `hit.id` is `Loaded` in `childMap` and `Graph.tryFindParentAndIndex hit.id` resolves `(middle.id, 0)`, and ``Move Selected to a server search hit succeeds with carried childMap`` (`server`).
[x] `tests/Shared.Tests/BootCachePollTests.fs` — ``truncationGraph drops Load-only nested Workspace children`` (`shared`) and ``truncationGraph with savedZoom inside Workspace keeps every Resident Node Loaded`` (`shared`).
[x] `14-build.md` with the build result and targeted test counts.

## Stop when

[x] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `server`: ``search reply nodes list includes a non-hit ancestor Header``
  - `server`: ``pick after server hit keeps ancestor Headers Resident when dialog closes``
  - `server`: ``Move Selected to a server search hit succeeds with carried childMap``
  - `shared`: ``truncationGraph drops Load-only nested Workspace children``
  - `shared`: ``truncationGraph with savedZoom inside Workspace keeps every Resident Node Loaded``
[x] All executed tests pass.
[x] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
