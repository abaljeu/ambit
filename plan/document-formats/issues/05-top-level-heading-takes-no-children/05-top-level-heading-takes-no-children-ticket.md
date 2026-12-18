# 05 — A top-level heading takes no children
**Status**: refactor
One job: A person Parses a markdown File, and a top-level `#` heading takes no children. The lines after it sit at the File level beside it. `##` through `######` sit one level shallower than their `#` count and keep today's nesting. The job is Alan's ask on 2026-12-18.

Write: a heading Node at depth d writes d+1 hashes, except a depth-1 heading that is the file's first line and has no children, which writes `#`.

Scope: Md read keeps a heading line as one Node, so `# One. Two.` stays one heading Node with that text.

Type: coding
Blockers: none

## Inputs

### Working

[x] [Workspace .md text format](plan/document-formats/workspace-format-md.md) **Hierarchy** holds the target example and the **Heading** rule: `#` sits at depth 1 and takes no children; `##` through `######` sit at depth `#` count − 1.
[x] `parseAtxHeading` in `src/Shared/documents/MdOutline.fs` returns `Some(hashCount, body)` for hash count 1 through 6 on valid ATX lines, and `None` for lone `#` or `#tag` (hash count 1 with no space after `#`).
[x] `classifyContent` in `src/Shared/documents/MdOutline.fs` sets a heading's depth with `normalizeHeadingDepth`, then sets `active` to that depth. A plain line takes depth `active + 1`. A list marker takes depth `active + 1 + steps`. A first pipe line takes depth `active + 2`.
[x] `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` starts `active` at 0 and threads `active` from each heading.
[x] `pushNode` in `src/Shared/documents/MdRead.fs` parents each Node under the open stack head at the line depth. `foldOutline` starts the stack at `(-1, documentRootId)`.
[ ] `serializeLines` in `src/Shared/documents/MdWrite.fs` sets `SerializedLine.depth` from `lineDepth` during the document-root DFS; `formatLine` for `MdLineKind.Head` uses `headingHashCount` (`String.replicate (headingHashCount line lines index) "#"`), not `line.depth` alone.
[x] `tests/Shared.Tests/MdDocumentTests.fs` calls `MdRead.read` and `MdWrite.write`.

### Follow-up — heading line stays one Node (2026-12-18)

[x] Alan (2026-12-18): heading text stays one Node; md read does not split a heading line into sentences; `# One. Two.` is one heading Node with text `One. Two.` and no sentence-tail children.
[x] This slice stops sentence splitting for heading lines in md read only; class, line parse, re-parse, and write stay unchanged in scope.
[x] `splitLineSentences` in `src/Shared/documents/MdOutline.fs` sets `splits` true for `MdLineKind.Head` and returns multiple `(string * int)` pieces when `nextSentenceCut` finds `. `, `? `, or `! ` after `sentenceScanStart`.
[x] `placeFileLine` in `src/Shared/documents/MdRead.fs` calls `MdOutline.splitLineSentences line.kind line.text`, places the first piece on the file-line node id, and calls `addSentenceTails` for the remaining pieces at `line.depth + 1`.
[x] `plainTails` in `src/Shared/documents/MdWrite.fs` folds childless plain children into the parent line when `endsSentence parentText` holds.
[x] `serializeLines` in `src/Shared/documents/MdWrite.fs` sets `hasChildren` to `not (List.isEmpty rest)` after `plainTails`, and sets `content` with `joinTailText graph text tails`.
[x] `headingHashCount` in `src/Shared/documents/MdWrite.fs` returns `1` when `line.depth = 1`, the line is the first substantive serialized line, and `not line.hasChildren`; its comment names sentence tails as non-children.
[x] After read stops heading sentence tails, `plainTails` no longer joins plain sentence-tail nodes under a heading because read does not create them; `headingHashCount` still uses `hasChildren` only, so the comment is the sole mention of ignoring heading sentence tails for the one-`#` rule.
[x] ``heading body splits and keeps md-head on the first sentence`` in `tests/Shared.Tests/MdDocumentTests.fs` checks `MdRead.read` of `# One. Two.` yields head text `One.`, class `md-head`, and one child text `Two.`.
[x] ``heading list number does not end the sentence`` in `tests/Shared.Tests/MdDocumentTests.fs` checks `## 1. Story paths. More.` yields head text `1. Story paths.` and child `More.`.
[x] ``sentence tail that owns a table writes on its own line`` in `tests/Shared.Tests/MdDocumentTests.fs` checks read of `# One. Two.` + a pipe line lists child `Two.` under the head before cold write-read-write.
[x] ``write read write of a first-line heading sentence tail keeps the input`` in `tests/Shared.Tests/MdDocumentTests.fs` cold write-read-writes `# One. Two.` + `body` and asserts both passes equal `source` bytes.
[x] ``sentence tail that owns a table writes on its own line`` in `tests/Shared.Tests/MdDocumentTests.fs` cold write-read-writes `# One. Two.` + `| a |` and asserts shape and bytes match across read passes.

