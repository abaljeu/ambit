# 22 — Pace File Parse posts in ownership-complete chunks build

Ticket: [22 — Pace File Parse posts in ownership-complete chunks](22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md)

## Index

`GraphOnlyChangeChunks.splitOwnershipComplete` in `src/Shared/GraphOnlyChangeChunks.fs` uses a fast path for empty and `<= maxOps` inputs, then partitions `SetUpdateTime` stamps, groups each created Node's `NewNode` or `NewSpecialNode` and field ops into a bundle, keeps existing-node field ops first, balances existing `Op.Replace` ops (including `LocalDeleteWithPromotion`, `MoveToTrash`, and warm reparents between existing parents) with `futureAdds`, batches new Owned children per parent up to `maxOps - stamps.Length` ops per chunk (so wide sibling lists emit one `Op.Replace` per chunk instead of one per child), moves existing Owned children onto new parents atomically with `adoptMovedChildren`, attaches `Ref` edges after all `Owner` edges land, and folds `SetUpdateTime` onto the final non-stamp chunk so `SetUpdateTime` is never standalone and every chunk stays `<= maxOps`. Unchanged subtrees are skipped and each parent is visited once. On malformed input with unattached created Nodes or unconsumed moves, it falls back to `split ops` over the full original list.

`src/Server/ServerRunRegistry.fs` is reverted to `origin/staging` to remove the process-wide unsynchronized `parseStopped` flag. `ParseThread.startInner` in `src/Server/ParseThread.fs` captures a per-thread `TaskCompletionSource<unit>` stop task in `AsyncLocal<Task option>` inside `runUntilStop`, so `postChunksPaced` observes the exact thread's monotonic stop signal even after `ServerRunRegistry.drainBackground ()` joins `gambol-parse` and shuts down the mailbox. `postChunksPaced` uses stop-cancellable async pacing (`Task.Delay` raced with `stopTask`), checks `isStopped` before and after each chunk and pace, suppresses `Notice.ParseFailed` on stop, and leaves `finishParse` off when stopped or failed. Helper types `ParsePacing`, `ParseNotice`, `postChunksPaced`, `postParseOpsPaced`, and `postParseOpsWithPace` are `internal`. `bootCore` reuses `postParseOps postNotice parseHandle`.

## Tests

- ``ownership-complete parse chunks attach every new node before maxOps`` passed (strict `<= maxOps`, non-standalone `SetUpdateTime` including exact `maxOps` boundary, `ownerParentByChild` check on every prefix, outline match).
- ``warm parse ops chunk prefixes stay valid and match unchunked graph`` passed (warm artifact rewrite with `SetUpdateTime`, surviving existing nodes stay Owned on every prefix, warm reparents in both orders plus brand-new parent and unchanged intermediate parent, `LocalDeleteWithPromotion`, and `Ref`-before-`Owner`).
- ``single-parent sibling list splits into ownership-complete chunks`` passed (500 markdown siblings and Directory reconcile of 90 files + 15 subdirectories, strict `<= maxOps`, total `Op.Replace` ops `<= chunks.Length`, zero detached created Nodes).
- ``parse chunk post failure keeps committed ops and converges on retry`` passed (no `mutable`, same-timestamp `SetUpdateTime` on warm retry accepted, `Notice.ParseFailed`, no `Notice.NodeParsed`, File Unparsed, warm retry converges with distinct child ids).
- ``parse stop between chunk posts leaves committed chunks and Unparsed file`` passed (real `ParseThread.start` + `ServerRunRegistry.drainBackground ()` shutdown race gated with `TaskCompletionSource`, no sleep, returns `Error "parse stopped"`, no `Notice.NodeParsed` or `Notice.ParseFailed`, File Unparsed, zero detached created Nodes).
- `scripts/agent-test.sh --filter "FullyQualifiedName~GraphOnlyChangeChunks" shared`: 7 passed, 0 failed (1 s).
- `scripts/agent-test.sh --filter "FullyQualifiedName~ParseThreadChunk|FullyQualifiedName~ParseThreadLoad|FullyQualifiedName~NodeEventExpand" server`: 55 passed, 0 failed (10 s).
- `python3 scripts/standards-scan.py --diff origin/staging`: exit 0.

Source files changed vs `origin/staging`: 2 (`src/Shared/GraphOnlyChangeChunks.fs`, `src/Server/ParseThread.fs`). Test files changed or added: 3 (`tests/Shared.Tests/ParseChunkTestHelpers.fs`, `tests/Shared.Tests/GraphOnlyChangeChunksTests.fs`, `tests/Server.Tests/ParseThreadChunkTests.fs`). Named tests added: 5, as Alan asked on 2026-12-25.

## Check

Check: pass
