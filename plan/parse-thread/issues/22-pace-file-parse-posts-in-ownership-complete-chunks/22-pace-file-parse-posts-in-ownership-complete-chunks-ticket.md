# 22 — Pace File Parse posts in ownership-complete chunks
**Status**: build
One job: The Server posts File Parse ops in ownership-complete chunks paced under the DbAgent bound, so any File accepted under [DocumentParseLimits](src/Shared/DocumentParseLimits.fs) finishes Parse without a mid-parse or post-parse timeout, and a stopped or failed chunk leaves committed work that a retry converges.

Alan and a design check on 2026-12-25 want the upfront cap ([50,000 UTF-16 code units / 100,000 bytes](src/Shared/DocumentParseLimits.fs)) unchanged. For an accepted file, a chunk timeout or stop mid-post must not orphan Nodes or duplicate children on warm retry. Story path 17 **Emit Changes** in [Parse thread architecture](plan/parse-thread/arch.md) is the reason.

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
[x] **GraphMutate.replace append** — `GraphMutate.replace` in `src/Shared/GraphMutate.fs` sets `isAppend` when `oldCount = 0 && index = childCount`, then uses `GraphBuild.appendChildren`; otherwise `GraphBuild.replaceChildren` (incremental index updates after ticket 21).
[x] **Naive chunk helper** — `GraphOnlyChangeChunks.split` in `src/Shared/GraphOnlyChangeChunks.fs` has type `Op list -> Op list list` and uses `List.chunkBySize GraphOnlyChangeChunks.maxOps` (`maxOps` literal `80`). It does not keep NewNodes attached.
[x] **Sequential chunk post** — `GraphOnlyChangePost.postChunks` in `src/Server/GraphOnlyChangePost.fs` has type `(Ev -> Async<Result<'posted, string>>) -> string -> Op list list -> Async<Result<unit, string>>` and posts chunks back-to-back with no pace and no stop check.
[x] **LazyLoad pace pattern** — `LazyLoadReconciliationServer.postChangeOrders` in `src/Server/LazyLoadReconciliationServer.fs` wraps `GraphOnlyChangePost.postChunks` with `listed.pace ()` after each accepted chunk (`ServerRunRegistry.afterSlice` on the production path) and uses `GraphOnlyChangeChunks.split` on reconcile ops.
[x] **Parse post today** — `ParseThread.postParseOps` in `src/Server/ParseThread.fs` has type `(Notice -> unit) -> CoreChangesDoor -> NodeId -> Op list -> Async<Result<unit, string>>`. It posts `Notice.NodeParsing`, mints one `Ev` with `GraphOnlyChangePost.mint "Parse" ops`, calls `CoreDoor.postGraphOnly`, posts `Notice.ParseFailed` on Error, and returns without pacing.
[x] **ParseThreadDeps.postOps** — `ParseThreadDeps.postOps` in `src/Server/ParseThread.fs` has type `NodeId -> Op list -> Async<Result<unit, string>>`. `parseFile` and `parseDirectory` call `deps.postOps nodeId ops` then `afterPost`, which calls `finishParse` (`Notice.NodeParsed`) only on `Ok ()`.
[x] **Parse stop signal** — `ParseThread.startInner` in `src/Server/ParseThread.fs` holds a private `TaskCompletionSource<unit>` stop registered with `ServerRunRegistry.registerParseUnblock`. The consumer loop checks `stop.Task.IsCompleted` between stack items, not between Change chunks inside `postParseOps`.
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
[x] **Size limit tension** — [Size limit](plan/context/size-limit.md) caps a ticket at 4 tests added or changed. Alan asked for 5 tests on 2026-12-25; resolve that tension before or during build (combine cases, split a follow-up ticket, or get an explicit approval like ticket 20).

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

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Add an ownership-complete prefix chunker beside `GraphOnlyChangeChunks.split` in `src/Shared/GraphOnlyChangeChunks.fs` (or a focused helper it calls). Reuse `GraphOnlyChangeChunks.maxOps` only; never duplicate the literal `80`. After chunks `1..k`, every `NewNode` / `NewSpecialNode` introduced in `1..k` is an Owned child on the graph; use parent-before-child ordering; keep `SetName` / `SetClasses` with their node; keep warm Replace CAS lists valid; put `SetUpdateTime` only in the final chunk. When one parent's `Replace` would introduce more than `maxOps` new Owned children, split into valid partial child-list chunks (sequential append at the tail via `ChildListWire.append` or equivalent).
3. [ ] Change `ParseThread.postParseOps` in `src/Server/ParseThread.fs` to chunk with the new helper, post with `GraphOnlyChangePost.postChunks` or equivalent sequential `CoreDoor.postGraphOnly`, pace between accepted chunks (not after the last) via `ServerRunRegistry.afterSlice` or an injectable pace function, and check parse stop between chunks so `finishParse` does not run when stop wins. Empty ops still returns `Ok ()` without posting a Change. On chunk Error, keep committed chunks, post `Notice.ParseFailed(nodeId, err)`, return `Error err`. Post `Notice.NodeParsing` once before the first chunk.
4. [ ] Wire parse stop into paced posting: today `stop` is private inside `startInner` while `bootCore` passes `postParseOps` before `stop` exists. Thread a `unit -> bool` stop predicate into the posting path (wrapper in `startInner` or extended deps) without breaking test fixtures that pass `postOps` directly.
5. [ ] Add or change the five tests named in Outputs (or four if Size limit resolution merges cases). Write `22-build.md`.

