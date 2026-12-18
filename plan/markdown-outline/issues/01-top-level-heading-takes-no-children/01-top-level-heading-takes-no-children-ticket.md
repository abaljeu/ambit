# 01 — A top-level heading takes no children
**Status**: build
One job: A person Parses a markdown File, and a top-level `#` heading takes no children. `Notes` and a following `##` heading sit as siblings of that `#` heading at the top level of the File. Headings at level 2 and deeper keep today's nesting. A re-saved File keeps the same text and the same `#` count. The job is Alan's ask on 2026-12-18.

Type: coding
Blockers: none

## Inputs

### Working

#### Parse signatures

[ ] `parseAtxHeading` in `src/Shared/documents/MdOutline.fs` has type `string -> (int * string) option`. Hash count 1 through 6 returns the count and the body. A lone `#` with no following space returns `None`.
[ ] `normalizeHeadingDepth` in `src/Shared/documents/MdOutline.fs` has type `int -> int -> int`. When the ATX depth is greater than `activeHeading + 1`, the result is `activeHeading + 1`. Otherwise the result is the ATX depth.
[ ] `classifyContent` in `src/Shared/documents/MdOutline.fs` takes `active`, `afterBlank`, `openTable`, and `content`. An ATX heading uses `normalizeHeadingDepth active hashDepth` and then sets `active` to that outline depth. A list marker uses depth `active + 1 + steps` and leaves `active` unchanged. A plain line uses depth `active + 1` and leaves `active` unchanged.
[ ] A first pipe line in `classifyContent` uses depth `active + 2` and `tableHeader` true. A later pipe line of the same table uses depth `headerDepth + 1`.
[ ] `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` starts `active` at 0, drops blank lines, and threads `active` from each heading.
[ ] `flattenText` in `src/Shared/documents/MdOutline.fs` maps `parseOutlineLines` to depth, text, and kind.
[ ] `MdOutline.OutlineLine` is `{ depth: int; text: string; kind: MdLineKind; tableHeader: bool }`.
[ ] `MdLineKind` cases are `Blank`, `Head`, `ListItem`, `StarItem`, `NumberItem`, `Table`, and `Plain`.

#### Parse of Alan's example today

[ ] Alan's example text is `# heading`, `Notes`, `## subheading unindented`, `Indent under subheading`, `### indent under subheading`.
[ ] `flattenText` of that text today yields depths 1, 2, 2, 3, and 3, in that order.
[ ] `MdRead.read` of that text today places `heading` as the one File child. `Notes` and `subheading unindented` are children of `heading`. `Indent under subheading` and `indent under subheading` are children of `subheading unindented`.
[ ] `pushNode` in `src/Shared/documents/MdRead.fs` calls `DocumentOutlineOps.popStack` with the line depth, then parents the Node under `stack'.Head`.
[ ] `foldOutline` in `src/Shared/documents/MdRead.fs` starts the stack at `(-1, documentRootId)` and folds each outline row through `placeFileLine` or `placeTableHeader`.
[ ] `DocumentOutlineOps.popStack` drops stack frames whose stored depth is greater than or equal to the new line depth.
[ ] After `# heading`, `active` is 1, so `Notes` takes depth 2 and `## subheading unindented` takes depth 2. `popStack` then parents both under `heading`.
[ ] A file whose first heading is `## title` today gets outline depth 1 from `normalizeHeadingDepth 0 2`. `body` after that heading takes depth 2 and becomes a child of `title`.
[ ] Two `#` headings today are already File-level siblings. The body between them is a child of the first `#` heading.
[ ] `# heading` then `### deep` today yields outline depths 1 and 2. `deep` is a child of `heading`. Cold write emits `## deep`.
[ ] `# One. Two.` today places `Two.` as a child of the `md-head` Node `One.`.

#### Write-back today

[ ] `serializeLines` in `src/Shared/documents/MdWrite.fs` walks File children with `active` 0. `lineDepth` for `MdLineKind.Head` sets depth and next `active` to `active + 1`.
[ ] `formatLine` for `MdLineKind.Head` writes `String.replicate line.depth "#"` then a space then the content. The `#` count is the serialized tree depth.
[ ] Cold write of Alan's example today keeps `#`, `##`, and `###` because `##` and `###` sit deeper in the tree under `#`. Cold write inserts a blank line before `##` and before `###`.
[ ] Cold write of a File whose only heading Node came from `## title` today emits `# title`. The `#` count drops from 2 to 1.
[ ] Warm write uses the same `serializeLines` depths. `writeWarmImpl` keeps previous raw bytes only when the formatted line equals the previous substantive text.
[ ] `needsPreBlank` inserts a blank line before a heading when a previous line exists.
[ ] `indentPrefix` measures list indent from `line.depth - active - 1`, where `active` is the nearest preceding serialized heading depth.

