# 05 — A top-level heading takes no children
**Status**: build
One job: A person Parses a markdown File, and a top-level `#` heading takes no children. The lines after it sit at the File level beside it. `##` through `######` sit one level shallower than their `#` count and keep today's nesting. The job is Alan's ask on 2026-12-18.

Write: md write emits `#` for the file's first depth-1 heading (the first heading Node at depth 1 in the file, whether or not it is the first line, whether or not it has children), and `##` for every later depth-1 heading. A heading at depth d > 1 writes d+1 hashes. Write → read → write gives the same text. Read is unchanged.

Scope: Md write emits `#` for the file's first depth-1 heading (the first heading Node at depth 1 in the file, whether or not it is the first line, whether or not it has children), and `##` for every later depth-1 heading. A heading at depth d > 1 writes d+1 hashes. Write → read → write gives the same text. Md read keeps a heading line as one Node, so `# One. Two.` stays one heading Node with that text.

**Review-fix ([05-review](05-review.md) Miss 1 — test-side parse copy):** landed. This implement pass takes [05-review](05-review.md) Miss 2 — `headingHashCount` — write only.

Type: coding
Blockers: none

## Inputs

### Working

[x] [Workspace .md text format](plan/document-formats/workspace-format-md.md) **Hierarchy** holds the target example and the **Heading** rule: `#` sits at depth 1 and takes no children; `##` through `######` sit at depth `#` count − 1.
[x] `parseAtxHeading` in `src/Shared/documents/MdOutline.fs` returns `Some(hashCount, body)` for hash count 1 through 6 on valid ATX lines, and `None` for lone `#` or `#tag` (hash count 1 with no space after `#`).
[x] `classifyContent` in `src/Shared/documents/MdOutline.fs` sets a heading's depth with `normalizeHeadingDepth`, then sets `active` to that depth. A plain line takes depth `active + 1`. A list marker takes depth `active + 1 + steps`. A first pipe line takes depth `active + 2`.
[x] `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` starts `active` at 0 and threads `active` from each heading.
[x] `pushNode` in `src/Shared/documents/MdRead.fs` parents each Node under the open stack head at the line depth. `foldOutline` starts the stack at `(-1, documentRootId)`.
[x] `serializeLines` in `src/Shared/documents/MdWrite.fs` visits document-root children with `lineDepth`, sets each `SerializedLine.depth`, and sets `hasChildren` to `not (List.isEmpty kids)`; for `MdLineKind.Head` it skips `plainTails` and uses the full graph child list. `formatLine` for `MdLineKind.Head` uses `headingHashCount` (`String.replicate (headingHashCount line lines index) "#"`), not `line.depth` alone.
[x] `tests/Shared.Tests/MdDocumentTests.fs` calls `MdRead.read` and `MdWrite.write`.

### Follow-up — heading line stays one Node (2026-12-18)

[x] Alan (2026-12-18): heading text stays one Node; md read does not split a heading line into sentences; `# One. Two.` is one heading Node with text `One. Two.` and no sentence-tail children.
[x] This slice stops sentence splitting for heading lines in md read only; class, line parse, re-parse, and write stay unchanged in scope.
[ ] `splitLineSentences` in `src/Shared/documents/MdOutline.fs` sets `splits` true for `MdLineKind.Head` and returns multiple `(string * int)` pieces when `nextSentenceCut` finds `. `, `? `, or `! ` after `sentenceScanStart`. — `splits` is false for `MdLineKind.Head`; a heading line returns `[ text, 0 ]` only.
[x] `placeFileLine` in `src/Shared/documents/MdRead.fs` calls `MdOutline.splitLineSentences line.kind line.text`, places the first piece on the file-line node id, and calls `addSentenceTails` for the remaining pieces at `line.depth + 1`.
[x] `plainTails` in `src/Shared/documents/MdWrite.fs` folds childless plain children into the parent line when `endsSentence parentText` holds.
[ ] `serializeLines` in `src/Shared/documents/MdWrite.fs` sets `hasChildren` to `not (List.isEmpty rest)` after `plainTails`, and sets `content` with `joinTailText graph text tails`. — `hasChildren` is `not (List.isEmpty kids)`; headings set `tails` to `[]` and `content` from `joinTailText graph text []` without folding `plainTails`.
[ ] `headingHashCount` in `src/Shared/documents/MdWrite.fs` returns `1` when `line.depth = 1`, the line is the first substantive serialized line, and `not line.hasChildren`; its comment names sentence tails as non-children. — returns `1` when `line.depth = 1`, every prior serialized line is non-substantive, and `not line.hasChildren`; else `line.depth + 1`. The comment says childless depth-1 heading on the first line; it does not mention sentence tails.
[ ] After read stops heading sentence tails, `plainTails` no longer joins plain sentence-tail nodes under a heading because read does not create them; `headingHashCount` still uses `hasChildren` only, so the comment is the sole mention of ignoring heading sentence tails for the one-`#` rule. — `headingHashCount` still gates on `line.hasChildren` from the full graph child list; the comment does not mention sentence tails.
[ ] ``heading body splits and keeps md-head on the first sentence`` in `tests/Shared.Tests/MdDocumentTests.fs` checks `MdRead.read` of `# One. Two.` yields head text `One.`, class `md-head`, and one child text `Two.`. — ``heading body stays one node`` checks head text `One. Two.`, class `md-head`, and no children.
[ ] ``heading list number does not end the sentence`` in `tests/Shared.Tests/MdDocumentTests.fs` checks `## 1. Story paths. More.` yields head text `1. Story paths.` and child `More.`. — the test keeps `1. Story paths. More.` as one heading Node with no children.
[x] ``heading line before a table stays one node`` in `tests/Shared.Tests/MdDocumentTests.fs` checks read and cold write-read-write of `# One. Two.` + `| a |` keep one heading Node and stable bytes.
[x] ``write read write of a first-line heading sentence tail keeps the input`` in `tests/Shared.Tests/MdDocumentTests.fs` cold write-read-writes `# One. Two.` + `body` and asserts both passes equal `source` bytes.