### Reference

[ ] [Ticket rules](plan/context/ticket-rules.md).
[ ] [Ticket work](plan/context/ticket-work.md).

## Do not load

[ ] Closed: re-parse and Node identity.
[ ] Closed: write.
[ ] Closed: list marker grammar, sentence split marks and pipe-table carrier rules, except where parentage under a `#` heading changes.
[ ] Closed: other Document formats tickets.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] Change `classifyContent` and `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` so the outline depths match the **Hierarchy** example in Workspace .md text format.
3. [x] Change `MdRead.fs` only when fold parentage needs it after the new depths.
4. [x] Add the four tests named in Outputs. Adjust whichever existing tests pin the old nesting under `#`.

## Outputs

[x] `src/Shared/documents/MdOutline.fs` — depths after a `#` heading and of `##` through `######`.
[x] Today a `#` line sets `active` to 1 in `classifyContent`, so the next plain line gets outline depth 2 and `MdRead` parents it under the `#` node; target needs outline depth 1 for those lines so `active` after `#` must not follow the heading depth (or equivalent depth rule).
[x] `src/Shared/documents/MdRead.fs` — only when fold parentage needs a change.
[x] `pushNode` already parents a depth-1 line beside an open `#` stack frame: `popStack` 1 removes the `(1, …)` frame so the parent is `documentRootId` when the prior line was `#` at outline depth 1.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a top-level heading keeps following lines beside it``. `MdRead.read` of the Hierarchy example places `# level 1`, the line after it, and both `##` headings as File children.
[x] Seam: ``read of a top-level heading keeps following lines beside it`` — call `MdRead.read` on the **Hierarchy** example text, then assert `childTexts childMap nodes documentRootId` lists `# level 1`, `level 1`, `## level 1`, and the second `## level 1` with no plain or `##` under the `# level 1` node id.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a level-2 heading keeps deeper lines as its children``. In that read, the lines, list and `###` after the first `##` are children of it, and the list keeps its nesting.
[x] Seam: ``read of a level-2 heading keeps deeper lines as its children`` — on the same Hierarchy `read`, take the first `## level 1` node id and assert its `childTexts` include the three `level 2` plain lines and `### level 2`, with nested list items still parented under the list node via `kids childMap`.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a heading after a top-level heading starts a new File child``. In that read, the line after the second `##` is its child.
[x] Seam: ``read of a heading after a top-level heading starts a new File child`` — on that `read`, the second `## level 1` is a `documentRootId` child and `childTexts` for its id is `[ "level 2" ]` only (not under the first `##`).
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a file that starts at level 2 keeps body under that heading``. `MdRead.read` of `## title` then `body` places `body` as a child of `title`.
[x] Seam: ``read of a file that starts at level 2 keeps body under that heading`` — `MdRead.read` of `## title` + newline + `body` yields `title` as the sole `documentRootId` child heading and `childTexts` under `title` is `[ "body" ]`.
[x] Existing tests that pin body, list, table, reconcile, or section order under a `#` parent today: ``read heading nesting creates hierarchy``, ``read list and nested list``, ``read plain line under heading is sibling depth``, ``unchanged export reconciles with same node ids``, ``reconcile line text edit keeps ids``, ``reconcile sibling reorder updates child order``, ``reconcile section reorder updates outline under h1``, ``unchanged bytes still rebuild outline from file not graph copy``, ``numbered lists share dash depth and indent``, ``atx heading whose title starts with a number stays md-head`` (the `# 1. Opening item` block), ``heading with no paragraph inserts a table carrier``, ``paragraph is the table parent and no carrier is invented``, and round-trip read of `# head` + body in ``round trip preserves blank lines in previous text``.

## Stop when

[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when a heading at level 2 or deeper loses today's nesting of the lines under it.

## Check

[x] Run `scripts/agent-test.sh --filter` for each test the ticket names and for the tests it adjusts.
[x] All executed tests pass.
[x] Write `05-build.md` with the present line: `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`.
