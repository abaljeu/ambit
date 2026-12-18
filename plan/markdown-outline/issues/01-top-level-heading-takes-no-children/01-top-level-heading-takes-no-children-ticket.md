# 01 — A top-level heading takes no children
**Status**: build
One job: A person Parses a markdown File, and a top-level `#` heading takes no children. Following lines sit as File-level siblings of that heading. Headings at level 2 and deeper keep today's nesting. A re-saved File keeps the same `#` count. The job is Alan's ask on 2026-12-18.

Type: coding
Blockers: none

## Decisions

1. Alan, 2026-12-18: re-parse needs no change. The existing code already handles changes to structure.
2. Alan, 2026-12-18: There is no change to how a line is parsed. There is exactly one change to how lines get organized in hierarchy: nothing under h1. A sentence tail, a list, a table, a `###`, or any other line that today would become a child of a `#` (H1) heading instead sits at the H1's own level (sibling). Everything else about the hierarchy (`##` and deeper nesting, line parsing, write-back) stays as today. Write emits what it emits today for those lines. Re-parse needs no change (Decision 1).
3. Alan, 2026-12-18: No new class, no special code for malformed md; let it work however it works. Those code issues go to refactoring.

## Inputs

### Working

[x] Alan's example text is `# heading`, `Notes`, `## subheading unindented`, `Indent under subheading`, `### indent under subheading`.
[x] `parseAtxHeading` in `src/Shared/documents/MdOutline.fs` returns hash count 1 through 6 and the heading body. A lone `#` with no following space is not a heading.
[x] `classifyContent` in `src/Shared/documents/MdOutline.fs` sets a heading's outline depth with `normalizeHeadingDepth`, then sets `active` to that depth. A plain line takes depth `active + 1`. A list marker takes depth `active + 1 + steps`. A first pipe line takes depth `active + 2`.
[x] `normalizeHeadingDepth` yields `activeHeading + 1` when the ATX depth is greater than that, and otherwise yields the ATX depth.
[x] `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` starts `active` at 0 and threads `active` from each heading. `flattenText` maps those rows to depth, text, and kind.
[x] `flattenText` of Alan's example today yields depths 1, 2, 2, 3, and 3. `MdRead.read` places `heading` as the one File child. `Notes` and `subheading unindented` are children of `heading`. `Indent under subheading` and `indent under subheading` are children of `subheading unindented`.
[x] `pushNode` in `src/Shared/documents/MdRead.fs` calls `DocumentOutlineOps.popStack` with the line depth, then parents the Node under `stack'.Head`. `foldOutline` starts the stack at `(-1, documentRootId)`.
[x] A File whose first heading is `## title` today gets outline depth 1. `body` after that heading takes depth 2 and becomes a child of `title`.
[x] `# heading` then `### deep` today yields outline depths 1 and 2. `deep` is a child of `heading`. Cold write emits `## deep`.
[x] `# One. Two.` today places `Two.` as a child of the `md-head` Node `One.`.
[x] `serializeLines` in `src/Shared/documents/MdWrite.fs` walks File children with `active` 0. `lineDepth` for `MdLineKind.Head` sets depth to `active + 1`. `formatLine` writes that many `#` characters. The `#` count is the serialized tree depth.
[x] Cold write of Alan's example today keeps `#`, `##`, and `###` because those headings sit at tree depths 1, 2, and 3. Cold write inserts a blank line before `##` and before `###`.
[x] `MdRead.read` and `MdRead.rebuildFromAligned` call `MdOutline.parseOutlineLines` and `foldOutline`. `MdReconcile` and the Md `parse` hook in `DocumentFormat` call `MdOutline.flattenText`.
[x] `tests/Shared.Tests/MdDocumentTests.fs` calls `MdRead.read` and `MdWrite.write`.

### Reference