### Follow-up — lift Document format Md parse (05-review Miss 1)

[x] Alan (2026-12-18): a test that needs production logic calls one shared definition in the source, not a test-side copy; this slice lifts the Md `parse` composition accordingly.
[x] `coldHandlerFor` in `src/Shared/documents/DocumentFormat.fs` is `let private coldHandlerFor = function`; the `DocumentCodec.Md` arm sets `DocumentHandler.parse = fun text _graph _documentRootId -> parseMdText text`.
[x] `parseMdText` replaces `\r\n` and `\r` with `\n`, calls `MdOutline.flattenText`, `List.collect` with `MdOutline.splitLineSentences` (first row at line depth, tails at `depth + 1`), and returns `Ok (OutlineDocument.nestOutlineRows rows [])`.
[x] `DocumentFormat.parseMdText` is the public Md cold-parse function; other public members remain `classifyCodec`, `mergeReadResult`, `classifyCodecForWrite`, `classifyCodecForRead`, `readArtifactCold`, `readArtifact`, and `writeArtifact`.
[x] `documentFormatMdParse` is gone from `tests/Shared.Tests/MdDocumentTests.fs`.
[x] ``parse of a heading sentence line stays one span node`` in `tests/Shared.Tests/MdDocumentTests.fs` calls `DocumentFormat.parseMdText text`, then `(MdReconcile.handler OutlineLcs.diffTexts).parse` on `# One. Two.`
[x] Public seam after the lift: `DocumentFormat.parseMdText` with signature `string -> Result<SpanNode, string>`, called from the Md `DocumentHandler.parse` arm as `fun text _ _ -> parseMdText text` and from ``parse of a heading sentence line stays one span node`` for the format tree assertion.

### Follow-up — Alan's write rule (2026-12-18)

[x] Alan (2026-12-18): md write emits `#` for the file's first depth-1 heading and `##` for every later depth-1 heading; depth d > 1 writes d+1 hashes; drop the children condition from `headingHashCount`; read unchanged; write → read → write stable.
[x] This slice changes md write and Workspace .md heading export wording only; md read, parse, and re-parse stay unchanged.
[x] [Workspace .md text format](plan/document-formats/workspace-format-md.md) **Heading** rule matches Alan's write rule.
[x] **Heading text** in Workspace .md text format matches Alan's write rule.
[x] The heading export row in **Text to outline / outline to text** in Workspace .md text format matches Alan's write rule.
[x] `SerializedLine` in `src/Shared/documents/MdWrite.fs` has no `hasChildren` field; `serializeLines` still walks the full graph child list.
[x] `headingHashCount` in `src/Shared/documents/MdWrite.fs` returns `1` for the first substantive depth-1 heading in the serialized lines, and `line.depth + 1` otherwise.
[x] ``write with md-head emits hash line`` in `tests/Shared.Tests/MdDocumentTests.fs` expects cold `MdWrite.write` of one root `md-head` to emit `# Title` (first depth-1 heading).
[x] ``write cold emits headings and lists`` in `tests/Shared.Tests/MdDocumentTests.fs` expects the file's first depth-1 `md-head` with list children to cold-write `# section`.
[x] ``write cold keeps plain siblings tight and pre-blanks heading`` in `tests/Shared.Tests/MdDocumentTests.fs` expects the file's first depth-1 `md-head` after two plain root siblings to cold-write `# Next`.
[x] ``write read write of a first-line heading sentence tail keeps the input`` in `tests/Shared.Tests/MdDocumentTests.fs` asserts cold bytes equal `source` for `# One. Two.` then `body` (compatible with both rules today).
[x] ``write read write of a later heading sentence line then body keeps the text`` in `tests/Shared.Tests/MdDocumentTests.fs` pins write-read-write byte stability; `intro` then `# One. Two.` is the first depth-1 heading, so warm write keeps `# One. Two.`.
[x] ``write read write of a later heading sentence line then a pipe line keeps the text`` in `tests/Shared.Tests/MdDocumentTests.fs` pins write-read-write byte stability for `intro` then `# One. Two.` then `| a |`.

