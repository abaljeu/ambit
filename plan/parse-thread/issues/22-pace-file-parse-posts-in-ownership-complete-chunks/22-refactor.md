# 22 — Pace File Parse posts in ownership-complete chunks

Ticket: [22 — Pace File Parse posts in ownership-complete chunks](22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md)

Spec: [Parse thread spec](../../spec.md)

Arch: [Parse thread architecture](../../arch.md)

Review: [22 — Pace File Parse posts in ownership-complete chunks](22-review.md)

Check: pass

## 1. Linear op list

[x] `prependOps` in [Graph only change chunks](../../../../src/Shared/GraphOnlyChangeChunks.fs) conses each new op onto a reverse accumulator.
[x] `attachNewChildren` and `walkParent` pass `emittedRev` and call `prependOps` for each bundle, reorder, and attach `Replace`.
[x] `rewrite` reverses `attachedRev` once, then concatenates prelude, attached ops, and stamps.
[x] `prependOps` is lines 133–135 (3 lines).
[x] `attachNewChildren` is lines 168–193 (26 lines).
[x] `walkParent` is lines 194–221 (28 lines).
[x] `rewrite` is lines 243–263 (21 lines).

## 2. Parse post arguments

[x] `ParsePacing` in [Parse thread](../../../../src/Server/ParseThread.fs) holds `pace` and `isStopped`.
[x] `ParseNotice` holds `postNotice` and `nodeId`.
[x] `postChunksPaced` takes `notice`, `postChunk`, `pacing`, and `chunks`. That is four arguments.
[x] `postParseOpsPaced` takes `notice`, `handle`, `pacing`, and `ops`. That is four arguments.
[x] `postParseOps` keeps `postNotice`, `handle`, `nodeId`, and `ops`, and builds `ParseNotice` plus `parseRunPacing`.
[x] `postChunksPaced` is lines 266–291 (26 lines).
[x] `postParseOpsPaced` is lines 295–323 (29 lines).

## 3. Shared test helpers

[x] Shared.Tests and Server.Tests are separate assemblies. Server.Tests already compiles linked Shared.Tests helper files, including `SpecialNodeTestHelpers.fs`.
[x] `nestedMarkdown`, `outlineTexts`, and `detachedCreated` live in [Parse chunk test helpers](../../../../tests/Shared.Tests/ParseChunkTestHelpers.fs).
[x] Server.Tests links that file the same way as the other Shared.Tests helpers.
[x] [Graph only change chunks tests](../../../../tests/Shared.Tests/GraphOnlyChangeChunksTests.fs) and [Parse thread chunk tests](../../../../tests/Server.Tests/ParseThreadChunkTests.fs) open `ParseChunkTestHelpers`.

## 4. Tests

[x] ``ownership-complete parse chunks attach every new node before maxOps`` passed.
[x] ``warm parse ops chunk prefixes stay valid and match unchunked graph`` passed.
[x] ``single-parent sibling list splits into ownership-complete chunks`` passed.
[x] ``parse chunk post failure keeps committed ops and converges on retry`` passed.
[x] ``parse stop between chunk posts leaves committed chunks and Unparsed file`` passed.
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~GraphOnlyChangeChunks" shared` passed 7, failed 0.
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~ParseThreadChunk" server` passed 2, failed 0.
[x] `scripts/agent-test.sh --filter` for the NodeParsing and ParseFailed notice tests on `server` passed 3, failed 0.

## 5. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` prints `tests/Server.Tests/ParseThreadChunkTests.fs:86 MUTABLE` and exits 1. The F# source rule skips tests. That line is `let mutable posted = 0`.
[x] The scan of source printed no line over 100 characters and no function over 40 lines.
[x] `GraphOnlyChangeChunks.fs` is 276 lines. `ParseThread.fs` is 372 lines.

## 6. Overview

[x] Status is `doc`.
[x] [Projects overview](../../../index.md) lists [Parse thread](../../project.md) first.
[x] The next ticket stays [08 — Re-enable recursive update: enqueue on MarkUnparsed](../08-re-enable-recursive-update-enqueue-on-markunparsed.md).
