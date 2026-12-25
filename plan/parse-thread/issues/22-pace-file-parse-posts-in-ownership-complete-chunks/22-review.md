# 22 — Pace File Parse posts in ownership-complete chunks

Ticket: [[22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [22: Pace File Parse posts in ownership-complete chunks](https://github.com/abaljeu/ambit/pull/750) against `origin/staging`, through `2e2223d4`. This review covers the post-refactor range.

`GraphOnlyChangeChunks.splitOwnershipComplete` in [Graph only change chunks](src/Shared/GraphOnlyChangeChunks.fs) rewrites a Parse `Op list` against the live Graph. `collectCreates` lifts each `NewNode` / `NewSpecialNode` with the following `SetName` / `SetClasses` / `SetText` for that id. Prelude keeps field ops on existing Nodes and `Replace` ops that mention no new id, including warm delete-to-TRASH lists. Child `Replace` ops that mention a new id become one target list per parent. `walkParent` starts at existing parents, reorders current children that remain in the target, then `attachNewChildren` emits one create bundle and one sequential `Replace` per new Owned child. `prependOps` conses each attach op onto `emittedRev`. `rewrite` reverses `attachedRev` once. `SetUpdateTime` stays after those attaches. `packComplete` cuts a chunk when the op count is at least `GraphOnlyChangeChunks.maxOps` and every created Node in that prefix is Owned.

`ParseThread.postParseOps` reads the live Graph, chunks with `splitOwnershipComplete`, posts each chunk through `CoreDoor.postGraphOnly`, paces with `ServerRunRegistry.afterSlice` between accepted chunks, and reads `ServerRunRegistry.parseIsStopped` between chunks. `ParseNotice` holds `postNotice` and `nodeId`. `ParsePacing` holds `pace` and `isStopped`. Empty ops still post `Notice.NodeParsing` and return `Ok ()` with no Change. A chunk Error posts `Notice.ParseFailed` and returns `Error`, so `finishParse` stays off.

## 1. Standards

- No findings.
- `python3 scripts/standards-scan.py --diff origin/staging` prints `tests/Server.Tests/ParseThreadChunkTests.fs:86 MUTABLE` and exits 1. The F# source rule says the mutable rule skips tests. That line is `let mutable posted = 0`.
- The scan of source printed no line over 100 characters and no function over 40 lines.
- `prependOps` in Graph only change chunks is lines 133–135 (3 lines). It folds `ops` with `op :: acc` onto `emittedRev`.
- `attachNewChildren` is lines 168–193 (26 lines). It calls `prependOps` for the create bundle, then for the attach `Replace`.
- `walkParent` is lines 194–221 (28 lines). It calls `prependOps` for the reorder `Replace`, then `attachNewChildren`.
- `rewrite` is lines 243–264 (22 lines). It concatenates prelude, `List.rev attachedRev`, and stamps once.
- `packComplete` is lines 136–167 (32 lines).
- `splitOwnershipComplete` is lines 266–276 (11 lines).
- `ParsePacing` in [Parse thread](src/Server/ParseThread.fs) holds `pace` and `isStopped`.
- `ParseNotice` holds `postNotice` and `nodeId`.
- `postChunksPaced` is lines 266–291 (26 lines). It takes `notice`, `postChunk`, `pacing`, and `chunks`.
- `postParseOpsPaced` is lines 295–323 (29 lines). It takes `notice`, `handle`, `pacing`, and `ops`.
- `postParseOps` is lines 324–335 (12 lines). It keeps `postNotice`, `handle`, `nodeId`, and `ops`.
- `GraphOnlyChangeChunks.fs` is 276 lines. `ParseThread.fs` is 372 lines. `ServerRunRegistry.fs` is 230 lines.

## 2. Spec

- **Extra** — `packComplete` in Graph only change chunks holds a chunk past `maxOps` until the create bundle is attached. `maxOps` is 80. The DbAgent bound is 8000 ms. ``maxOps stub creates apply well under DbAgent 8s bound`` still covers an 80-op batch.
- **Extra** — `splitOwnershipComplete` falls back to naive `split` when `rewrite` or `packComplete` returns Error. The named chunk tests apply every prefix with zero detached created Nodes.
- **Unnamed** — `postChunksPaced` and `postParseOpsPaced` in Parse thread are doors the ticket leaves unnamed. The ticket names `postParseOps`.
- **Unnamed** — `ParsePacing` and `ParseNotice` in Parse thread are types the ticket leaves unnamed.
- One job of 22 — Pace File Parse posts in ownership-complete chunks holds on this range. `DocumentParseLimits` stays 50,000 UTF-16 code units / 100,000 bytes. File Parse and Directory reconcile posts use ownership-complete chunks paced between accepted chunks.
- Reverse-cons keeps the attach order. `prependOps emittedRev ops` conses `ops` in list order onto the reverse accumulator. After `List.rev attachedRev`, `rewrite` yields the same prelude, attach ops, and stamps that `emitted @ bundle @ replaceOps` and `emitted @ reorderOps` yielded before the refactor. ``ownership-complete parse chunks attach every new node before maxOps``, ``warm parse ops chunk prefixes stay valid and match unchunked graph``, and ``single-parent sibling list splits into ownership-complete chunks`` still match one-shot apply.
- `ParsePacing` and `ParseNotice` keep the post order. `postChunksPaced` still posts `Notice.ParseFailed` on chunk Error, returns `Ok ()` on the last accepted chunk with no pace, paces after an accepted chunk when a later chunk remains, and returns `Error "parse stopped"` when `isStopped` is true. Stop posts no `Notice.ParseFailed`. `postParseOps` still builds `parseRunPacing` from `ServerRunRegistry.afterSlice` and `ServerRunRegistry.parseIsStopped`. `bootCore` still supplies `postOps` as `NodeId -> Op list -> Async<Result<unit, string>>`. Test fixtures still call `ParseThread.postParseOps postNotice parseHandle`.
- [Parse chunk test helpers](tests/Shared.Tests/ParseChunkTestHelpers.fs) holds the same `nestedMarkdown`, `outlineTexts`, and `detachedCreated` bodies the two test files held. Shared.Tests compiles that file. Server.Tests links it. The five named tests still assert prefix attach, stamp placement, outline texts, Unparsed, `Notice.ParseFailed`, and warm-retry convergence.
- Process step 2 holds on the named fixtures. Cold nested markdown over `maxOps`, 90 siblings, warm rewrite with mixed `SetText`, removals, and new Nodes, and Directory reconcile of 90 files: every prefix applied with zero detached created Nodes, concatenated chunks matched one-shot apply, and `SetUpdateTime` sat only on the final chunk.
- `postChunksPaced` paces after an accepted chunk when a later chunk remains, then reads `isStopped`. The last accepted chunk returns `Ok ()` with no pace. Stop returns `Error "parse stopped"` and posts no `Notice.ParseFailed`. Chunk Error posts `Notice.ParseFailed` and returns `Error`. `afterPost` calls `finishParse` only on `Ok ()`.
- `ServerRunRegistry.parseIsStopped` is a process-wide `ref`. `startInner` calls `clearParseStopped` before it registers unblock. Unblock calls `noteParseStopped`. `drainBackground` and `stopAll` call `clearParseStopped` after workers join.

## 3. Arch

- No findings.
- Story path 17 **Emit Changes** still posts File parse ops through Parse thread `postParseOps` and the Graph-only Change door. Chunking stays on that door.

## 4. Tests

- No findings.
- ``ownership-complete parse chunks attach every new node before maxOps`` in [Graph only change chunks tests](tests/Shared.Tests/GraphOnlyChangeChunksTests.fs) calls `DocumentColdParse.planApplyCold` and `GraphOnlyChangeChunks.splitOwnershipComplete` on nested markdown over `maxOps`, asserts every prefix has zero detached created Nodes, asserts `SetUpdateTime` only on the last chunk, and asserts concatenated apply matches one-shot outline texts.
- ``warm parse ops chunk prefixes stay valid and match unchunked graph`` warms a nested File, plans `DocumentParseOps.planApplyArtifact` with mixed `SetText`, removals, and new Nodes, asserts prefix attach, and asserts outline texts match one-shot apply.
- ``single-parent sibling list splits into ownership-complete chunks`` covers 90 File siblings and a Directory reconcile of 90 files. Both splits keep prefixes attached and 90 children.
- ``parse chunk post failure keeps committed ops and converges on retry`` in [Parse thread chunk tests](tests/Server.Tests/ParseThreadChunkTests.fs) accepts the first chunk, fails the second, asserts `Notice.ParseFailed`, no `Notice.NodeParsed`, File Unparsed, committed children, then `ImportDocument.planParseFile` warm retry with distinct child ids and zero detached Nodes.
- ``parse stop between chunk posts leaves committed chunks and Unparsed file`` sets stop in `pace` after the first accepted chunk, asserts `Error "parse stopped"`, File Unparsed, committed children, and a shorter outline than one-shot apply.
- Shared tests call `GraphOnlyChangeChunks.maxOps`, `splitOwnershipComplete`, `DocumentColdParse.planApplyCold`, `DocumentParseOps.planApplyArtifact`, `DirectoryReconcile.planDirectoryReconcile`, and `ParseApplyHelpers.applyGraphOnly`. Server tests call `ParseThread.postChunksPaced` and `ParseThread.postParseOpsPaced` with `ParseNotice` and `ParsePacing`. Those are the source definitions. The new tests contain no `80` literal and no sleep.
- `nestedMarkdown`, `outlineTexts`, `createdIds`, and `detachedCreated` live in Parse chunk test helpers.
- `requireOk`, `stubMarkdownFile`, `applyChunks`, `assertPrefixesAttached`, `stampOp`, and `hasStamp` live in Graph only change chunks tests.
- `requireOk`, `stateOf`, `postGraph`, `seedFile`, `hasNotice`, `parseState`, and `applyParse` live in Parse thread chunk tests.
- `ParseApplyHelpers.applyGraphOnly` and `applyNodeParsed` live in [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs).
- `FileNodeOps.planCreateWorkspace` and `planCreateOwnedFile` live in [File node ops](src/Shared/FileNodeOps.fs).
- `createAdmittedFile` and `newTempDir` live in [Test backend](tests/Server.Tests/TestBackend.fs).
- `scripts/check-test.sh 2756` printed `DONE` and `/tmp/ambit-full-suite-20261225-173653.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 855, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1999, skipped 4, failed 0. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``recover silently drops a stale Replace and freezes the parent's children empty``, and ``listForPush without git still returns walk``.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `LazyLoadReconciliationServer.postChangeOrders` still chunks with naive `GraphOnlyChangeChunks.split`.
- **Fix.** A follow-up can switch that path to `splitOwnershipComplete` after this Parse post change lands.
- Accepted. Ticket Do not load leaves LazyLoad on naive `split` until a follow-up.