### Reference

[ ] [Ticket rules](plan/context/ticket-rules.md).
[ ] [Ticket work](plan/context/ticket-work.md).

## Do not load

[ ] Closed: re-parse and Node identity.
[x] Closed: write — reopened for Alan's write rule (2026-12-18); this slice is write-only.
[ ] Closed: list marker grammar, sentence split marks and pipe-table carrier rules, except where parentage under a `#` heading changes.
[ ] Closed: other Document formats tickets.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] Change `classifyContent` and `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` so the outline depths match the **Hierarchy** example in Workspace .md text format.
3. [x] Change `MdRead.fs` only when fold parentage needs it after the new depths.
4. [x] Add the four tests named in Outputs. Adjust whichever existing tests pin the old nesting under `#`.
5. [x] Lift the Md `parse` body from `coldHandlerFor` in `src/Shared/documents/DocumentFormat.fs` into one named function; call it from the Md `DocumentHandler.parse` arm.
6. [x] In `tests/Shared.Tests/MdDocumentTests.fs`, call that function from ``parse of a heading sentence line stays one span node`` and remove `documentFormatMdParse`.
7. [x] Change `headingHashCount` in `src/Shared/documents/MdWrite.fs` to Alan's write rule; leave read paths unchanged.
8. [x] Update **Heading**, **Heading text**, and the heading export row in [Workspace .md text format](plan/document-formats/workspace-format-md.md); do not load **Tables**.
9. [x] Adjust write tests that pin the old first-line-and-childless hash rule; add Tests named in Outputs for first versus later depth-1 headings.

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
[x] `src/Shared/documents/DocumentFormat.fs` — `parseMdText` holds the Md cold-parse row composition and returns `Result<SpanNode, string>`; the Md arm of private `coldHandlerFor` calls it. No behavior change.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``parse of a heading sentence line stays one span node``; remove `documentFormatMdParse`.
[x] Seam: ``parse of a heading sentence line stays one span node`` — call `DocumentFormat.parseMdText` on `# One. Two.` and assert one child span with text `One. Two.` and no grandchildren; keep `(MdReconcile.handler OutlineLcs.diffTexts).parse` on the same text for the reconcile tree half.

[x] `src/Shared/documents/MdWrite.fs` — `headingHashCount` emits one hash for the serialized file's first depth-1 heading and two hashes for each later depth-1 heading; depth d > 1 still emits d+1 hashes; `hasChildren` and first-file-line gating are gone from that rule.
[x] `plan/document-formats/workspace-format-md.md` — **Heading**, **Heading text**, and the heading export row state first depth-1 heading versus later depth-1 heading.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``write cold emits headings and lists`` and ``write cold keeps plain siblings tight and pre-blanks heading`` expect one hash on the first depth-1 heading.
[x] `tests/Shared.Tests/MdDocumentTests.fs` — ``write of intro then two top-level headings uses one hash then two``.
[x] Seam: ``write of intro then two top-level headings uses one hash then two`` — `MdRead.read` of `intro` then `# A` then `x` then `# B` then `y`, warm `MdWrite.writeWarm` emits `intro` then `# A` then `x` then `## B` then `y`, and warm write-read-write keeps that text. Cold write keeps the same heading hashes and still inserts a blank line before each heading that is not the first line.

## Stop when

[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when a heading at level 2 or deeper loses today's nesting of the lines under it.

## Check

[x] Run `scripts/agent-test.sh --filter` for each test the ticket names and for the tests it adjusts.
[x] All executed tests pass.
[x] Write `05-build.md` with the present line: `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`.
