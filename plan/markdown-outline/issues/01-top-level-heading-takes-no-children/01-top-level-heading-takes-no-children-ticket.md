# 01 — A top-level heading takes no children
**Status**: build
One job: A person Parses a markdown File, and a top-level `#` heading takes no children; following lines sit as siblings of that heading at the File top level, while `##` and deeper headings keep today's nesting. Write-back of a re-saved file keeps the same text and the same `#` count. Alan asked for this on 2026-12-18.

Type: coding
Blockers: none

## Inputs

### Working

#### Signatures and types

[ ] `MdLineKind` in `src/Shared/documents/MdOutline.fs` has cases `Blank`, `Head`, `ListItem`, `StarItem`, `NumberItem`, `Table`, `Plain`.
[ ] `MdOutline.OutlineLine` in `src/Shared/documents/MdOutline.fs` is `{ depth: int; text: string; kind: MdLineKind; tableHeader: bool }`.
[ ] `parseAtxHeading (content: string) : (int * string) option` in `src/Shared/documents/MdOutline.fs` returns hash count 1 through 6 and the title body after optional space.
[ ] `normalizeHeadingDepth (activeHeading: int) (depth: int)` in `src/Shared/documents/MdOutline.fs` returns `activeHeading + 1` when `depth > activeHeading + 1`, else `depth`.
[ ] `classifyContent (active: int) (afterBlank: bool) (openTable: int option) (content: string)` in `src/Shared/documents/MdOutline.fs` maps ATX headings through `normalizeHeadingDepth`, list markers to `active + 1 + steps`, pipe lines to table depths from `active`, and other lines to `active + 1` as `Plain`.
[ ] `parseOutlineLines (text: string) : OutlineLine list` in `src/Shared/documents/MdOutline.fs` threads `active` from each heading's outline depth and drops blank lines.
[ ] `flattenText (text: string) : (int * string * MdLineKind) list` in `src/Shared/documents/MdOutline.fs` is `parseOutlineLines` mapped to depth, text, and kind.
[ ] `pushNode` in `src/Shared/documents/MdRead.fs` takes `depth`, calls `DocumentOutlineOps.popStack depth state.stack`, and prepends the node under `snd stack'.Head`.
[ ] `foldOutline` in `src/Shared/documents/MdRead.fs` folds `MdOutline.OutlineLine` rows through `placeFileLine` or `placeTableHeader`.
[ ] `placeTableHeader` in `src/Shared/documents/MdRead.fs` uses `carrierDepth = line.depth - 1` and may insert an empty `Plain` carrier via `pushNode`.
[ ] `MdWrite.SerializedLine` in `src/Shared/documents/MdWrite.fs` carries `depth`, `kind`, and `content` per graph child.
[ ] `lineDepth (kind: MdLineKind) (active: int) (listDepth: int)` in `src/Shared/documents/MdWrite.fs` sets heading `depth` and next `active` to `active + 1`, list runs to `active + 1 + listDepth`, and other kinds to `active + 1`.
[ ] `serializeLines (graph: Graph) (documentRootId: NodeId)` in `src/Shared/documents/MdWrite.fs` depth-first visits children with `lineDepth` and `plainTails` joining sentence tails.
[ ] `formatLine (line: SerializedLine) (lines: SerializedLine list) (index: int)` in `src/Shared/documents/MdWrite.fs` emits `String.replicate line.depth "#" + " " + line.content` for `MdLineKind.Head`.
[ ] `indentPrefix` in `src/Shared/documents/MdWrite.fs` uses `activeHeadingBefore` and `line.depth - active - 1` for list indent under the nearest preceding heading in the serialized list.

#### Callers and matches

[ ] `parseCold` in `src/Shared/documents/MdRead.fs` maps `MdOutline.parseOutlineLines` to new node ids and calls `foldOutline`.
[ ] `read` in `src/Shared/documents/MdRead.fs` calls `parseCold` then `finishRead`.
[ ] `rebuildFromAligned` in `src/Shared/documents/MdRead.fs` re-parses with `parseOutlineLines editedText` and calls `foldOutline`.
[ ] `DocumentHandler.parse` for `DocumentCodec.Md` in `src/Shared/documents/DocumentFormat.fs` calls `MdOutline.flattenText` and `OutlineDocument.nestOutlineRows`.
[ ] `DocumentHandler.readCold` for `DocumentCodec.Md` in `src/Shared/documents/DocumentFormat.fs` calls `MdRead.read`.
[ ] `DocumentHandler.write` for `DocumentCodec.Md` in `src/Shared/documents/DocumentFormat.fs` is `MdRead.writeArtifact` → `MdWrite.write` or `writeWarm`.
[ ] `readArtifactCold` in `src/Shared/documents/DocumentColdParse.fs` calls `DocumentFormat.readArtifactCold`.
[ ] `planApplyCold` in `src/Shared/documents/DocumentColdParse.fs` calls `readArtifactCold` then `planOpsFromGraphs`.
[ ] `isHeadingLine` in `src/Shared/documents/DocumentColdParse.fs` is `MdOutline.parseAtxHeading line |> Option.isSome`.
[ ] `planPasteOps` in `src/Shared/documents/DocumentColdParse.fs` calls `planApplyCold` on a stub root when paste looks like markdown.
[ ] `fileSpanLines` in `src/Shared/documents/MdReconcile.fs` pairs `MdOutline.flattenText` depths with span rows for warm reconcile.
[ ] `reconcile` in `src/Shared/documents/MdReconcile.fs` compares `MdOutline.flattenText previousText` to `MdOutline.flattenText editedText`.
[ ] `planParseFile` in `src/Shared/dotnet/ImportDocument.fs` reaches the Md cold path through `DocumentColdParse.planApplyCold` for Unparsed markdown files.