#### Callers

[ ] `parseCold` and `rebuildFromAligned` in `src/Shared/documents/MdRead.fs` call `MdOutline.parseOutlineLines` and `foldOutline`.
[ ] `MdRead.read` calls `parseCold` then `finishRead`.
[ ] `readColdImpl` in `src/Shared/documents/MdReconcile.fs` calls `MdRead.read`.
[ ] `fileSpanLines` in `src/Shared/documents/MdReconcile.fs` pairs `MdOutline.flattenText` depths with span rows.
[ ] `readWarm` in `src/Shared/documents/MdReconcile.fs` compares `flattenText` of previous text and edited text.
[ ] The Md `parse` hook in `src/Shared/documents/DocumentFormat.fs` calls `MdOutline.flattenText` and `OutlineDocument.nestOutlineRows`.
[ ] `DocumentFormat.readArtifactCold` for a `.md` path calls `MdRead.read`.
[ ] `readArtifactCold` in `src/Shared/documents/DocumentColdParse.fs` calls `DocumentFormat.readArtifactCold`.
[ ] `planApplyCold` in `src/Shared/documents/DocumentColdParse.fs` calls `readArtifactCold` then `planOpsFromGraphs`.
[ ] `isHeadingLine` in `src/Shared/documents/DocumentColdParse.fs` is `MdOutline.parseAtxHeading line |> Option.isSome`. Paste uses that test. Nesting comes from the cold read.
[ ] `planPasteOps` in `src/Shared/documents/DocumentColdParse.fs` calls `planApplyCold` on a stub File when paste looks like markdown.
[ ] `planParseFile` in `src/Shared/dotnet/ImportDocument.fs` plans Parse ops for a File Node. An Unparsed File with no prior export takes the cold read. A File with prior export takes warm reconcile.
[ ] `previousArtifactText` in `src/Shared/dotnet/ImportDocument.fs` is the cold write of the current Graph.

#### Tests that pin today's nesting

[ ] ``read heading nesting creates hierarchy`` in `tests/Shared.Tests/MdDocumentTests.fs` reads `# one`, `plain`, and `## two`. `plain` and `two` are children of `one`.
[ ] ``read plain line under heading is sibling depth`` in `tests/Shared.Tests/MdDocumentTests.fs` reads `# head`, `body one`, and `body two`. Both body lines are children of `head`.
[ ] ``read list and nested list`` in `tests/Shared.Tests/MdDocumentTests.fs` reads `# section`, `- item`, and an indented nested item. `item` is a child of `section`.
[ ] ``round trip preserves blank lines in previous text`` in `tests/Shared.Tests/MdDocumentTests.fs` reads `# head`, a blank line, and `body`, then warm-writes the same text.
[ ] ``unchanged export reconciles with same node ids`` in `tests/Shared.Tests/MdDocumentTests.fs` keeps `body` as a child of `# title`.
[ ] ``reconcile line text edit keeps ids`` in `tests/Shared.Tests/MdDocumentTests.fs` keeps `body` as a child of `# title` after a heading text edit.
[ ] ``reconcile sibling reorder updates child order`` in `tests/Shared.Tests/MdDocumentTests.fs` reorders `alpha` and `beta` under `# Title`.
[ ] ``reconcile section reorder updates outline under h1`` in `tests/Shared.Tests/MdDocumentTests.fs` keeps `## First` and `## Second` as children of `# Session Start`.
[ ] ``unchanged bytes still rebuild outline from file not graph copy`` in `tests/Shared.Tests/MdDocumentTests.fs` keeps `alpha` and `beta` as children of `# Title`.
[ ] ``numbered lists share dash depth and indent`` in `tests/Shared.Tests/MdDocumentTests.fs` places list items as children of `# H`.
[ ] ``heading body splits and keeps md-head on the first sentence`` in `tests/Shared.Tests/MdDocumentTests.fs` places `Two.` as a child of `# One.`.
[ ] ``atx heading whose title starts with a number stays md-head`` in `tests/Shared.Tests/MdDocumentTests.fs` places `## 1. What the role is + your Oct 3 yes/no` as a child of `# CoLab Senior 3D — recruiter prep (Kristen, 30 min)`, and places `body` as a child of `# 1. Opening item`. Cold write of the first text keeps `##`.
[ ] ``heading with no paragraph inserts a table carrier`` in `tests/Shared.Tests/MdDocumentTests.fs` places the empty carrier as a child of `# H`.
[ ] ``paragraph is the table parent and no carrier is invented`` in `tests/Shared.Tests/MdDocumentTests.fs` places `Para.` as a child of `# H`.
[ ] ``sentence tail that owns a table writes on its own line`` in `tests/Shared.Tests/MdDocumentTests.fs` reads `# One. Two.` then a pipe line.
[ ] ``planParseFile md heading nests sections under the file`` in `tests/Shared.Tests/ImportDocumentTests.fs` expects one File child for `# Agent Instructions`, with `## Workspace Purpose` under that child.
[ ] ``planParseFile md heading applies md-head and md-list classes`` in `tests/Shared.Tests/ImportDocumentTests.fs` places `- item` as a child of `# section`, then cold-writes `# section`, a blank line, and `- item`.
[ ] ``planParseFile md reorder updates child order`` in `tests/Shared.Tests/ImportDocumentTests.fs` places `alpha` and `beta` as children of `# Title`.
[ ] ``planApplyCold md heading emits SetClasses md-head`` in `tests/Shared.Tests/DocumentColdParseTests.fs` cold-reads `# Title` and `body`. The File has one top-level id, the heading.
[ ] ``paste of a heading document is one md-head`` in `tests/Shared.Tests/DocumentColdParseTests.fs` pastes `# Document formats` and later lines. Paste returns one top-level id.

