# 22 — Pace File Parse posts in ownership-complete chunks

Ticket: [[22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [22: Pace File Parse posts in ownership-complete chunks](https://github.com/abaljeu/ambit/pull/750) against `origin/staging`, through `b4e26771`.

`GraphOnlyChangeChunks.splitOwnershipComplete` in [Graph only change chunks](src/Shared/GraphOnlyChangeChunks.fs) rewrites a Parse `Op list` against the live Graph. `collectCreates` lifts each `NewNode` / `NewSpecialNode` with the following `SetName` / `SetClasses` / `SetText` for that id. Prelude keeps field ops on existing Nodes and `Replace` ops that mention no new id, including warm delete-to-TRASH lists. Child `Replace` ops that mention a new id become one target list per parent. `walkParent` starts at existing parents, reorders current children that remain in the target, then `attachNewChildren` emits one create bundle and one sequential `Replace` per new Owned child. `SetUpdateTime` stays after those attaches. `packComplete` cuts a chunk when the op count is at least `GraphOnlyChangeChunks.maxOps` and every created Node in that prefix is Owned.

`ParseThread.postParseOps` reads the live Graph, chunks with `splitOwnershipComplete`, posts each chunk through `CoreDoor.postGraphOnly`, paces with `ServerRunRegistry.afterSlice` between accepted chunks, and reads `ServerRunRegistry.parseIsStopped` between chunks. Empty ops still post `Notice.NodeParsing` and return `Ok ()` with no Change. A chunk Error posts `Notice.ParseFailed` and returns `Error`, so `finishParse` stays off.

## 1. Standards

- **Hard** — [F# source](.agents/rules/fsharp-source.md) says never rebuild a whole structure once per item, and names growing a list with `@` in a per-item path. `attachNewChildren` in Graph only change chunks line 192 is `(emitted @ bundle @ replaceOps)`. `walkParent` line 212 is `(emitted @ reorderOps)`. Each new Owned child copies the emitted prefix.
- **Hard** — The same rule says group related function parameters into a named type, and extend that type when adding a parameter. `postChunksPaced` in [Parse thread](src/Server/ParseThread.fs) takes six positional arguments: `postNotice`, `postChunk`, `pace`, `isStopped`, `nodeId`, and `chunks`. `postParseOpsPaced` takes six: `postNotice`, `handle`, `pace`, `isStopped`, `nodeId`, and `ops`.
- **Judgement** — Argument Count. The same two functions take more than four positional arguments.
- **Judgement** — Duplicated Code. `nestedMarkdown`, `outlineTexts`, and `detachedCreated` appear in [Graph only change chunks tests](tests/Shared.Tests/GraphOnlyChangeChunksTests.fs) and in [Parse thread chunk tests](tests/Server.Tests/ParseThreadChunkTests.fs).
- `python3 scripts/standards-scan.py --diff origin/staging` prints `tests/Server.Tests/ParseThreadChunkTests.fs:104 MUTABLE` and exits 1. The F# source rule says the mutable rule skips tests. That line is `let mutable posted = 0`.
- The scan of source printed no line over 100 characters and no function over 40 lines.
- `packComplete` is lines 133–164 (32 lines).
- `attachNewChildren` is lines 165–193 (29 lines).
- `walkParent` is lines 194–221 (28 lines).
- `rewrite` is lines 243–264 (22 lines).
- `splitOwnershipComplete` is lines 266–276 (11 lines).
- `postChunksPaced` is lines 252–285 (34 lines).
- `postParseOpsPaced` is lines 288–319 (32 lines).
- `GraphOnlyChangeChunks.fs` is 276 lines. `ParseThread.fs` is 369 lines. `ServerRunRegistry.fs` is 230 lines.

## 2. Spec

- **Extra** — `packComplete` holds a chunk past `maxOps` until the create bundle is attached. A cold nested fixture of 207 ops and a 90-sibling fixture of 181 ops each produced chunks of 81, 81, 81, then a tail. `maxOps` is 80. The DbAgent bound is 8000 ms. ``maxOps stub creates apply well under DbAgent 8s bound`` still covers an 80-op batch.
- **Extra** — `splitOwnershipComplete` falls back to naive `split` when `rewrite` or `packComplete` returns Error. Valid File Parse and Directory reconcile fixtures in this review rewrote and packed with zero detached created Nodes.
- **Unnamed** — `postChunksPaced` and `postParseOpsPaced` in Parse thread are new doors. The ticket names `postParseOps`.
- One job of 22 — Pace File Parse posts in ownership-complete chunks holds on this range. `DocumentParseLimits` stays 50,000 UTF-16 code units / 100,000 bytes. File Parse and Directory reconcile posts use ownership-complete chunks paced between accepted chunks.
- Process step 2 holds on the probed fixtures. Cold nested markdown over `maxOps`, 90 siblings, warm rewrite with `SetText`, `SetClasses`, new Nodes, and 37 Nodes moved to TRASH, and Directory reconcile of 90 files plus 5 child directories: every prefix applied with zero detached created Nodes, sequential `Replace` `oldChildren` matched live children, concatenated chunks matched one-shot apply, and `SetUpdateTime` sat only on the final chunk.
- `rewrite` keeps every `Op` kind. Create bundles keep `NewNode` / `NewSpecialNode` with following field ops. Prelude keeps existing-node `SetText` / `SetName` / `SetClasses` and `Replace` ops that mention no new id. `targetMap` keeps the last target list per parent, so Directory reconcile file-append then directory-append becomes one attach walk to the final child list. Probe Directory children ids matched one-shot apply.
- File Node Unparsed gates user `SetText` on the File and on a child inside it. `Op.apply` returned `operation cannot modify an unparsed document; parse it first`. Parse posts use `applyForGraphOnly`, which skips that gate. Sequential File Parse `oldChildren` stay valid while the File stays Unparsed until `Notice.NodeParsed`.
- Directory Node Unparsed still allows attaching a File stub. `History.replaceIsBlocked` treats that shell `Replace` as allowed. A probe attached `interleave.txt` after the first Directory chunk. The next chunk `Replace` `oldChildren` then differed from live children. `ChangeAmendment` span merge applied the chunk and kept `interleave.txt`. File Parse sequential CAS stays closed to that interleave.
- `postChunksPaced` paces after an accepted chunk when a later chunk remains, then reads `isStopped`. The last accepted chunk returns `Ok ()` with no pace. Stop returns `Error "parse stopped"` and posts no `Notice.ParseFailed`. Chunk Error posts `Notice.ParseFailed` and returns `Error`. `afterPost` calls `finishParse` only on `Ok ()`.
- `ServerRunRegistry.parseIsStopped` is a process-wide `ref`. `startInner` calls `clearParseStopped` before it registers unblock. Unblock calls `noteParseStopped`. `drainBackground` and `stopAll` call `clearParseStopped` after workers join. Server tests that reset through `drainBackground` start the next Parse post with the flag false. The full suite passed those Parse posts.

## 3. Arch

- No findings.
- Story path 17 **Emit Changes** still posts File parse ops through Parse thread `postParseOps` and the Graph-only Change door. Chunking stays on that door.

## 4. Tests

- No findings.
- ``ownership-complete parse chunks attach every new node before maxOps`` in Graph only change chunks tests calls `DocumentColdParse.planApplyCold` and `GraphOnlyChangeChunks.splitOwnershipComplete` on nested markdown over `maxOps`, asserts every prefix has zero detached created Nodes, asserts `SetUpdateTime` only on the last chunk, and asserts concatenated apply matches one-shot outline texts.
- ``warm parse ops chunk prefixes stay valid and match unchunked graph`` warms a nested File, plans `DocumentParseOps.planApplyArtifact` with mixed `SetText`, removals, and new Nodes, asserts prefix attach, and asserts outline texts match one-shot apply.
- ``single-parent sibling list splits into ownership-complete chunks`` covers 90 File siblings and a Directory reconcile of 90 files. Both splits keep prefixes attached and 90 children.
- ``parse chunk post failure keeps committed ops and converges on retry`` in Parse thread chunk tests accepts the first chunk, fails the second, asserts `Notice.ParseFailed`, no `Notice.NodeParsed`, File Unparsed, committed children, then `ImportDocument.planParseFile` warm retry with distinct child ids and zero detached Nodes.
- ``parse stop between chunk posts leaves committed chunks and Unparsed file`` sets stop in `pace` after the first accepted chunk, asserts `Error "parse stopped"`, File Unparsed, committed children, and a shorter outline than one-shot apply.
- Shared tests call `GraphOnlyChangeChunks.maxOps`, `splitOwnershipComplete`, `DocumentColdParse.planApplyCold`, `DocumentParseOps.planApplyArtifact`, `DirectoryReconcile.planDirectoryReconcile`, and `ParseApplyHelpers.applyGraphOnly`. Server tests call `ParseThread.postChunksPaced` and `ParseThread.postParseOpsPaced`. Those are the source definitions. The new tests contain no `80` literal and no sleep.
- `requireOk`, `stubMarkdownFile`, `nestedMarkdown`, `createdIds`, `detachedCreated`, `applyChunks`, `assertPrefixesAttached`, `outlineTexts`, `stampOp`, and `hasStamp` live in Graph only change chunks tests.
- `requireOk`, `stateOf`, `postGraph`, `nestedMarkdown`, `seedFile`, `outlineTexts`, `detachedCreated`, `hasNotice`, `parseState`, and `applyParse` live in Parse thread chunk tests.
- `ParseApplyHelpers.applyGraphOnly` and `applyNodeParsed` live in [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs).
- `FileNodeOps.planCreateWorkspace` and `planCreateOwnedFile` live in [File node ops](src/Shared/FileNodeOps.fs).
- `createAdmittedFile` and `newTempDir` live in [Test backend](tests/Server.Tests/TestBackend.fs).
- `scripts/check-test.sh 2745` printed `DONE` and `/tmp/ambit-full-suite-20261225-155736.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 855, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1999, skipped 4, failed 0. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``recover silently drops a stale Replace and freezes the parent's children empty``, and ``listForPush without git still returns walk``.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `LazyLoadReconciliationServer.postChangeOrders` still chunks with naive `GraphOnlyChangeChunks.split`.
- **Fix.** A follow-up can switch that path to `splitOwnershipComplete` after this Parse post change lands.
- Accepted. Ticket Do not load leaves LazyLoad on naive `split` until a follow-up.
