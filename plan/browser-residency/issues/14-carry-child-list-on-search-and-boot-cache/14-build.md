# 14 — Carry each Node's child list on search replies and boot cache truncation build

Ticket: [14 — Carry each Node's child list on search replies and boot cache truncation](14-carry-child-list-on-search-and-boot-cache-ticket.md)

## Index

`SearchPicture` in `src/Shared/SearchPicture.fs` replaces `encodeReplyWithNodes` and `decodeWantNodes` with `CarriedWant`, `emptyCarriedWant`, `encodeReplyWithWantAnswer`, and `decodeCarriedWant`. `Api.searchReply` in `src/Server/Api.fs` computes `ResidentProjection.wantAnswer state.graph wantedIds` for `answer.ids` plus `GraphQuery.ancestorIds` and encodes both `nodes` and `childMap`. `SearchPictureClient.onBody` in `src/Client/SearchPictureClient.fs` decodes `SearchPicture.decodeCarriedWant` and passes it to `SearchDialog.applyServerReply` (`src/Client/SearchDialog.fs`), which installs both `childMap` and `nodes` via `ResidentProjection.installWantAnswer`. `UpdateMove.tryMoveNodeFromTo` in `src/Client/UpdateMove.fs` guards `#edit-input` DOM reads behind `oldMode = Some _` so Move Selected does not touch `Browser.Dom` outside `Editing` mode. `BootCache.truncationGraph` in `src/Shared/BootCache.fs` calls `ResidentProjection.visibleClosureGraph savedZoom graph`.

## Tests

- Red check before `BootCache.truncationGraph` edit: ``truncationGraph drops Load-only nested Workspace children`` and ``truncationGraph with savedZoom inside Workspace keeps every Resident Node Loaded`` failed with `Assert.False() Failure`.
- Red check before `Api.searchReply` edit: ``search reply nodes list includes a non-hit ancestor Header`` failed with `KeyNotFoundException` on `carried.childMap`.
- Red check before `UpdateMove.tryMoveNodeFromTo` edit: ``Move Selected to a server search hit succeeds with carried childMap`` failed with `Browser.Dom.get_document() -> JS only` at `src/Client/UpdateMove.fs:135`.
- `scripts/agent-test.sh`: `tests/Server.Tests` passed 30, skipped 0, failed 0 (5 s; `LazyLoadReconciliationServerTests|SearchActorTests|SearchDialogTests`). `tests/Shared.Tests` passed 52, skipped 0, failed 0 (396 ms; `BootCachePollTests|BootCacheTests|SearchPictureTests`).
- `scripts/agent-test.sh --filter` (`server`): ``search reply nodes list includes a non-hit ancestor Header``, ``pick after server hit keeps ancestor Headers Resident when dialog closes``, ``Move Selected to a server search hit succeeds with carried childMap``, and ``applyServerReply installs ancestor Headers on the residency Graph`` passed 4, failed 0 (3 s).
- `scripts/agent-test.sh --filter` (`shared`): ``truncationGraph drops Load-only nested Workspace children`` and ``truncationGraph with savedZoom inside Workspace keeps every Resident Node Loaded`` passed 2, failed 0 (165 ms).

Source files changed: 6 (`src/Shared/SearchPicture.fs`, `src/Server/Api.fs`, `src/Client/SearchDialog.fs`, `src/Client/SearchPictureClient.fs`, `src/Client/UpdateMove.fs`, `src/Shared/BootCache.fs`). Test files changed: 3 (`tests/Server.Tests/SearchActorTests.fs`, `tests/Server.Tests/SearchDialogTests.fs`, `tests/Shared.Tests/BootCachePollTests.fs`). Named tests added: 2.

## Check

Check: pass