### Reference

[ ] Alan, 2026-12-18: a top-level `#` heading takes no children. In the example, `# heading`, `Notes`, and `## subheading unindented` are siblings at the top level of the File. `Indent under subheading` and `### indent under subheading` are children of `## subheading unindented`. Headings at level 2 and deeper keep nesting as today.
[ ] [Workspace .md text format](plan/document-formats/workspace-format-md.md) records today's rule: `#` count is outline depth, and a plain line sits at active heading + 1.
[ ] [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) records that `formatLine` writes `#` repeated to the heading depth.
[ ] [Size limit](plan/context/size-limit.md) caps one build at 8 source files and 4 tests added or changed.
[ ] [Ticket rules](plan/context/ticket-rules.md).
[ ] [Ticket work](plan/context/ticket-work.md).

## Open questions

These lines stay questions. This ticket records no answer.

[ ] When one File holds two or more `#` headings, does each `#` heading take no children, with the lines between them as File-level siblings?
[ ] When a File starts with `##` and has no earlier `#`, does that `##` heading keep today's nesting of the lines under it?
[ ] When Parse reads a File that is already Parsed under today's nesting, does re-parse move those children to File-level siblings, and does Node identity stay on the moved Nodes?
[ ] Does a sentence tail of a `#` heading, as in `# One. Two.`, stay a child of that heading?
[ ] Do a list item and a table that today sit under a `#` heading become File-level siblings of that heading?
[ ] When `#` and `##` are siblings at the top level of the File, how does write recover two `#` characters for the `##` Node? Today write takes the `#` count from serialized tree depth, and a File-level `md-head` writes one `#`.
[ ] When `# heading` is followed by `### deep` and no `##` line, where does `deep` sit, and how many `#` characters does write emit?
[ ] Cold write of Alan's example today inserts a blank line before `##` and before `###`. Does "same text" keep those source lines with no added blank line, or keep today's blank-before-heading write?
[ ] The tests named under Inputs that pin children under a `#` heading number more than 4. Does this ticket split, or does Alan approve a build over the size limit?

## Do not load

