# 20 — Load of a mid-size markdown File times out
**Status**: investigate
One job: A user Loads an Unparsed markdown File Node of about 200 lines, and Parse finishes with the Nodes built instead of the message "change processing timed out".

Alan reported this on 2026-12-12 after [PR 722](https://github.com/abaljeu/ambit/pull/722) landed (fb01af94). In his life/moving folder, Load of the File `decluttering.md` shows "change processing timed out". Before 19 — Load parse failure is not silent, that failure was silent, so the timeout may have been there before PR 722. The message is the reason that 19 now shows.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[ ] **Field report** — On 2026-12-12 Alan Loaded `decluttering.md` in the life/moving folder. The error is "change processing timed out".
[ ] **The File** — `decluttering.md` in abaljeu/life `moving/` has 230 lines, 200 of them non-blank, 12,176 bytes, and no pipe tables at commit 561fe6b. Its structure is in [20 — Investigate](20-investigate.md). The tables went out of the File at commits 1b5993e and e6b5326. The version at 1b5993e has 55 pipe-table lines in five tables. Which version Alan's tab held is unknown.
[ ] **Timeout source** — `CoreMailboxEvents.runBounded` in `src/Server/Core/CoreMailboxEvents.fs` returns `Error "change processing timed out"` when its Task does not finish within `ChangeProcessingTimeoutMs`, which is 8000.
[ ] **Bounded stages** — `src/Server/Core/DbAgentPost.fs` wraps four steps in `runBounded`: `applyBatch` in `processPostEvents`, the projection write in `runProjection`, the event write in `appendPersistedEvent`, and the submission read `findSubmissionEvent` in `src/Server/Core/DbAgentHistory.fs`.
[ ] **Parse post** — `postParseOps` in `src/Server/ParseThread.fs` mints one Change with every op of the File and posts it with `CoreDoor.postGraphOnly`. On Error it posts `Notice.ParseFailed` with that text. `parseFailedMessage` in `src/Shared/SyncLogic.fs` shows it.
[ ] **Chunked posts elsewhere** — `GraphOnlyChangeChunks.split` in `src/Shared/GraphOnlyChangeChunks.fs` limits a Change to 80 ops. Only `LazyLoadReconciliationServer.fs` uses it. [Graph-only reconcile chunks](plan/roadmap/reports/graph-only-reconcile-chunk.md) records that a 1119-op Change timed out and an 80-op Change is asserted under 2000 ms.
[ ] **Op count** — A cold read of the current File makes about 250 Nodes. A Python count of the sentence splits of `splitLineSentences` in `src/Shared/documents/MdOutline.fs` gives 200 file lines plus 50 sentence tails. The op count is not measured. It is about two to three ops per Node plus one Replace per parent.
[ ] **Apply speed** — Applying 2000 NewNode ops through `History.apply` is held under a budget by `LargeChangeApplyTests` in `tests/Shared.Tests`. So the in-memory apply of 250 Nodes is not slow on its own.
[ ] **Projection** — `DatabaseProjection.commands` sends one batched statement per kind (UNNEST), so the row count does not set the number of statements.
[ ] **Other tickets** — [04 — Markdown parse handles tables](plan/document-formats/issues/04-markdown-parse-handles-tables/04-markdown-parse-handles-tables-ticket.md) and [19 — Load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-load-parse-failure-is-not-silent-ticket.md) are Status `try`. Neither changes the post or the bound.

### Reference

[ ] [Bug-fix sequence](plan/context/bug-fix-sequence.md)
[ ] [20 — Investigate](20-investigate.md) — the notes from reading the code and the File.
[ ] [Changes post timeout](plan/roadmap/reports/changes-post-timeout.md) and [fix-dbagent-persist-wrapping](plan/single-event-source/reports/fix-dbagent-persist-wrapping.md) — earlier causes of the same message.
[ ] `GLOSSARY.md` terms Load, Parse, Unparsed, File Node, user

## Do not load

[ ] The pipe-table reader in `src/Shared/documents/MdRead.fs`. The current File has no table, and the notes found no loop that fails to advance.
[ ] The silence of a parse Error. That is 19 — Load parse failure is not silent.
[ ] The Trash name conflict that Ambot2 is looking into. That error is a different message.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Investigate on a cloud agent that has Postgres. Never run it on the box. Post the Parse ops of `decluttering.md` through the same path as `postParseOps`, and print the elapsed milliseconds of each of the four bounded stages, for the cold read of the current File and for the warm read of the current text over a graph that holds the 1b5993e text. Print the op count too.
3. [ ] Investigate also posts a File of 100 lines and a File of 400 lines, and reports at which size the bound is exceeded. This separates "size of the Change" from "something specific to this File".
4. [ ] Investigate rewrites `20-investigate.md` with the confirmed cause, the stage that exceeded 8000 ms, and the smallest fix. If the cause is not what this ticket says, it corrects Inputs and Process here. It changes no source code. It sets Status to `build`.

## Outputs

[ ] `20-investigate.md` with the measured times and the cause.

## Stop when

[ ] Rewrite `20-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
