# 20 — Investigate: Load of a mid-size markdown File times out

Status of this file: first reading only. The code and the File were read on the box. Nothing was run, because the box has no Postgres. The cause is not confirmed. Step 2 and step 3 of the ticket Process finish it.

## The File

Found at `/workspace/life/moving/decluttering.md`, a clone of abaljeu/life. A copy is at `/workspace/moving-md-check/fmt/decluttering.md` and is identical. At commit 561fe6b it has:

- 230 lines, 200 non-blank, 12,176 bytes, longest line 385 characters.
- No pipe table. Commits 1b5993e (2026-12-12 09:37 Toronto time) and e6b5326 (10:03) replaced them. The 1b5993e text has 55 pipe-table lines in five tables: a three-column dates table (7 lines), a four-column truck table (4), a three-column category table (15), a two-column day table (16), and a three-column budget table (13). Cells hold apostrophes, en dashes, parentheses and long text, and no pipe inside a cell.
- 12 headings, 138 list items down to two levels (indents of two spaces), 50 plain lines, a quote block of five lines, and URLs on their own lines.
- 50 sentence tails by the rule in `splitLineSentences` (a full stop, question mark or exclamation mark, then a space and one more character). "St. Vincent de Paul" counts as a stop.

Which text was in Alan's tab is unknown. The table version came first on disk, so his Ambit may still hold Nodes from the table version.

## Where the message comes from (confirmed by reading)

- `CoreMailboxEvents.runBounded` (`src/Server/Core/CoreMailboxEvents.fs`, lines 26 to 36) runs a function on a Task, waits with `Task.WaitAny` for `ChangeProcessingTimeoutMs` (line 18, 8000 ms), and returns `Error "change processing timed out"` on timeout.
- It is called at four places: `runProjection` (`DbAgentPost.fs` line 130), `processPostEvents` around `applyBatch` (line 253), `appendPersistedEvent` (line 298), and `findSubmissionEvent` (`DbAgentHistory.fs` line 114).
- A Parse reaches that code through `ParseThread.parseFile` (line 80), then `postParseOps` (line 241), then `CoreDoor.postGraphOnly`. `postParseOps` posts one Change with all ops. On Error it posts `Notice.ParseFailed(nodeId, err)` (line 256). Before PR 722 the client did not show that notice on Load. `SyncLogic.parseFailedMessage` (line 86) now does. So the timeout is probably not new. It is newly visible.

## What the box can rule out (confirmed by reading and by a script)

- A loop that does not advance. `splitLineSentences` moves at least two characters per cut. The fold in `MdRead.fs` is one pass over the lines. A Python copy of the sentence rule ran to the end on the File and gave 50 tails.
- Table parsing. The current File has no table. The table reader was not the failing stage for the older text either, because planning runs on the parse thread and the 8000 ms bound only covers the apply, projection and event steps.
- Slow in-memory apply. `LargeChangeApplyTests` holds 2000 NewNode ops under a budget.
- Many projection statements. `DatabaseProjection.commands` uses batched UNNEST statements.

## What is left (suspected, in order)

1. The Change is big and one of the stages that needs Postgres is slow for it. About 250 Nodes means about 400 to 550 ops (estimate). A 1119-op Change is known to have timed out, and an 80-op Change is known to be fast. This File sits between. The Parse post is one Change and is not chunked, although `GraphOnlyChangeChunks.split` exists for the same reason. If this is the cause, the smallest fix is to post the Parse ops in chunks of 80 through `GraphOnlyChangePost.postChunks`, with the File still Unparsed until the last chunk applies. The partial-chunk risk is written in `plan/core-creation/reports/background-file-parse-facts.md`.
2. A stage that waits instead of working: the event write waits on a lock in the events table, or the database is slow from a remote host. [fix-dbagent-persist-wrapping](plan/single-event-source/reports/fix-dbagent-persist-wrapping.md) shows that a lock gave this same message. Size would not matter then, and the same File would succeed at another time.
3. A warm read over the old table Nodes. The diff deletes the table Nodes into the trash and creates new ones, which makes more ops. This is only a bigger version of suspect 1.

The easiest way to tell suspect 1 from suspect 2 is to Load another File of similar or larger size in the same folder. `furniture-options.md` in life/moving is 378 non-blank lines. If it Loads, suspect 1 is weak. If a small File also times out, suspect 2 is likely. Alan has not tried it.

## The smallest fix so far

None yet. The ticket Process steps 2 and 3 name the measurement that picks between chunking the Parse post and something else.