[ ] Closed: list marker grammar, sentence split marks, and pipe-table carrier rules, except where parentage under a `#` heading changes.
[ ] Closed: paste path selection in `DocumentColdParse.pasteRelativePath`. `parseAtxHeading` stays the heading test.
[ ] Closed: [Document formats](plan/document-formats/project.md) tickets other than the markdown read and write path this ticket traces.
[ ] Closed: `GLOSSARY.md`. This ticket leaves the glossary unchanged.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] If an open question this edit needs is unanswered, stop and name that question.
3. [ ] Change `classifyContent` and `parseOutlineLines` in `src/Shared/documents/MdOutline.fs` so a top-level `#` heading takes no children, and so Alan's example yields File-level siblings for `# heading`, `Notes`, and `## subheading unindented`, with `Indent under subheading` and `### indent under subheading` as children of `## subheading unindented`. Headings at level 2 and deeper keep today's nesting.
4. [ ] Change `MdWrite` in `src/Shared/documents/MdWrite.fs` so a re-saved File keeps the same text and the same `#` count for Alan's example. Use the answer to the write question.
5. [ ] Change `MdRead`, `MdReconcile`, or the Md `parse` hook in `DocumentFormat` only when the new outline depths need that file.
6. [ ] Change the tests named in Outputs, and add the tests named in Outputs.

## Outputs

### Source files the build would touch

[ ] `src/Shared/documents/MdOutline.fs` — heading depth for a top-level `#` heading, and the depths of the lines that follow it.
[ ] `src/Shared/documents/MdWrite.fs` — `#` count on write so a re-saved File keeps the same `#` count.
[ ] `src/Shared/documents/MdRead.fs` — only when fold parentage needs a change after the new depths.
[ ] `src/Shared/documents/MdReconcile.fs` — only when `flattenText` depths change warm align or span nesting.
[ ] `src/Shared/documents/DocumentFormat.fs` — only when the Md `parse` hook must follow the new flatten depths.
[ ] `src/Shared/documents/DocumentColdParse.fs` stays on the paste heading test. Nesting follows `MdRead.read`.

### Tests to add

[ ] `tests/Shared.Tests/MdDocumentTests.fs` — ``read of a top-level heading keeps following lines as File siblings``. `MdRead.read` of Alan's example places `heading`, `Notes`, and `subheading unindented` as File children. `Indent under subheading` and `indent under subheading` are children of `subheading unindented`.
[ ] `tests/Shared.Tests/MdDocumentTests.fs` — ``cold write of a top-level heading keeps the same hashes``. After that read, `MdWrite.write` emits Alan's example with the same `#`, `##`, and `###` lines.

### Tests to change

[ ] ``read heading nesting creates hierarchy`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``read plain line under heading is sibling depth`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``read list and nested list`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``round trip preserves blank lines in previous text`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``unchanged export reconciles with same node ids`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``reconcile line text edit keeps ids`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``reconcile sibling reorder updates child order`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``reconcile section reorder updates outline under h1`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``unchanged bytes still rebuild outline from file not graph copy`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``numbered lists share dash depth and indent`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``heading body splits and keeps md-head on the first sentence`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``atx heading whose title starts with a number stays md-head`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``heading with no paragraph inserts a table carrier`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``paragraph is the table parent and no carrier is invented`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``sentence tail that owns a table writes on its own line`` in `tests/Shared.Tests/MdDocumentTests.fs`
[ ] ``planParseFile md heading nests sections under the file`` in `tests/Shared.Tests/ImportDocumentTests.fs`
[ ] ``planParseFile md heading applies md-head and md-list classes`` in `tests/Shared.Tests/ImportDocumentTests.fs`
[ ] ``planParseFile md reorder updates child order`` in `tests/Shared.Tests/ImportDocumentTests.fs`
[ ] ``planApplyCold md heading emits SetClasses md-head`` in `tests/Shared.Tests/DocumentColdParseTests.fs`
[ ] ``paste of a heading document is one md-head`` in `tests/Shared.Tests/DocumentColdParseTests.fs`

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when an open question this edit needs is unanswered.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the build would change more than 8 source files or more than 4 tests, until Alan approves that size.
[ ] Stop when a re-saved File of Alan's example adds or loses a `#`.
[ ] Stop when a heading at level 2 or deeper loses today's nesting under its parent heading.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``read of a top-level heading keeps following lines as File siblings``
  - `tests/Shared.Tests`: ``cold write of a top-level heading keeps the same hashes``
  - `tests/Shared.Tests`: ``read heading nesting creates hierarchy``
  - `tests/Shared.Tests`: ``read plain line under heading is sibling depth``
  - `tests/Shared.Tests`: ``planParseFile md heading nests sections under the file``
  - `tests/Shared.Tests`: ``paste of a heading document is one md-head``
[ ] All executed tests pass.
[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
