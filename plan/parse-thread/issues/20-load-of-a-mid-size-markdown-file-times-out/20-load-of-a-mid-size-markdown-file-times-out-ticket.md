# 20 — Load of a mid-size markdown File times out
**Status**: refactor
One job: A user Loads an Unparsed markdown File Node of about 200 lines, and Parse finishes with the Nodes built instead of the message "change processing timed out".

Alan reported this on 2026-12-12 after [PR 722](https://github.com/abaljeu/ambit/pull/722) landed (fb01af94). In his life/moving folder, Load of the File `decluttering.md` shows "change processing timed out". Before 19 — Load parse failure is not silent, that failure was silent, so the timeout may have been there before PR 722. The message is the reason that 19 now shows.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[x] **Field report** — On 2026-12-12 Alan Loaded `decluttering.md` in the life/moving folder. The error is "change processing timed out".
[x] **The File** — `decluttering.md` in abaljeu/life `moving/` has 230 lines, 200 of them non-blank, 12,176 bytes, and no pipe tables at commit 561fe6b. The measured stand-in is generated to that shape: 242 lines, 12 headings, 138 list items, 267 Nodes. The life file was not in this checkout. Structure and times are in 20 — Investigate.
[x] **Timeout source** — `CoreMailboxEvents.runBounded` in `src/Server/Core/CoreMailboxEvents.fs` returns `Error "change processing timed out"` when its Task does not finish within `ChangeProcessingTimeoutMs`, which is 8000.
[x] **Bounded stages** — `src/Server/Core/DbAgentPost.fs` wraps four steps in `runBounded`: `applyBatch` in `processPostEvents`, the projection write in `runProjection`, the event write in `appendPersistedEvent`, and the submission read `findSubmissionEvent` in `src/Server/Core/DbAgentHistory.fs`.
[x] **Parse post** — `postParseOps` in `src/Server/ParseThread.fs` mints one Change with every op of the File and posts it with `CoreDoor.postGraphOnly`. On Error it posts `Notice.ParseFailed` with that text. `parseFailedMessage` in `src/Shared/SyncLogic.fs` shows it.
[x] **Measured times** — A cold post of 233, 523, and 904 ops finished in 64, 47, and 66 ms. The longest bounded step was apply at 26 ms. The 8000 ms bound stayed idle. The same post of a rewritten file (warm) stayed under 135 ms, and warm apply stayed in the cold band.
[x] **Op count** — The 242-line cold file makes 523 ops: NewNode 267, Replace 105, SetClasses 150, SetUpdateTime 1. The 108-line file makes 233 ops. The 417-line file makes 904 ops.
[x] **Scaling** — Apply grows in line with the op count (10, 19, and 26 ms). Projection stays between 5 and 17 ms. The Change event write is 3, 5, and 7 ms. The submission read is 0 or 1 ms.
[x] **Inside apply** — `ChangeAmendment.applyPosted` is almost all of apply on an empty graph. History apply and `validateOwnershipSemantics` split that time about in half. The ownership check builds an owner index from the whole `childMap` once per Change. On an empty graph, skipping that index would save about 10 ms on the 242-line file.
[x] **Large-graph times** — The same post on graphs of 10,008, 100,008, and 1,000,008 nodes is in [20 — Investigate](20-investigate.md). On the 100,008-node graph the 242-line ownership check is 716 ms and apply is 749 ms. On the 1,000,008-node graph that check is 9,864 ms, the apply wrapper returns at 8,001 ms, and the post text is "change processing timed out". History apply, the projection, the event write, and the submission read stay in tens of milliseconds while the post lands.
[x] **Scoped owner index** — A map from child id to every Owner parent, updated by the Owner edges the Change adds and removes, then read for the children the Change touches, checks the 242-line parse in about 3 ms on 100,008 nodes and about 4 ms on 1,000,008 nodes. The current check on those graphs is 716 ms and 9,864 ms. `ownerParentByChild` stores one Owner parent. The check needs every Owner parent so a second Owner edge stays an error.
[x] **Other tickets** — [04 — Markdown parse handles tables](plan/document-formats/issues/04-markdown-parse-handles-tables/04-markdown-parse-handles-tables-ticket.md) and [19 — Load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-load-parse-failure-is-not-silent-ticket.md) are Status `try`. Neither changes the post or the bound.

### Reference

[ ] [Bug-fix sequence](plan/context/bug-fix-sequence.md)
[x] [20 — Investigate](20-investigate.md) — the measured times, the linear scaling, and the apply split.
[ ] [Changes post timeout](plan/roadmap/reports/changes-post-timeout.md) and [fix-dbagent-persist-wrapping](plan/single-event-source/reports/fix-dbagent-persist-wrapping.md) — earlier causes of the same message.
[ ] `GLOSSARY.md` terms Load, Parse, Unparsed, File Node, user

## Do not load

[ ] The pipe-table reader in `src/Shared/documents/MdRead.fs`. The current File has no table, and the notes found no loop that fails to advance.
[ ] The silence of a parse Error. That is 19 — Load parse failure is not silent.
[ ] The Trash name conflict that Ambot2 is looking into. That error is a different message.

## Process

1. [x] Investigate posted the Parse ops through `postParseOps` against Postgres, for a cold file near 100, 230, and 400 lines, and for a warm rewrite of each, then for the 242-line file and a 1,000-node parse on graphs of about 10,000, 100,000, and 1,000,000 nodes. The times are in 20 — Investigate.
2. [x] Build keeps an owner index on the graph. Each child id maps to every Owner parent. An edit that adds or removes an Owner edge updates that index in the same place it updates `ownerParentByChild`. `validateOwnershipSemantics` in `src/Shared/ChangeValidation.fs` reads that index for the children in `childIdsScope`. A second Owner parent stays an error. A missing Owner stays an error. A shape Change keeps its current scope, so a distant ownership error stays outside that Change. `validateOwnership` uses the same index for the owner checks. The duplicate-name scan stays on that no-scope call. Write `20-build.md`.

Targeted tests. Run these.

- `scripts/agent-test.sh --filter FullyQualifiedName~validateOwnership shared`
- `scripts/agent-test.sh --filter FullyQualifiedName~childOwnership shared`
- The new shared test this build adds. It updates the index when an Owner edge is added, and it still reports a second Owner edge and a missing Owner.

## Outputs

[x] `20-investigate.md` with the measured times and the cause.
[x] `src/Shared/Model.fs` — `Graph.ownerParentsByChild` maps each child id to every Owner parent.
[x] `src/Shared/GraphBuild.fs` — `fromNodes`, `fromExtracted`, and `appendChildren` update that map where they update `ownerParentByChild`.
[x] `src/Shared/ChangeValidation.fs` — `validateOwnershipSemantics` reads that map for the children in scope.
[x] `tests/Shared.Tests/HistoryTests.fs` — ``ownerParentsByChild records an added Owner edge and validateOwnership rejects a second Owner and a missing Owner`` reads `Graph.ownerParentsByChild` after `Graph.replace` appends an Owner edge, and reads `ChangeValidation.validateOwnership` for a second Owner edge and a missing Owner.

## Stop when

[ ] `20-build.md` carries `Check: pass`, or `Check: fail: <why>`, or `STOP: <fact>.` Then ask.