## Outputs

[ ] `src/Shared/GraphOnlyChangeChunks.fs` — ownership-complete chunker; naive `split` stays for other callers until switched.
[ ] `src/Server/ParseThread.fs` — paced multi-chunk `postParseOps` with stop check and failure semantics.
[ ] `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs` — cold markdown and large single-parent list chunk cases (may subsume multiple requested tests).
[ ] `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs` or `tests/Shared.Tests/GraphReplaceIndexTests.fs` — warm rewrite chunk prefix validity and graph equality vs unchunked apply.
[ ] `tests/Server.Tests/ParseThreadLoadTests.fs` or `tests/Server.Tests/NodeEventExpandTests.fs` — mid-chunk failure keeps partial graph, File stays Unparsed, warm retry converges; stop between chunks leaves partial graph Unparsed.
[ ] ``ownership-complete parse chunks attach every new node before maxOps`` — `GraphOnlyChangeChunks` (new API) on a cold markdown fixture with nested headings and lists over `maxOps`; every intermediate prefix applies with zero detached new nodes; `SetUpdateTime` only in the final chunk; concatenated chunks match one-shot `ChangeAmendment.applyForGraphOnly`.
[ ] ``warm parse ops chunk prefixes stay valid and match unchunked graph`` — warm `planOpsFromGraphs` fixture over `maxOps` with mixed `SetText`, `SetClasses`, removals, and new nodes.
[ ] ``parse chunk post failure keeps committed ops and converges on retry`` — server mailbox test: first chunk accepts, second chunk times out or errors; `Notice.ParseFailed` posted, no `Notice.NodeParsed`; File Unparsed; second warm parse has no duplicate children and no orphaned nodes.
[ ] ``parse stop between chunk posts leaves committed chunks and Unparsed file`` — stop via `ServerRunRegistry` while `postParseOps` is between chunks.
[ ] ``single-parent sibling list splits into ownership-complete chunks`` — one `Replace` with more than `maxOps` new siblings splits without detached nodes.
[ ] `22-build.md` with Size limit test count and source file count.

## Stop when

[ ] Rewrite `22-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The change needs more than 8 source files without Alan approving the count in `22-build.md`.
[ ] The five requested tests cannot fit [Size limit](plan/context/size-limit.md) and Alan has not approved an exception in `22-build.md`.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `shared`: ``ownership-complete parse chunks attach every new node before maxOps``
  - `shared`: ``warm parse ops chunk prefixes stay valid and match unchunked graph``
  - `server`: ``parse chunk post failure keeps committed ops and converges on retry``
  - `server`: ``parse stop between chunk posts leaves committed chunks and Unparsed file``
  - `shared`: ``single-parent sibling list splits into ownership-complete chunks``
[ ] All executed tests pass.
[ ] Rewrite `22-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.