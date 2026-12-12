# 20 — Load of a mid-size markdown File times out
**Status**: build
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
[x] **Inside apply** — `ChangeAmendment.applyPosted` is almost all of apply. History apply and `validateOwnershipSemantics` split that time about in half. The ownership check builds an owner index from the whole `childMap` once per Change. Skipping that index would save about 10 ms on the 242-line file.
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

1. [x] Investigate posted the Parse ops through `postParseOps` against Postgres, for a cold file near 100, 230, and 400 lines, and for a warm rewrite of each. The times and the apply split are in 20 — Investigate.
2. [ ] Build writes `20-build.md` with the line `STOP: a cold parse post of a 417-line markdown file finished in 66 ms, and apply has no order-of-magnitude saving.` Change no source code.

## Outputs

[x] `20-investigate.md` with the measured times and the cause.

## Stop when

[ ] Rewrite `20-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
