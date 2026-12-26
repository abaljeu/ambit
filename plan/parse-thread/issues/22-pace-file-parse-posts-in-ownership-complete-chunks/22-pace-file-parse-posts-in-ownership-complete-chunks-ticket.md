# 22 — Pace File Parse posts in ownership-complete chunks
**Status**: review
One job: The Server posts File Parse ops in ownership-complete chunks paced under the DbAgent bound, so any File accepted under [DocumentParseLimits](src/Shared/DocumentParseLimits.fs) finishes Parse without a mid-parse or post-parse timeout, and a stopped or failed chunk leaves committed work that a retry converges.

Alan and a design check on 2026-12-25 want the upfront cap (50,000 UTF-16 code units / 100,000 bytes) unchanged. For an accepted file, a chunk timeout or stop mid-post must keep committed Nodes Owned, and a warm retry must not orphan Nodes or duplicate children. Story path 17 **Emit Changes** in [Parse thread architecture](plan/parse-thread/arch.md) is the reason.

Type: coding
Blockers: none

## Inputs

### Working

[x] **DocumentParseLimits** — `DocumentParseLimits.refuseText` in `src/Shared/DocumentParseLimits.fs` has type `string -> Result<unit, string>`. `maxInputCodeUnits` is `50_000`. `maxInputUtf16Bytes` is `100_000L`. `DocumentPersistWrite.preparedParseText` and `ImportDocument.planParseFile` call `refuseText` before planning ops.
[x] **Parse op plan order** — `DocumentColdParse.planOpsFromGraphs` in `src/Shared/documents/DocumentColdParse.fs` has type `Graph -> NodeId -> Graph -> Op list` and returns `nodeOps @ deleteOps @ childOps` (NewNode / NewSpecialNode and field ops, then delete Replaces, then child-list Replaces).
[x] **NewNode shape** — `createOrUpdateOps` in `src/Shared/documents/DocumentColdParse.fs` emits `Op.NewNode`, then optional `Op.SetName` and `Op.SetClasses` for new normal nodes, and `Op.NewSpecialNode` for new special nodes.
[x] **Replace shape** — `Op.Replace` in `src/Shared/History.fs` is `parentId * oldChildren * newChildren`. `replaceOps` in `src/Shared/documents/DocumentColdParse.fs` emits one `Op.Replace` when lists differ. `History.applyReplace` calls `GraphMutate.replace` at index `0`.
[x] **SetUpdateTime placement** — `DocumentPersistWrite.parseOpsWithMtimeStamp` in `src/Server/DocumentPersistWrite.fs` appends `Op.SetUpdateTime(fileId, node.updateTime, mtime)` after `ImportDocument.planParseFile` ops when disk mtime differs from the graph node.
[x] **Warm parse path** — `DocumentParseOps.planApplyArtifact` in `src/Shared/dotnet/DocumentParseOps.fs` has type `Graph -> NodeId -> string -> string -> string option -> Result<Op list, string>`. Warm (`Some previousText`) uses `DocumentWarm.readArtifact` then `DocumentColdParse.planOpsFromGraphs`.
[x] **Directory reconcile ops** — `DirectoryReconcile.createMissing` in `src/Shared/dotnet/DirectoryReconcile.fs` returns `created @ [ appendOp ]` where `created` is `Op.NewSpecialNode` ops and `appendOp` is `ChildListWire.append plan.directoryId children appended`. `planDirectoryReconcile` returns `deleteOps @ fileCreated.ops @ dirCreated.ops`.
[x] **Detached NewNode apply** — `History.applyNewNode` in `src/Shared/History.fs` calls `Graph.addDetachedNode`. A NewNode without a following attaching Replace stays off `parentByChild`.
[x] **Ownership validation** — `ChangeValidation.validateOwnershipForOps` in `src/Shared/ChangeValidation.fs` collects child ids via `Op.involvedNodeIds` then calls `validateOwnershipSemantics graph (Some childIds)`. For `Op.NewNode`, `involvedNodeIds` in `src/Shared/History.fs` returns `[]` when the id is not yet in `graph.nodes`, so detached NewNodes in a chunk are not ownership-checked until a Replace attaches them.
[x] **GraphMutate.replace append** — `GraphMutate.replace` in `src/Shared/GraphMutate.fs` applies `Op.Replace` at index 0. Sequential appends to the same parent succeed when each Replace carries the current full child list as `oldChildren` and that list plus the new batch as `newChildren`. `isAppend` is true only when `oldCount = 0` and the parent child count is 0.
[x] **Naive chunk helper** — `GraphOnlyChangeChunks.split` in `src/Shared/GraphOnlyChangeChunks.fs` has type `Op list -> Op list list` and uses `List.chunkBySize GraphOnlyChangeChunks.maxOps` (`maxOps` literal `80`). It does not keep NewNodes attached.
[x] **Sequential chunk post** — `GraphOnlyChangePost.postChunks` in `src/Server/GraphOnlyChangePost.fs` has type `(Ev -> Async<Result<'posted, string>>) -> string -> Op list list -> Async<Result<unit, string>>` and posts chunks back-to-back with no pace and no stop check.
[x] **LazyLoad pace pattern** — `LazyLoadReconciliationServer.postChangeOrders` in `src/Server/LazyLoadReconciliationServer.fs` wraps `GraphOnlyChangePost.postChunks` with `listed.pace ()` after each accepted chunk (`ServerRunRegistry.afterSlice` on the production path) and uses `GraphOnlyChangeChunks.split` on reconcile ops.
[x] **Parse post today** — `ParseThread.postParseOps` in `src/Server/ParseThread.fs` posts `Notice.NodeParsing`, chunks with `GraphOnlyChangeChunks.splitOwnershipComplete`, posts each chunk with `CoreDoor.postGraphOnly`, paces between accepted chunks, and posts `Notice.ParseFailed` on Error.
[x] **ParseThreadDeps.postOps** — `ParseThreadDeps.postOps` in `src/Server/ParseThread.fs` has type `NodeId -> Op list -> Async<Result<unit, string>>`. `parseFile` and `parseDirectory` call `deps.postOps nodeId ops` then `afterPost`, which calls `finishParse` (`Notice.NodeParsed`) only on `Ok ()`.
[x] **Parse stop signal** — `ParseThread.startInner` in `src/Server/ParseThread.fs` holds a private `TaskCompletionSource<unit>` stop registered with `ServerRunRegistry.registerParseUnblock`. `runUntilStop` binds `stop.Task` to an `AsyncLocal<Task option>` so `postChunksPaced` observes that thread's monotonic stop signal with no process-wide flag.
[x] **Change timeout** — `CoreMailboxEvents.ChangeProcessingTimeoutMs` in `src/Server/Core/CoreMailboxEvents.fs` is `8000`. `CoreMailboxEvents.runBounded` returns `Error "change processing timed out"` when apply does not finish in time.
[x] **Core door types** — `CoreChangesDoor` in `src/Server/Core/CoreChangesDoor.fs` is `{ host; caller; writable }`. `CoreDoor.postGraphOnly` in `src/Server/Core/CoreDoor.fs` has type `CoreChangesDoor -> Ev -> Async<Result<CoreChangesAccepted, string>>`. `Ev` in `src/Shared/History.fs` is `{ id; submissionId; authority; commandName; body }`.
[x] **Minted Parse Change** — `GraphOnlyChangePost.mint` in `src/Server/GraphOnlyChangePost.fs` sets `authority = Authority "Parse"`, `commandName`, `id = EventId.zero`, `body = EventBody.Change ops`.
[x] **Graph-only apply** — `ChangeAmendment.applyForGraphOnly` in `src/Shared/ChangeAmendment.fs` applies Parse posts without the unparsed edit gate.
[x] **Shared compile order** — `GraphOnlyChangeChunks.fs` compiles after `FileNodeOps.fs` and before `DocumentPathMove.fs` in `src/Shared/Gambol.Shared.fsproj`.
[x] **Existing chunk tests** — ``split empty ops is empty``, ``split at maxOps keeps one chunk``, ``split above maxOps yields bounded chunks that concat to the original``, and ``maxOps stub creates apply well under DbAgent 8s bound`` in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs` exercise naive `split` only.
[x] **postChunks mint test** — ``postChunks mints Ev with EventId.zero and commandName`` in `tests/Server.Tests/GraphOnlyChangePostTests.fs` checks two-chunk sequential minting.
[x] **Parse failure notices** — ``A file parse whose Change fails posts NodeParsing, then ParseFailed, and no NodeParsed`` and ``A directory parse whose Change fails posts NodeParsing, then ParseFailed, and no NodeParsed`` in `tests/Server.Tests/NodeEventExpandTests.fs` use a single failing Change, not a multi-chunk partial post.
[x] **Parse success notice** — ``planParseFile posts NodeParsing, the Change, then NodeParsed`` in `tests/Server.Tests/NodeEventExpandTests.fs` expects one Change for a small file.
[x] **Parse stop between files** — ``parse stop joins a thread blocked in getGraph`` in `tests/Server.Tests/ParseThreadLoadTests.fs` stops via `ServerRunRegistry.drainBackground ()` while `getGraph` is in flight, not between chunk posts.
[x] **Parse pace between files** — ``parse loop paces between two ids`` in `tests/Server.Tests/ParseThreadLoadTests.fs` passes a custom pace function to `ParseThread.startPacedParse`.
[x] **Warm / large apply tests** — ``nested parse tail with many Replace ops stays responsive`` in `tests/Shared.Tests/LargeChangeApplyTests.fs` applies append Replace tails. ``Graph.replace matches fromNodes for non-append child-list edits`` and ``warm nested parse Replace Change stays responsive`` in `tests/Shared.Tests/GraphReplaceIndexTests.fs` compare incremental replace to `fromNodes`.
[x] **Directory reconcile tests** — `DirectoryReconcileTests` in `tests/Shared.Tests/DirectoryReconcileTests.fs` calls `DirectoryReconcile.planDirectoryReconcile` with `applyGraphOnly` under `commandName` `"Parse"`.
[x] **postParseOps callers in tests** — `ParseThread.postParseOps postNotice parseHandle` is wired in `tests/Server.Tests/ParseThreadLoadTests.fs`, `tests/Server.Tests/NodeEventExpandTests.fs`, `tests/Server.Tests/MailboxExpandTests.fs`, `tests/Server.Tests/LoadSaveCommandFixtures.fs`, and `tests/Server.Tests/CoreRuntimeTests.fs` (via `GraphOnlyChangePost.postChunks` on the door).
[x] **Size limit** — Alan asked for 5 tests on 2026-12-25. The build adds those 5 named tests. [Size limit](plan/context/size-limit.md) records 4 tests; the human request is the approval for the fifth.

### Reference

[ ] [Parse thread architecture](plan/parse-thread/arch.md) story path 17 **Emit Changes**
[ ] [20 — Load of a mid-size markdown File times out](plan/parse-thread/issues/20-load-of-a-mid-size-markdown-file-times-out/20-load-of-a-mid-size-markdown-file-times-out-ticket.md)
[ ] [21 — Warm markdown reload times out](plan/parse-thread/issues/21-warm-markdown-reload-times-out/21-warm-markdown-reload-times-out-ticket.md)
[ ] [Size limit](plan/context/size-limit.md)
[ ] `GLOSSARY.md` terms Parse, File Node, Graph, Notice, Unparsed, Load

## Do not load

[ ] Client Poll UI for Parse failures beyond existing `Notice.ParseFailed` behavior.
[ ] Changing `DocumentParseLimits` caps.
[ ] Replacing `GraphOnlyChangeChunks.split` callers outside Parse post paths in this slice (LazyLoad may stay on naive `split` until a follow-up wires the ownership-complete chunker there too).
[ ] `requeueOnUnparsed` or Parse stack queue fixes.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Add an ownership-complete prefix chunker beside `GraphOnlyChangeChunks.split` in `src/Shared/GraphOnlyChangeChunks.fs`. Reuse `GraphOnlyChangeChunks.maxOps` only. After chunks `1..k`, every `NewNode` / `NewSpecialNode` introduced in `1..k` is an Owned child on the graph; parent-before-child; `SetName` / `SetClasses` travel with their node; warm Replace CAS lists stay valid; `SetUpdateTime` stays in the final chunk. A parent `Replace` with more than `maxOps` new Owned children splits into partial child-list chunks. Sequential appends send the current full child list as `oldChildren`.
3. [x] Change `ParseThread.postParseOps` in `src/Server/ParseThread.fs` to chunk with `splitOwnershipComplete`, post each chunk with `CoreDoor.postGraphOnly`, pace between accepted chunks via `ServerRunRegistry.afterSlice` or `postParseOpsPaced`, and check parse stop between chunks so `finishParse` stays off when stop wins. Empty ops still returns `Ok ()` without posting a Change. On chunk Error, keep committed chunks, post `Notice.ParseFailed(nodeId, err)`, return `Error err`. Post `Notice.NodeParsing` once before the first chunk.
4. [x] Wire parse stop into paced posting through `AsyncLocal<Task option>` holding the per-thread `stop.Task` from `startInner` in `src/Server/ParseThread.fs` (no `ServerRunRegistry.fs` change). Test fixtures that pass `postOps` keep the `postParseOps` signature.
5. [x] Add the five tests named in Outputs. Write `22-build.md`.

## Outputs

[x] `src/Shared/GraphOnlyChangeChunks.fs` — ownership-complete chunker; naive `split` stays for other callers until switched.
[x] `src/Server/ParseThread.fs` — paced multi-chunk `postParseOps` with per-thread `stop.Task` check and failure semantics.
[x] `src/Server/ServerRunRegistry.fs` — unchanged from `origin/staging` (reverted process-wide stop flag).
[x] `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs` — cold markdown, warm rewrite, and large single-parent list cases, including a Directory reconcile list over `maxOps`.
[x] `tests/Server.Tests/ParseThreadChunkTests.fs` — mid-chunk failure keeps partial graph, File stays Unparsed, warm retry converges; stop between chunks leaves partial graph Unparsed.
[x] ``ownership-complete parse chunks attach every new node before maxOps`` — `GraphOnlyChangeChunks.splitOwnershipComplete` on a cold markdown fixture with nested headings and lists over `maxOps`; every intermediate prefix applies with zero detached new nodes; `SetUpdateTime` only in the final chunk; concatenated chunks match one-shot apply.
[x] ``warm parse ops chunk prefixes stay valid and match unchunked graph`` — warm `planApplyArtifact` fixture over `maxOps` with mixed `SetText`, removals, and new nodes.
[x] ``parse chunk post failure keeps committed ops and converges on retry`` — first chunk accepts, second chunk errors; `Notice.ParseFailed` posted, no `Notice.NodeParsed`; File Unparsed; `ImportDocument.planParseFile` warm retry has no duplicate children and no orphaned nodes.
[x] ``parse stop between chunk posts leaves committed chunks and Unparsed file`` — stop after the first accepted chunk leaves committed work and Unparsed.
[x] ``single-parent sibling list splits into ownership-complete chunks`` — one parent with more than `maxOps` new siblings, and a Directory reconcile of 90 files, split without detached nodes.
[x] `22-build.md` with Size limit test count and source file count.

## Stop when

[x] Rewrite `22-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh --filter` for each test the ticket names.
[x] All executed tests pass.
[x] Rewrite `22-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
