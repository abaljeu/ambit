# 22 — Pace File Parse posts in ownership-complete chunks

Ticket: [[22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [22: Pace File Parse posts in ownership-complete chunks](https://github.com/abaljeu/ambit/pull/750) against `origin/staging`, through `fc5ba5b4`. This review replaces the prior review on the branch.

`GraphOnlyChangeChunks.splitOwnershipComplete` in [Graph only change chunks](src/Shared/GraphOnlyChangeChunks.fs) rewrites a Parse `Op list` against the live Graph. `collectCreates` pulls each `NewNode` or `NewSpecialNode` with its following `SetName`, `SetClasses`, and `SetText` ops into a bundle. `rewrite` leaves `Op.Replace` ops that mention no new id in `prelude`, builds one target child list per parent for the remaining `Op.Replace` ops, walks parents to emit one create bundle and one `Op.Replace` per new child, appends `SetUpdateTime` ops after the attaches, and passes the result to `packComplete`.

`ParseThread.postParseOps` in [Parse thread](src/Server/ParseThread.fs) reads the live Graph, chunks ops with `splitOwnershipComplete`, posts chunks sequentially through `CoreDoor.postGraphOnly`, paces between accepted chunks with `ServerRunRegistry.afterSlice`, and reads `ServerRunRegistry.parseIsStopped` in [Server run registry](src/Server/ServerRunRegistry.fs) between chunks.

## 1. Standards

- **Hard** — [F# source](.agents/rules/fsharp-source.md) forbids quadratic or per-item full rebuilds on long batches ("cost it for a batch of 10,000, not for one call"). `attachNewChildren` (lines 168–192) in `src/Shared/GraphOnlyChangeChunks.fs` emits one `Op.Replace` per new child instead of batching up to `maxOps` children per `Replace`. Each non-first child sets `oldCount > 0`, bypassing `GraphBuild.appendChildren` and triggering `O(k^2)` work in `GraphBuild.replaceChildren` (`ownerEdgesTo` inside `replaceOwnerMaps`, lines 484–492, 579–592, and 599–630 of [Graph build](src/Shared/GraphBuild.fs)), `GraphQuery.introducedReplaceChildren` (lines 335–351 of [Graph query](src/Shared/GraphQuery.fs)), and `ChangeValidation.introducedChildren` (lines 211–216 of [Change validation](src/Shared/ChangeValidation.fs)) across three passes (`rewrite`, `packComplete`, and server `DbAgentPost.applyBatch`), yielding `O(N^3)` time and `O(N^2)` `ChildNode` payload per parent. `attachNewChildren` also re-filters `target` and calls `insertChild` per child, and `packComplete` (lines 136–166) passes the cumulative `created'` set into `detachedCreated` (lines 55–60) on every op instead of resetting on chunk cut (`O(N^2)`).
- **Hard** — F# source (line 1) forbids `mutable`. `python3 scripts/standards-scan.py --diff origin/staging` prints `tests/Server.Tests/ParseThreadChunkTests.fs:86  .agents/rules/fsharp-source.md  MUTABLE  let mutable posted = 0` and exits 1. The test exemption in F# source (lines 12–14) applies to the 800-line file limit, not `mutable`.
- **Hard** — F# source (line 10) says to group related parameters into a named type, and [Smell baseline](plan/context/SMELLS.md) **Argument Count** flags functions with more than four positional arguments. `packComplete` (lines 136–166), `attachNewChildren` (lines 168–192), and `walkParent` (lines 194–220) in `src/Shared/GraphOnlyChangeChunks.fs` each take five positional arguments.
- **Hard** — [Writing markdown](.agents/rules/writing-markdown.md) links must resolve. [22 — Doc](22-doc.md) links `[[../../../spec.md]]` (line 15) and `[[../../../arch.md]]` (line 17), which resolve to missing `plan/spec.md` and `plan/arch.md` instead of `../../spec.md` and `../../arch.md`.
- **Judgement** — **Duplicated Code** (Smell baseline) in `src/Server/ParseThread.fs` `bootCore` (lines 358–364): replaces `postParseOps postNotice parseHandle` with an inline lambda calling `postParseOpsPaced` with the same arguments `postParseOps` (lines 324–334) already supplies.
- **Judgement** — **Primitive Obsession** and shared global state in `src/Server/ServerRunRegistry.fs` `parseStopped` (line 24), `clearParseStopped` (lines 46–47), `noteParseStopped` (lines 49–50), and `parseIsStopped` (line 52): uses a process-wide unsynchronized `ref false` instead of reading `stop.Task.IsCompleted` from `ParseThread.startInner` (lines 187–205).
- **Judgement** — **Blocking wait in async** in `src/Server/ParseThread.fs` `postChunksPaced` (line 285): calls synchronous `pacing.pace ()` (`Thread.Sleep 100` in `ServerRunRegistry.afterSlice`, lines 229–230) inside an `async` block instead of a stop-cancellable async wait.
- Scan output: `python3 scripts/standards-scan.py --diff origin/staging` exited 1 with only the `MUTABLE` hit on `tests/Server.Tests/ParseThreadChunkTests.fs:86` and no source line over 100 characters or function over 40 lines.
- File line counts: `src/Shared/GraphOnlyChangeChunks.fs` is 276 lines, `src/Server/ParseThread.fs` is 372 lines, and `src/Server/ServerRunRegistry.fs` is 230 lines.

## 2. Spec

- **Wrong** — One job and Process step 2 of 22 — Pace File Parse posts in ownership-complete chunks: `attachNewChildren` in `src/Shared/GraphOnlyChangeChunks.fs` (lines 168–192) emits one `Op.Replace` per child instead of batching siblings up to `maxOps`, creating `O(N^3)` apply cost and `O(N^2)` EventLog growth on wide parents so accepted files up to 50,000 UTF-16 code units can still time out under the 8,000 ms bound.
- **Wrong** — Process step 2 (`splitOwnershipComplete`): `packComplete` in `src/Shared/GraphOnlyChangeChunks.fs` (lines 149–150) falls back to `split (List.rev chunkRev @ ops)` on `applyParse graph [ op ] -> Error _`, discarding all already-packed `chunks`. Because `packComplete` applies one op at a time, multi-op invariants in `prelude` (`ViewModelDeleteOps.planFromClassified` lines 508–529 in [ViewModelDeleteOps](src/Shared/ViewModelDeleteOps.fs) emitting `promoteOps` before `removeOps` for `LocalDeleteWithPromotion`, or warm reparents where destination `Replace` precedes source in GUID order) fail single-op ownership validation and drop prior chunks.
- **Wrong** — Process step 2 (ownership completeness on warm reparents, `deleteOps`, and `Ref` edges): `rewrite` in `src/Shared/GraphOnlyChangeChunks.fs` (lines 247–251) partitions `Op.Replace` only by `mentionsNew`, splitting warm reparents of an existing Node across `prelude` and `childReplaces` (failing dual-owner validation in `prelude` or detaching an existing Node across chunks); `applyOrSame` (lines 91–94) silently swallows `Error _` while `replaceTo` (lines 121–131) still emits the broken `Replace`; `packComplete` can cut `prelude` between `removeOps` and `trashPhaseOps`, leaving deleted existing Nodes detached between chunks; `detachedCreated` (lines 55–60) and `attachNewChildren` (line 179) inspect `graph.parentByChild` instead of `graph.ownerParentByChild`, letting a `Ref` edge visited before the `Owner` parent count as owned or attached.
- **Wrong** — Process step 3 and step 4 (parse stop between chunks): `drainBackground` (lines 205–208) and `stopAll` (lines 211–221) in `src/Server/ServerRunRegistry.fs` run `ParseUnblock` (`noteParseStopped`), join `gambol-parse` (which exits `runUntilStop`, lines 153–168 of `src/Server/ParseThread.fs`, while `parseOne` and `postChunksPaced` continue on the ThreadPool), and then call `clearParseStopped ()`. When `postChunksPaced` (lines 266–291) resumes from `postChunk` or `afterSlice`, `parseIsStopped ()` reads `false` and posts more chunks into a stopped or disposed mailbox.
- **Partial** — Process step 2 (`startParents` lines 222–233 and `walkParent` lines 194–220 in `src/Shared/GraphOnlyChangeChunks.fs`): `startParents` filters only by immediate `ownerParentByChild`, so an unchanged intermediate parent puts both ancestor and descendant in `starts`, making `walkParent` traverse unchanged subtrees and visit descendant targets twice.
- **Partial** — Process step 2 (`SetUpdateTime` on final chunk): if `packComplete` cuts right before `stamps`, the final chunk holds only `[Op.SetUpdateTime]`. When disk `mtime` equals `fileId.updateTime` (touched by a prior chunk) at DB precision, `applySetUpdateTime` (lines 396–413 in [History](src/Shared/History.fs)) returns `ApplyResult.Unchanged`, which `applyOneEvent` (lines 43–44 in [DbAgentPost](src/Server/Core/DbAgentPost.fs)) rejects with `"Unchanged submission is rejected."`.
- **Wrong** — [Files](doc/user/reference/commands/files.md) (line 29) marks `[x] Load of a File whose text is at most 50,000 UTF-16 code units finishes with the Nodes built`, which does not hold while `attachNewChildren` is `O(N^3)`.
- **Extra** — `packComplete` in `src/Shared/GraphOnlyChangeChunks.fs` (lines 157–166) lets a chunk grow past `maxOps` until the create bundle attaches (up to `maxOps + 3`); user to decide whether `<= maxOps` is strict.
- **Extra** — `splitOwnershipComplete` in `src/Shared/GraphOnlyChangeChunks.fs` (line 274) falls back to naive `split` when `rewrite` returns `Error`; user to decide whether fallback should stay or fail explicitly.
- **Unnamed** — `ParsePacing` (lines 253–255), `ParseNotice` (lines 258–260), `postChunksPaced` (lines 266–291), and `postParseOpsPaced` (lines 295–322) in `src/Server/ParseThread.fs` are global types or functions not named by 22 — Pace File Parse posts in ownership-complete chunks; user to decide whether to keep them public or make them `internal`.

## 3. Arch

- No findings.
- Story path 17 **Emit Changes** still posts File Parse and Directory reconcile ops through `ParseThread.postParseOps` and the Graph-only Change door.

## 4. Tests

- `scripts/check-test.sh 16189` printed `DONE` and `/tmp/ambit-full-suite-20261226-153612.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 855, skipped 1, failed 0 (Duration: 1 m 57 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1999, skipped 4, failed 0 (Duration: 30 s). The skips are ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, ``Gambol.Shared.Tests.WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``, and ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``.
- ``parse stop between chunk posts leaves committed chunks and Unparsed file`` in [Parse thread chunk tests](tests/Server.Tests/ParseThreadChunkTests.fs) (lines 148–198) calls `postChunksPaced` with a local `ref false` fake `ParsePacing` instead of exercising `ParseThread.postParseOps`, `startInner`, or `ServerRunRegistry.drainBackground` and `parseIsStopped`, so it misses the `clearParseStopped` race.
- ``parse chunk post failure keeps committed ops and converges on retry`` in `tests/Server.Tests/ParseThreadChunkTests.fs` (lines 67–145) calls `postChunksPaced` directly with a fake `postChunk` and posts `Notice.NodeParsing` and `Notice.NodeParsed` manually instead of going through `postParseOps` and `afterPost`.
- [Graph only change chunks tests](tests/Shared.Tests/GraphOnlyChangeChunksTests.fs) exercises only 40–90 items and does not assert bounded `Op.Replace` count or timing on a wide sibling list or a 50,000-code-unit input, nor warm reparents, `deleteOps` (`LocalDeleteWithPromotion` or `TRASH` split), `Ref`-before-`Owner`, or standalone `SetUpdateTime` final-chunk handling.
- Helper `nestedMarkdown`, `outlineTexts`, `createdIds`, and `detachedCreated` live in [Parse chunk test helpers](tests/Shared.Tests/ParseChunkTestHelpers.fs).
- Helper `requireOk`, `stubMarkdownFile`, `applyChunks`, `assertPrefixesAttached`, `stampOp`, and `hasStamp` live in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`.
- Helper `requireOk`, `stateOf`, `postGraph`, `seedFile`, `hasNotice`, `parseState`, and `applyParse` live in `tests/Server.Tests/ParseThreadChunkTests.fs`.
- Helper `ParseApplyHelpers.applyGraphOnly` and `applyNodeParsed` live in [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs).
- Helper `FileNodeOps.planCreateWorkspace` and `planCreateOwnedFile` live in [File node ops](src/Shared/FileNodeOps.fs).
- Helper `createAdmittedFile` and `newTempDir` live in [Test backend](tests/Server.Tests/TestBackend.fs).

## 5. Miss

- **Wrong — per-child `Op.Replace` `O(N^3)` blowup and `O(N^2)` EventLog growth**: `attachNewChildren` and `packComplete` in `src/Shared/GraphOnlyChangeChunks.fs`. Test belongs in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`.
- **Wrong — `packComplete` drops packed `chunks` on `Error` and validates one op at a time**: `packComplete` in `src/Shared/GraphOnlyChangeChunks.fs`. Test belongs in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`.
- **Wrong — warm reparents, `deleteOps` splits, `applyOrSame` swallowing `Error`, and `parentByChild` vs `ownerParentByChild`**: `rewrite`, `attachNewChildren`, `detachedCreated`, `applyOrSame`, and `packComplete` in `src/Shared/GraphOnlyChangeChunks.fs`. Test belongs in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`.
- **Wrong — shutdown race in `ServerRunRegistry.parseStopped` / `clearParseStopped`**: `clearParseStopped`, `noteParseStopped`, `parseIsStopped`, `drainBackground`, and `stopAll` in `src/Server/ServerRunRegistry.fs`; `startInner`, `postChunksPaced`, `postParseOps`, and `bootCore` in `src/Server/ParseThread.fs`. Test belongs in `tests/Server.Tests/ParseThreadChunkTests.fs`.
- **Partial — redundant subtree walks in `startParents` and `walkParent`**: `startParents` and `walkParent` in `src/Shared/GraphOnlyChangeChunks.fs`. Test belongs in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`.
- **Partial — standalone `[Op.SetUpdateTime]` final chunk can fail with `Unchanged`**: `rewrite` and `packComplete` in `src/Shared/GraphOnlyChangeChunks.fs`. Tests belong in `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs` and `tests/Server.Tests/ParseThreadChunkTests.fs`.
- **Wrong — parse-stop test bypasses real stop wiring**: ``parse stop between chunk posts leaves committed chunks and Unparsed file`` in `tests/Server.Tests/ParseThreadChunkTests.fs`.
- **Wrong — premature `[x]` claim and broken links in docs**: `doc/user/reference/commands/files.md` (line 29) and `plan/parse-thread/issues/22-pace-file-parse-posts-in-ownership-complete-chunks/22-doc.md` (lines 15 and 17); re-check in Doc step after build passes.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `LazyLoadReconciliationServer.postChangeOrders` still chunks with naive `GraphOnlyChangeChunks.split`.
- **Fix.** A follow-up can switch that path to `splitOwnershipComplete` after 22 — Pace File Parse posts in ownership-complete chunks lands.
- **Problem.** `replaceOwnerMaps` (`ownerEdgesTo`) in `src/Shared/GraphBuild.fs`, `introducedReplaceChildren` in `src/Shared/GraphQuery.fs`, and `introducedChildren` in `src/Shared/ChangeValidation.fs` each run `O(k^2)` list scans on a single `Op.Replace` of `k` children.
- **Fix.** A follow-up can index `newChildren` and `oldChildren` with `Map` or `Set` so large non-append `Op.Replace` ops stay `O(k log k)`.

## Fix brief

- `src/Shared/GraphOnlyChangeChunks.fs`: `splitOwnershipComplete`, `rewrite`, `packComplete`, `attachNewChildren`, `walkParent`, `startParents`, `detachedCreated`, `applyOrSame`
- `src/Server/ParseThread.fs`: `startInner`, `postChunksPaced`, `postParseOpsPaced`, `postParseOps`, `bootCore`
- `src/Server/ServerRunRegistry.fs`: `parseStopped`, `clearParseStopped`, `noteParseStopped`, `parseIsStopped`, `drainBackground`, `stopAll`
- `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`: the three chunk facts and helpers
- `tests/Server.Tests/ParseThreadChunkTests.fs`: `posted` counter (`mutable` removal) and the two chunk/stop facts
- `plan/parse-thread/issues/22-pace-file-parse-posts-in-ownership-complete-chunks/22-doc.md` and `doc/user/reference/commands/files.md`: link and claim updates in the Doc step once build passes
