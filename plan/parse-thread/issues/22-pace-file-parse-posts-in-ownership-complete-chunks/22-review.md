# 22 — Pace File Parse posts in ownership-complete chunks

Ticket: [[22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [22: Pace File Parse posts in ownership-complete chunks](https://github.com/abaljeu/ambit/pull/750) against `origin/staging`, through `2c252cd`. This review covers the rebuilt implementation.

`GraphOnlyChangeChunks.splitOwnershipComplete` in [Graph only change chunks](src/Shared/GraphOnlyChangeChunks.fs) takes a fast path for empty and `<= maxOps` inputs, separates `SetUpdateTime` stamps, bundles each created Node with its field ops, keeps existing-node field ops first, balances existing `Op.Replace` ops with `futureAdds` so `LocalDeleteWithPromotion`, `MoveToTrash`, and warm reparents stay atomic, batches new Owned children per parent up to `maxOps - stamps.Length`, adopts existing Owned children onto new parents atomically, attaches `Ref` edges after all `Owner` edges land, and folds `SetUpdateTime` onto the final non-stamp chunk. Malformed inputs fall back to `split ops` over the full original list.

`ParseThread.postParseOps` in [Parse thread](src/Server/ParseThread.fs) chunks with `splitOwnershipComplete`, posts sequentially through `CoreDoor.postGraphOnly`, paces between accepted chunks using stop-cancellable `Task.Delay` against `ServerRunRegistry.sliceMilliseconds`, and checks the per-thread `AsyncLocal<Task option>` stop signal captured from `startInner`. [Server run registry](src/Server/ServerRunRegistry.fs) matches `origin/staging`. Helper types `ParsePacing`, `ParseNotice`, `postChunksPaced`, `postParseOpsPaced`, and `postParseOpsWithPace` are `internal`.

## 1. Standards

- No findings.
- `python3 scripts/standards-scan.py --diff origin/staging` exited 0 with zero violations: no `MUTABLE`, no line over 100 characters, and no function over 40 lines.
- File line counts: `src/Shared/GraphOnlyChangeChunks.fs` is 559 lines, `src/Server/ParseThread.fs` is 403 lines, and `src/Server/ServerRunRegistry.fs` is 215 lines (unchanged from `origin/staging`).
- Largest functions in `src/Shared/GraphOnlyChangeChunks.fs`: `attachBatches` (lines 431–467, 37 lines), `attachParent` (lines 468–502, 35 lines), `packExistingStructural` (lines 290–323, 34 lines), `stepExistingOp` (lines 196–227, 32 lines), `splitOwnershipComplete` (lines 528–559, 32 lines), and `parsePlan` (lines 115–145, 31 lines).
- `src/Server/ParseThread.fs` keeps `activeStop` (lines 31–32), `postOneChunk` (lines 246–256), `paceWithStop` (lines 267–274), `postParseOps` (lines 361–372), and `bootCore` reusing `postParseOps postNotice parseHandle`.
- [Parse and persist](doc/current/parse-persist.md) matches the stop-cancellable async wait and per-thread stop signal, and [22 — Doc](22-doc.md) links `../../spec.md` and `../../arch.md` cleanly.

## 2. Spec

- No findings.
- One job and Process steps 1–5 of 22 — Pace File Parse posts in ownership-complete chunks hold on this range. `DocumentParseLimits` stays unchanged.
- Every chunk stays strictly `<= maxOps`. `SetUpdateTime` sits on the final non-stamp chunk and is never standalone, even when non-stamp ops are an exact multiple of `maxOps`.
- Wide sibling lists batch into one `Op.Replace` per parent per chunk, keeping `Op.Replace` count `<= chunks.Length` and avoiding `O(N^3)` apply cost and `O(N^2)` EventLog growth.
- `packExistingStructural` balances multi-op existing structural transitions (`LocalDeleteWithPromotion`, `MoveToTrash`, and warm reparents between existing parents) with `futureAdds`, and `adoptMovedChildren` moves existing Owned children onto new parents atomically.
- `rootParentsOf` skips unchanged subtrees and visits each parent once. `attachRefs` attaches `Ref` edges after all `Owner` edges land.
- Per-thread `AsyncLocal<Task option>` keeps `stop.Task.IsCompleted` monotonic after `ServerRunRegistry.drainBackground ()` joins `gambol-parse`, preventing late chunk posts and spurious `Notice.ParseFailed` during shutdown.
- `bootCore` keeps `postParseOps postNotice parseHandle`, and all Parse helper types and functions stay `internal`.

## 3. Arch

- No findings.
- Story path 17 **Emit Changes** still posts File Parse and Directory reconcile ops through `ParseThread.postParseOps` and the Graph-only Change door.

## 4. Tests

- `scripts/check-test.sh 70350` printed `DONE` and `/tmp/ambit-full-suite-20261226-160702.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 855, skipped 1, failed 0 (Duration: 1 m 51 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1999, skipped 4, failed 0 (Duration: 35 s). The skips are ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``, and ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``.
- Targeted `scripts/agent-test.sh --filter "FullyQualifiedName~GraphOnlyChangeChunks" shared` passed 7, failed 0 (1 s).
- Targeted `scripts/agent-test.sh --filter "FullyQualifiedName~ParseThreadChunk|FullyQualifiedName~ParseThreadLoad|FullyQualifiedName~NodeEventExpand" server` passed 55, failed 0 (10 s).
- ``ownership-complete parse chunks attach every new node before maxOps`` in [Graph only change chunks tests](tests/Shared.Tests/GraphOnlyChangeChunksTests.fs) checks strict `<= maxOps`, non-standalone `SetUpdateTime` (including exact `maxOps` boundary), `ownerParentByChild` attachment on every prefix, and outline match with one-shot apply.
- ``warm parse ops chunk prefixes stay valid and match unchunked graph`` in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs` checks warm artifact rewrite with `SetUpdateTime`, surviving existing nodes staying Owned on every prefix, warm reparents in both orders plus brand-new parent and unchanged intermediate parent, `LocalDeleteWithPromotion`, and `Ref`-before-`Owner`.
- ``single-parent sibling list splits into ownership-complete chunks`` in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs` checks 500 markdown siblings and Directory reconcile of 90 files plus 15 subdirectories, strict `<= maxOps`, total `Op.Replace` ops `<= chunks.Length`, and zero detached created Nodes on every prefix.
- ``parse chunk post failure keeps committed ops and converges on retry`` in [Parse thread chunk tests](tests/Server.Tests/ParseThreadChunkTests.fs) uses `ref` instead of `mutable`, tests same-timestamp `SetUpdateTime` on warm retry, asserts `Notice.ParseFailed`, no `Notice.NodeParsed`, File Unparsed, committed partial children, and warm-retry convergence with distinct child ids.
- ``parse stop between chunk posts leaves committed chunks and Unparsed file`` in `tests/Server.Tests/ParseThreadChunkTests.fs` starts a real `ParseThread.start`, gates chunk 1 with `TaskCompletionSource`, snapshots the partial Graph and records notices via `ConcurrentQueue`, runs `ServerRunRegistry.drainBackground ()`, releases `allowResume`, and asserts `Error "parse stopped"`, no `Notice.NodeParsed` or `Notice.ParseFailed`, File Unparsed, zero detached created Nodes, and partial outline shorter than full.
- Helper `nestedMarkdown`, `outlineTexts`, `createdIds`, `detachedCreated` (checking `ownerParentByChild`), and `replaceCount` live in [Parse chunk test helpers](tests/Shared.Tests/ParseChunkTestHelpers.fs).
- Helper `requireOk`, `stubMarkdownFile`, `applyChunks`, `assertPrefixesAttached`, `assertChunkBounds`, `stampOp`, `hasStamp`, `assertFinalStampNonStandalone`, `assertSurvivingExistingOwned`, `padSetTextOps`, `assertWarmReparents`, and `assertPromoteDeleteAndRefBeforeOwner` live in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`.
- Helper `requireOk`, `stateOf`, `postGraph`, `seedFile`, `hasNotice`, `parseState`, `applyParse`, and `writeNote` live in `tests/Server.Tests/ParseThreadChunkTests.fs`.
- Helper `ParseApplyHelpers.applyGraphOnly` and `applyNodeParsed` live in [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs).
- Helper `FileNodeOps.planCreateWorkspace` and `planCreateOwnedFile` live in [File node ops](src/Shared/FileNodeOps.fs).
- Helper `createAdmittedFile` and `newTempDir` live in [Test backend](tests/Server.Tests/TestBackend.fs).

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `LazyLoadReconciliationServer.postChangeOrders` still chunks with naive `GraphOnlyChangeChunks.split`.
- **Fix.** A follow-up can switch that path to `splitOwnershipComplete` after 22 — Pace File Parse posts in ownership-complete chunks lands.
- **Problem.** `replaceOwnerMaps` (`ownerEdgesTo`) in [Graph build](src/Shared/GraphBuild.fs), `introducedReplaceChildren` in [Graph query](src/Shared/GraphQuery.fs), and `introducedChildren` in [Change validation](src/Shared/ChangeValidation.fs) each run `O(k^2)` list scans on a single `Op.Replace` of `k` children.
- **Fix.** A follow-up can index `newChildren` and `oldChildren` with `Map` or `Set` so large non-append `Op.Replace` ops stay `O(k log k)`.
