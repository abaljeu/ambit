# 05 — A top-level heading takes no children
**Status**: build
One job: A person Parses a markdown File, and a top-level `#` heading takes no children. The lines after it sit at the File level beside it. `##` through `######` sit one level shallower than their `#` count and keep today's nesting. The job is Alan's ask on 2026-12-18.

Type: coding
Blockers: none

## Decisions

1. Alan, 2026-12-18: re-parse needs no change. The existing code already handles changes to structure.
2. Alan, 2026-12-18: there is no change to how a line is parsed. There is exactly one change to how lines get organized in hierarchy: nothing under `#`. A sentence tail, a list, a table, a `##` or any other line that today would become a child of a `#` heading sits at the `#` heading's own level instead. Everything else about the hierarchy stays as today.
3. Alan, 2026-12-18: no new class and no special code for malformed markdown; let it work however it works. Every heading stays `md-head`, with no level distinction. Code issues go to refactoring.
4. Alan, 2026-12-18: write is unchanged. It still writes `#` repeated to the tree depth.

## Inputs

### Working

[x] [Workspace .md text format](plan/document-formats/workspace-format-md.md) **Hierarchy** holds the target example and the **Heading** rule: `#` sits at depth 1 and takes no children; `##` through `######` sit at depth `#` count − 1.
[x] `parseAtxHeading` in `src/Shared/documents/MdOutline.fs` returns hash count 1 through 6 and the heading body.
[x] `classifyContent` in `src/Shared/documents/MdOutline.fs` sets a heading's depth with `normalizeHeadingDepth`, then sets `active` to that depth. A plain line takes depth `active + 1`. A list marker takes depth `active + 1 + steps`. A first pipe line takes depth `active + 2`.
[x] `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` starts `active` at 0 and threads `active` from each heading.
[x] `pushNode` in `src/Shared/documents/MdRead.fs` parents each Node under the open stack head at the line depth. `foldOutline` starts the stack at `(-1, documentRootId)`.
[x] `serializeLines` in `src/Shared/documents/MdWrite.fs` writes `#` repeated to the tree depth (Decision 4).
[x] `tests/Shared.Tests/MdDocumentTests.fs` calls `MdRead.read` and `MdWrite.write`.

### Reference

[ ] [Ticket rules](plan/context/ticket-rules.md).
[ ] [Ticket work](plan/context/ticket-work.md).

## Do not load

[ ] Closed: re-parse and Node identity (Decision 1).
[ ] Closed: write (Decision 4).
[ ] Closed: list marker grammar, sentence split marks and pipe-table carrier rules, except where parentage under a `#` heading changes.
[ ] Closed: other Document formats tickets.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] Change `classifyContent` and `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` so the outline depths match the **Hierarchy** example in Workspace .md text format.
3. [ ] Change `MdRead.fs` only when fold parentage needs it after the new depths.
4. [ ] Add the four tests named in Outputs. Adjust whichever existing tests pin the old nesting under `#`.

## Outputs

[ ] `src/Shared/documents/MdOutline.fs` — depths after a `#` heading and of `##` through `######`.
[ ] `src/Shared/documents/MdRead.fs` — only when fold parentage needs a change.
[ ] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a top-level heading keeps following lines beside it``. `MdRead.read` of the Hierarchy example places `# level 1`, the line after it, and both `##` headings as File children.
[ ] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a level-2 heading keeps deeper lines as its children``. In that read, the lines, list and `###` after the first `##` are children of it, and the list keeps its nesting.
[ ] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a heading after a top-level heading starts a new File child``. In that read, the line after the second `##` is its child.
[ ] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a file that starts at level 2 keeps body under that heading``. `MdRead.read` of `## title` then `body` places `body` as a child of `title`.

## Stop when

[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when a heading at level 2 or deeper loses today's nesting of the lines under it.

## Check

[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names and for the tests it adjusts.
[ ] All executed tests pass.
[ ] Write `05-build.md` with the present line: `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`.
