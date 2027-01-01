# 14 — Carry each Node's child list on search replies and boot cache truncation

Ticket: [[14-carry-child-list-on-search-and-boot-cache-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is the 14 — Carry each Node's child list on search replies and boot cache truncation working-tree diff on branch `23-lazy-load-reconcile-ownership-chunks` against `origin/staging` (`15a8355`).

Every Server `/search` reply (`Api.searchReply` in `src/Server/Api.fs`) now pairs hit and ancestor Headers with their `childMap` child-id lists via `ResidentProjection.wantAnswer` and `SearchPicture.encodeReplyWithWantAnswer`. `SearchPictureClient.onBody` (`src/Client/SearchPictureClient.fs`) decodes `SearchPicture.decodeCarriedWant` and passes it to `SearchDialog.applyServerReply` (`src/Client/SearchDialog.fs`), which installs both `childMap` and `nodes`. `UpdateMove.tryMoveNodeFromTo` (`src/Client/UpdateMove.fs`) reads `#edit-input` only when `oldMode` is `Some _`. `BootCache.truncationGraph` (`src/Shared/BootCache.fs`) calls `ResidentProjection.visibleClosureGraph savedZoom graph`.

## 1. Standards

- **Judgement** — Duplicated Code (`SMELLS.md`): `SearchPicture.encodeReplyWithWantAnswer` (lines 166–171) and `SearchPicture.encodeReply` (lines 173–176) in `src/Shared/SearchPicture.fs` both list `"ids", encodeIds reply.ids` and `encodeMatch reply.matchKey`. Extract a shared `replyFields` helper in refactor.
- `python3 scripts/standards-scan.py` exited 0 with zero findings: no `MUTABLE`, no line over 100 characters, no function over 40 lines, and no glossary phrase hit.
- Source file sizes remain well under 800 lines: `SearchPicture.fs` (230), `BootCache.fs` (310), `Api.fs` (551), `SearchDialog.fs` (248), `SearchPictureClient.fs` (61), `UpdateMove.fs` (288).
- All touched functions stay at or under 4 positional arguments (`SearchDialog.applyServerReply` takes 4 via `SearchPicture.CarriedWant`).

## 2. Spec

- No findings.
- Solution 1 **Bootstrap Graph** and Solution 4 **Edges plus Nodes** hold across `BootCache.truncationGraph` and `Api.searchReply` / `SearchDialog.applyServerReply`: every Resident Node installed from either source carries its `childMap` child-id list (`Loaded`) and uncached children remain `Absent` ids on that list.
- `SearchPicture.CarriedWant`, `encodeReplyWithWantAnswer`, and `decodeCarriedWant` match the ticket without legacy overloads.
- `UpdateMove.tryMoveNodeFromTo` preserves JS behavior because `restoreInlineMode` ignores `caret` when `oldMode` is `None`.

## 3. Arch

- No findings.
- Story paths 8 **Not a complete Workspace**, 9 **Same package after bootstrap**, 21 **Edges in the answer**, and 22 **Nodes in the answer** hold: both search replies and boot cache truncation reuse `ResidentProjection.wantAnswer`, `ResidentProjection.visibleClosureGraph`, and `ResidentProjection.installWantAnswer`.

## 4. Tests

- `scripts/check-test.sh 231003` printed `DONE` and `/tmp/ambit-full-suite-20261231-191440.log`. The log ends `full suite finished`.
- `tests/Server.Tests` passed 857, skipped 1, failed 0 (Duration: 1 m 56 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 2000, skipped 4, failed 0 (Duration: 23 s). The skips are ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, and ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``.
- All 5 named tests and `applyServerReply installs ancestor Headers on the residency Graph` passed in targeted runs (see [14 — Build](14-build.md)) and check what Outputs specifies.
- Helper `newTempDir` and `createClientForDir` live in [TestBackend](../../../../tests/Server.Tests/TestBackend.fs).
- Helper `StateEndpointTests.readFullState` lives in [StateEndpointTests](../../../../tests/Server.Tests/StateEndpointTests.fs).
- Helper `SpecialNodeTestHelpers.changeEventZero` lives in [SpecialNodeTestHelpers](../../../../tests/Shared.Tests/SpecialNodeTestHelpers.fs).
- Helper `ApiResponseSerialization.encodeChangeRequest` lives in [ApiResponseSerialization](../../../../src/Shared/ApiResponseSerialization.fs).
- Helper `ModelBuilder.createNodes` lives in [ModelBuilder](../../../../src/Shared/ModelBuilder.fs).
- Helper `VmTestHelpers.emptyModel` lives in [VmTestHelpers](../../../../tests/Shared.Tests/VmTestHelpers.fs).
- Helper `setChildren` and `addDetachedMany` live in [GraphChildMapHelpers](../../../../tests/Shared.Tests/GraphChildMapHelpers.fs).
- Helper `EventIdFixtures.storedId` lives in [EventIdFixtures](../../../../tests/Shared.Tests/EventIdFixtures.fs).
- Helpers `replaceChildren`, `findModel`, `searchAt`, `carriedLeaves`, `carriedAncestor`, and `headerText` live in [SearchDialogTests](../../../../tests/Server.Tests/SearchDialogTests.fs).

## 5. Miss

- No findings.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `plan/browser-residency/map.md` line 13 links deleted skills `.agents/skills/wayfinder/SKILL.md`, `.agents/skills/domain-modeling/SKILL.md`, and `.agents/skills/implement-fsharp-feature/SKILL.md`.
- **Fix.** Remove or replace those three broken skill links in `plan/browser-residency/map.md`.
- **Problem.** `src/Client/UpdateHelpers.fs` has a duplicate `open Gambol.Shared` on lines 6 and 8 (pre-existing).
- **Fix.** Remove the duplicate `open` line when next editing `src/Client/UpdateHelpers.fs`.