[ ] Alan, 2026-12-18: a top-level `#` heading takes no children. In the example, `# heading`, `Notes`, and `## subheading unindented` are siblings at the top level of the File. `Indent under subheading` and `### indent under subheading` are children of `## subheading unindented`. Headings at level 2 and deeper keep nesting as today.
[ ] [Workspace .md text format](plan/document-formats/workspace-format-md.md) records today's rule: `#` count is outline depth, and a plain line sits at active heading + 1.
[ ] [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) records that `formatLine` writes `#` repeated to the heading depth.
[ ] [Ticket rules](plan/context/ticket-rules.md).
[ ] [Ticket work](plan/context/ticket-work.md).

## Open questions

Decision 2 closes these questions.

[x] Does a sentence tail of a `#` heading, as in `# One. Two.`, stay a child of that heading? No. `Two.` sits at the H1's own level (sibling).
[x] When `# heading` is followed by `### deep` and no `##` line, where does `deep` sit, and how many `#` characters does write emit? `deep` sits at the H1's own level (sibling). Write emits what it emits today: `## deep`.
[x] Cold write of Alan's example today inserts a blank line before `##` and before `###`. Does "same text" keep those source lines with no added blank line, or keep today's blank-before-heading write? Keep today's blank-before-heading write.

## Do not load

[ ] Closed: re-parse and Node identity. Decision 1 records that.
[ ] Closed: list marker grammar, sentence split marks, and pipe-table carrier rules, except where parentage under a `#` heading changes.
[ ] Closed: paste path selection in `DocumentColdParse.pasteRelativePath`. `parseAtxHeading` stays the heading test.
[ ] Closed: [Document formats](plan/document-formats/project.md) tickets other than the markdown read and write path this ticket names.
[ ] Closed: `GLOSSARY.md`. This ticket leaves the glossary unchanged.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] If an open question this edit needs is unanswered, stop and name that question.
3. [x] Change `classifyContent` and `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` so a top-level `#` heading takes no children, following lines are File-level siblings, and headings at level 2 and deeper keep today's nesting.
4. [x] Change `MdWrite` in `src/Shared/documents/MdWrite.fs` so a re-saved File keeps the same `#` count.
5. [x] Change `MdRead`, `MdReconcile`, or the Md `parse` hook in `DocumentFormat` only when the new outline depths need that file.
6. [x] Add the four tests named in Outputs. If other existing tests pin the old nesting, the build adjusts whichever ones break.

## Outputs

[x] `src/Shared/documents/MdOutline.fs` — heading depth for a top-level `#` heading, and the depths of the lines that follow it.
[x] `src/Shared/documents/MdWrite.fs` — `#` count on write so a re-saved File keeps the same `#` count.
[x] `src/Shared/documents/MdRead.fs` — only when fold parentage needs a change after the new depths.
[ ] `src/Shared/documents/MdReconcile.fs` — only when `flattenText` depths change warm align or span nesting.
[ ] `src/Shared/documents/DocumentFormat.fs` — only when the Md `parse` hook must follow the new flatten depths.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a top-level heading keeps following lines as File siblings``. `MdRead.read` of Alan's example places `heading`, `Notes`, and `subheading unindented` as File children.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a level-2 heading keeps deeper lines as its children``. `MdRead.read` of Alan's example places `Indent under subheading` and `indent under subheading` as children of `subheading unindented`.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``cold write of a top-level heading keeps the same hashes``. After that read, `MdWrite.write` emits Alan's example with the same `#`, `##`, and `###` lines.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a heading that starts at level 2 keeps body under that heading``. `MdRead.read` of `## title` then `body` places `body` as a child of `title`.

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when an open question this edit needs is unanswered.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when a re-saved File of Alan's example adds or loses a `#`.
[ ] Stop when a heading at level 2 or deeper loses today's nesting under its parent heading.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``read of a top-level heading keeps following lines as File siblings``
  - `tests/Shared.Tests`: ``read of a level-2 heading keeps deeper lines as its children``
  - `tests/Shared.Tests`: ``cold write of a top-level heading keeps the same hashes``
  - `tests/Shared.Tests`: ``read of a heading that starts at level 2 keeps body under that heading``
[x] All executed tests pass.
[x] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
