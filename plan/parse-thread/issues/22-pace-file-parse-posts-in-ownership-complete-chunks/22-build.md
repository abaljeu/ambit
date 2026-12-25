# 22 — Pace File Parse posts in ownership-complete chunks build

Ticket: [22 — Pace File Parse posts in ownership-complete chunks](22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md)

## Index

`GraphOnlyChangeChunks.splitOwnershipComplete` rewrites a File Parse or Directory reconcile `Op list` so each created Node is attached before the next chunk boundary. `SetName` and `SetClasses` stay with their `NewNode`. Warm field ops and delete Replaces run first. Child attaches walk parent-before-child. A parent with more than `maxOps` new children receives sequential `Replace` ops whose `oldChildren` is the current full list. `History.applyReplace` applies those at index 0, so each append keeps prior siblings. `SetUpdateTime` stays on the final chunk. Chunk size uses `GraphOnlyChangeChunks.maxOps`.

`ParseThread.postParseOps` reads the live Graph, posts each ownership-complete chunk through `CoreDoor.postGraphOnly`, paces with `ServerRunRegistry.afterSlice` between accepted chunks, and stops when `ServerRunRegistry.parseIsStopped` is true. Empty ops still return `Ok ()` with no Change. A chunk Error posts `Notice.ParseFailed` and returns `Error`, so `finishParse` stays off and the File stays Unparsed. `DocumentParseLimits` stays 50,000 UTF-16 code units / 100,000 bytes.

## Tests

- ``ownership-complete parse chunks attach every new node before maxOps`` passed.
- ``warm parse ops chunk prefixes stay valid and match unchunked graph`` passed.
- ``single-parent sibling list splits into ownership-complete chunks`` passed, including a Directory reconcile of 90 files.
- ``parse chunk post failure keeps committed ops and converges on retry`` passed.
- ``parse stop between chunk posts leaves committed chunks and Unparsed file`` passed.
- `scripts/agent-test.sh --filter` for the shared chunk tests passed 7, including the three new shared tests, the Directory reconcile asserts, and the existing `split` tests.
- `scripts/agent-test.sh --filter` for the server chunk tests passed 4, including the two new server tests and the existing NodeParsing / ParseFailed notices.

Source files under `src/`: 3. Test files changed or added: 3. Named tests added: 5, as Alan asked on 2026-12-25.

## Check

Check: pass