#### Helpers

[ ] `DocumentOutlineOps.popStack depth stack` in `src/Shared/documents/DocumentOutlineOps.fs` drops stack frames whose stored depth is greater than or equal to the new line depth, then parents at `stack'.Head`.
[ ] `OutlineDocument.nestOutlineRows` in `src/Shared/documents/OutlineDocument.fs` builds a tab-indented artifact from flatten depths and nests span rows; the Md codec `parse` hook uses the same depth list as `foldOutline` would see from text.

#### Current parse behavior (Alan example)

[ ] For `# heading` then `Notes` then `## subheading`, today's `classifyContent` sets `active` to `1` after the `#` line, gives `Notes` outline depth `2`, and gives `##` outline depth `2`; `foldOutline` places `Notes` and `##` under the `#` node via `popStack`.
[ ] After a `#` line, `normalizeHeadingDepth` still applies to deeper ATX lines, so a jump from `#` to `###` caps at depth `2` in the outline list.

#### Write hash count (finding)

[ ] Cold and warm write choose ATX hash count only from `SerializedLine.depth` set in `lineDepth` during `serializeLines`, not from stored markdown source.
[ ] For `MdLineKind.Head`, `lineDepth` sets `depth = active + 1` and passes that value to `formatLine`, which replicates `#` `line.depth` times.
[ ] A document-root child with class `md-head` always cold-writes as `# ` plus content because `serializeLines` starts with `active = 0` for document children.
[ ] A nested `md-head` under another heading cold-writes with hash count equal to its serialized depth; ``atx heading whose title starts with a number stays md-head`` in `tests/Shared.Tests/MdDocumentTests.fs` expects `##` in output when `h2` is a child of `h1`.

#### Cold write for file-level `md-head` read from `##` (finding)

[ ] When `## title` is the first substantive line, `parseOutlineLines` gives outline depth `2` and `foldOutline` still hangs it on the document root because `popStack 2` leaves `(-1, documentRootId)` as parent.
[ ] Cold `MdWrite.write` for that graph still emits `# title`, not `## title`, because `lineDepth` for the root child heading uses `active = 0`.
[ ] After this slice, a file-top `md-head` that came from `##` in source may still cold-write as `#` unless write stores or derives original ATX depth separately from graph depth.

#### Tests that already exist

[ ] ``read heading nesting creates hierarchy`` in `tests/Shared.Tests/MdDocumentTests.fs` checks `# one`, plain `plain`, and `## two` nest plain and `two` under `one`.
[ ] ``read plain line under heading is sibling depth`` in `tests/Shared.Tests/MdDocumentTests.fs` checks `body one` and `body two` are children of `# head`, not document-root siblings.
[ ] ``read list and nested list`` in `tests/Shared.Tests/MdDocumentTests.fs` checks `- item` under `# section` nests `nested` under the list line.
[ ] ``write cold emits headings and lists`` in `tests/Shared.Tests/MdDocumentTests.fs` checks a root `md-head` with a list child writes `# section` then the list indented under it.
[ ] ``round trip preserves blank lines in previous text`` in `tests/Shared.Tests/MdDocumentTests.fs` round-trips `# head`, a blank line, and `body` through read and `writeWarm`.
[ ] ``unchanged export reconciles with same node ids`` in `tests/Shared.Tests/MdDocumentTests.fs` keeps `body` as child of `# title` after reconcile.
[ ] ``reconcile sibling reorder updates child order`` in `tests/Shared.Tests/MdDocumentTests.fs` reorders `alpha` and `beta` under `# Title`.
[ ] ``reconcile section reorder updates outline under h1`` in `tests/Shared.Tests/MdDocumentTests.fs` keeps `## First` and `## Second` as children of `# Session Start`.
[ ] ``unchanged bytes still rebuild outline from file not graph copy`` in `tests/Shared.Tests/MdDocumentTests.fs` keeps `alpha` and `beta` under `# Title` after reconcile with unchanged bytes.
[ ] ``atx heading whose title starts with a number stays md-head`` in `tests/Shared.Tests/MdDocumentTests.fs` nests `## 1. What…` under `# CoLab…`, nests role text under `h2`, and expects `##` in cold-written text for that nested heading.
[ ] ``heading with no paragraph inserts a table carrier`` in `tests/Shared.Tests/MdDocumentTests.fs` puts an empty carrier and table rows under `#` with no intervening plain paragraph.
[ ] ``numbered lists share dash depth and indent`` in `tests/Shared.Tests/MdDocumentTests.fs` nests list items under `# H`.
[ ] ``planParseFile md heading nests sections under the file`` in `tests/Shared.Tests/ImportDocumentTests.fs` expects one `h1` child on the file and `## Workspace Purpose` nested under it.
[ ] ``planParseFile md heading applies md-head and md-list`` in `tests/Shared.Tests/ImportDocumentTests.fs` expects `- item` under `# section` and round-trip write with blank before the list.
[ ] ``planApplyCold md heading emits SetClasses md-head`` in `tests/Shared.Tests/DocumentColdParseTests.fs` cold-reads `# Title` and `body` with one top-level heading id; it does not assert nesting of `body`.
[ ] ``paste heading uses markdown path`` in `tests/Shared.Tests/DocumentColdParseTests.fs` plans paste of `# Title` and `body` with `md-head` on the title.

#### Tests likely to fail if `#` takes no children (finding)

[ ] ``read heading nesting creates hierarchy`` expects `plain` and `## two` under `# one`.
[ ] ``read plain line under heading is sibling depth`` expects both body lines under `# head`.
[ ] ``read list and nested list`` expects the list under `# section`.
[ ] ``unchanged export reconciles with same node ids`` expects `body` under `# title`.
[ ] ``reconcile line text edit keeps ids`` expects the same parent link for `body`.
[ ] ``reconcile sibling reorder updates child order`` expects `alpha` and `beta` under `# Title`.
[ ] ``reconcile section reorder updates outline under h1`` expects `##` sections under `# Session Start` while plain under each `##` stays nested under that section.
[ ] ``unchanged bytes still rebuild outline from file not graph copy`` expects `alpha` and `beta` under `# Title`.
[ ] ``atx heading whose title starts with a number stays md-head`` expects `For Alan…` under `h1` and `## 1. What…` under `h1`.
[ ] ``heading with no paragraph inserts a table carrier`` expects carrier and table under `#` only when no file-top siblings intervene.
[ ] ``numbered lists share dash depth and indent`` expects list items under `# H`.
[ ] ``planParseFile md heading nests sections under the file`` expects `##` only under `# Agent Instructions`, not as a second root child beside a lone `#` sibling policy.
[ ] ``planParseFile md heading applies md-head and md-list`` expects `- item` nested under `# section`.

### Reference

[ ] Alan, 2026-12-18: top-level `#` takes no children; `Notes` and file-top `##` lines are document-root siblings of `# heading`; content under `##` keeps today's nesting.
[ ] [[plan/context/ticket-rules.md]]
[ ] [[plan/context/ticket-work.md]]

## Do not load

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.

## Outputs

### Source

[ ] `src/Shared/documents/MdOutline.fs` — `classifyContent`, `parseOutlineLines`, and related heading depth rules for depth-1 ATX headings.
[ ] `src/Shared/documents/MdRead.fs` — `foldOutline`, `pushNode`, `placeFileLine`, and `placeTableHeader` if table carrier depth follows the new file-top stack.
[ ] `src/Shared/documents/MdWrite.fs` — `lineDepth`, `serializeLines`, `formatLine`, and `indentPrefix` so round-trip keeps ATX hash counts and sibling layout.
[ ] `src/Shared/documents/MdReconcile.fs` — only if `flattenText` depth changes alter warm align or span nesting.
[ ] `src/Shared/documents/DocumentFormat.fs` — only if the Md `parse` hook must match read depths for `nestOutlineRows`.

### Tests

[ ] `tests/Shared.Tests/MdDocumentTests.fs` — add or change tests for Alan's example (`# heading`, `Notes`, `## subheading`, indented plain and `###` under `##`); change ``read heading nesting creates hierarchy``, ``read plain line under heading is sibling depth``, ``read list and nested list``, reconcile tests, ``atx heading whose title starts with a number stays md-head``, table-carrier tests, and ``numbered lists share dash depth and indent`` as needed.
[ ] `tests/Shared.Tests/ImportDocumentTests.fs` — change ``planParseFile md heading nests sections under the file`` and ``planParseFile md heading applies md-head and md-list`` for file-top siblings under `#`.
[ ] `tests/Shared.Tests/DocumentColdParseTests.fs` — extend cold and paste tests if `planApplyCold` nesting of `body` under `# Title` changes.

## Stop when

[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `<Project>`: ``<test name>``
[ ] All executed tests pass.
[ ] Rewrite `01-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.