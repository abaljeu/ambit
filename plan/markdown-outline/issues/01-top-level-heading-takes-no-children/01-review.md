# 01 — A top-level heading takes no children

Ticket: [[01-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [01: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/745) against `origin/staging`. The branch already contains `origin/staging`. `plan/markdown-outline/spec.md` and `plan/markdown-outline/arch.md` are absent. Section 2 uses the ticket and Decision 2. Section 3 uses [Markdown outline](plan/markdown-outline/map.md) and [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md).

`parseAtxHeading` in [Md outline](src/Shared/documents/MdOutline.fs) is unchanged. A `#` heading still takes hash count 1 and the heading body. `classifyContent` then sets fold depth 1 and sets `active` back to 0, so a later plain line, list, table, or heading takes File-level depth. `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) places an H1 sentence tail at that same depth and drops the H1 from the parent stack.

`MdRead.read` of `## alpha` then `## beta` places both headings as File children. Staging `normalizeHeadingDepth` placed `beta` as a child of `alpha`. Decision 2 keeps `##` and deeper nesting as today, and keeps exactly one hierarchy change: nothing under h1.

Cold write of a File-level `##` needs a stored hash count. After the H1 change, that heading sits at tree depth 1. Staging `formatLine` wrote `#` repeated to tree depth. `headHashes` in [Md write](src/Shared/documents/MdWrite.fs) reads `md-level-N` from the Node. `cssForKind` in [Md read](src/Shared/documents/MdRead.fs) stores the old write depth from `headWriteDepth`. That store is required for Decision 2: write emits what it emits today. A hand-built Node with only `md-head` still falls back to tree depth.

Miss names the `##` nesting change, so the next step is build.

## 1. Standards

- `python3 scripts/standards-scan.py --diff origin/staging` printed no PHRASE line and no size-limit line. `python` is absent on this machine, so the scan ran as `python3`.
- [Md outline](src/Shared/documents/MdOutline.fs) is 308 lines. [Md read](src/Shared/documents/MdRead.fs) is 418 lines. [Md write](src/Shared/documents/MdWrite.fs) is 437 lines. Each file stays under 800 lines.
- `classifyBody` in [Md outline](src/Shared/documents/MdOutline.fs) is 40 lines. `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) is 40 lines. `serializeLines` in [Md write](src/Shared/documents/MdWrite.fs) is 38 lines. Each measured binding stays at 40 lines or under.
- Source lines in those three files stay at 100 characters or under.
- **Hard** — [F# source](.agents/rules/fsharp-source.md) says to group related function parameters into a named reused type, and to extend that type when adding a parameter that belongs with existing ones. `classifyContent` and `classifyBody` in [Md outline](src/Shared/documents/MdOutline.fs) take `active`, `writeActive`, and `activeHash` as separate ints. The `parseOutlineLines` loop takes those three plus `afterBlank`, `openTable`, `acc`, and `lines`.
- **Judgement** — Argument Count. `classifyContent` takes six positional arguments. The `parseOutlineLines` loop takes seven. Source: [Smell baseline](plan/context/SMELLS.md).
- **Judgement** — Overcomplication. `headingFoldDepth` in [Md outline](src/Shared/documents/MdOutline.fs) rebuilds sibling math from hash counts for every heading. Decision 2 needs that math after a `#` heading, because a later `##` then sits at fold depth 1. The same function also runs when the File has no `#` heading. Quote: `if hashDepth = 1 || active = 0 then 1` then `elif hashDepth <= activeHash then max 1 (active - (activeHash - hashDepth))`.
- **Judgement** — Mysterious Name. `writeActive` and `headWriteDepth` name the old fold depth that write still emits as `#` count. A reader can take them for the new hierarchy depth.

## 2. Spec

- **Wrong** — Decision 2 keeps `##` and deeper nesting as today. `headingFoldDepth` in `classifyContent` in [Md outline](src/Shared/documents/MdOutline.fs) places a later `##` or `###` by hash count even when the File has no `#` heading. `MdRead.read` of `## alpha` then `## beta` places `alpha` and `beta` as File children. Staging placed `beta` as a child of `alpha`. `MdRead.read` of `### alpha` then `## beta` places both as File children. Staging placed `beta` as a child of `alpha`.
- `parseAtxHeading` in [Md outline](src/Shared/documents/MdOutline.fs) still returns hash count 1 through 6 and the heading body. A lone `#` with no following space is still not a heading. Line parse stays as today.
- `MdRead.read` of Alan's example places `heading`, `Notes`, and `subheading unindented` as File children. `Indent under subheading` and `indent under subheading` stay children of `subheading unindented`.
- `MdRead.read` of `# One. Two.` places `Two.` as a File sibling of `One.`. `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) does that.
- `MdRead.read` of `# heading` then `### deep` places `deep` as a File sibling. Cold write emits `## deep`.
- `MdRead.read` of `## title` then `body` still places `body` as a child of `title`.
- **Extra** — `cssForKind` in [Md read](src/Shared/documents/MdRead.fs) writes `md-h1` and `md-level-N` on heading Nodes. The ticket names the `#` count on write. It leaves those class names unnamed.
- The stored hash count in `headHashes` and `formatLine` in [Md write](src/Shared/documents/MdWrite.fs) is required. After a `#` heading, a File-level `##` has tree depth 1. Staging write used tree depth as the `#` count, so that line would write `#`. Decision 2 says write emits what it emits today. Cold write has no previous text, so the Node must keep the old write depth. `headWriteDepth` comes from `normalizeHeadingDepth` on the old `writeActive` thread, so a first `## title` still writes `# title`, and `# heading` then `### deep` still writes `## deep`.
- `walkFile` in `serializeLines` in [Md write](src/Shared/documents/MdWrite.fs) joins an H1 sentence tail that now sits as a File sibling. Cold write of `# One. Two.` then `| a |` still emits `# One.`, `Two.`, and the pipe line.

## 3. Arch

- No findings.
- Cold read still runs `MdOutline.parseOutlineLines` and `MdRead.read`. Warm rebuild still runs `MdRead.rebuildFromAligned`. [Md reconcile](src/Shared/documents/MdReconcile.fs) and the Md `parse` hook in [Document format](src/Shared/documents/DocumentFormat.fs) still call `MdOutline.flattenText`.
- Write still reads structural classes from the Node. `MdWrite.write` and `MdWrite.writeWarm` stay the cold and warm doors.

## 4. Tests

- ``read of a top-level heading keeps following lines as File siblings`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) calls `MdRead.read` through `readDoc` on Alan's example. It checks File children `heading`, `Notes`, and `subheading unindented`.
- ``read of a level-2 heading keeps deeper lines as its children`` in that file calls `MdRead.read` on Alan's example. It checks children `Indent under subheading` and `indent under subheading` of `subheading unindented`.
- ``cold write of a top-level heading keeps the same hashes`` in that file calls `MdWrite.write` through `coldText` after that read. It checks that the written text contains `# heading`, `## subheading unindented`, and `### indent under subheading`, and that it contains no `####`.
- ``read of a heading that starts at level 2 keeps body under that heading`` in that file calls `MdRead.read` of `## title` then `body`. It checks that `body` is a child of `title`.
- ``read heading nesting creates hierarchy`` still checks texts `one`, `plain`, and `two`, and still checks `md-head`. It now checks that `plain` and `two` are File children and that `one` has no children. That matches Decision 2 for a `#` heading.
- ``read plain line under heading is sibling depth`` still checks `body one` and `body two`. It now checks them as File children of `# head`.
- ``heading body splits and keeps md-head on the first sentence`` still checks `md-head` on `One.`. It now checks `Two.` as a File sibling. `structuralOf` still lists `md-head` and leaves `md-h1` and `md-level-N` out of that list, so the `[ "md-head" ]` check still holds.
- ``reconcile section reorder updates outline under h1`` still checks that `First` and `Second` swap and keep their Node ids' texts. It now checks that swap on File children, with `Session Start` staying first.
- ``planParseFile md heading nests sections under the file`` in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) still checks two File children, an empty `#` heading, and a `##` heading that still owns its body.
- ``paste of a heading document is one md-head`` in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs) still checks heading text `Document formats` and class `md-head`. The top-level count is now 3, because the label line and `## Destination` sit as File siblings.
- ``write with md-head emits hash line`` still writes `# Title` from a Node that carries only `md-head`. `headHashes` falls back to tree depth.
- No named test reads `## alpha` then `## beta`, or `### alpha` then `## beta`. Those Files show the Wrong nesting in section 2.
- `readDoc`, `coldText`, `kids`, `childTexts`, `hasClass`, `structuralOf`, `graphWithDocument`, and `requireOk` live in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs).
- `requireOk`, `applyGraphOnly`, and `replaceOps` live in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs). `applyGraphOnly` also lives in [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs).
- `planPasteOps`, `pasteNested`, and `hasClass` live in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs).
- `scripts/check-test.sh 2769` printed `DONE` and `/tmp/ambit-full-suite-20261218-170713.log`. The log ends `full suite finished`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0, total 853. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1985, skipped 4, failed 0, total 1989. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.

## 5. Miss

- **Wrong** — `headingFoldDepth` in `classifyContent` in [Md outline](src/Shared/documents/MdOutline.fs) changes `##` and `###` nesting in a File that has no `#` heading. The test belongs in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs). Decision 2 keeps that nesting as today.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** [Workspace .md text format](plan/document-formats/workspace-format-md.md) still says a plain line sits at active heading + 1, and that `# One. Two.` keeps `Two.` as a child.
- **Fix.** After this ticket lands, update that format note so an H1 takes no children and its sentence tail is a sibling.

## Fix brief

- Read Decision 2 in [01 — A top-level heading takes no children](plan/markdown-outline/issues/01-top-level-heading-takes-no-children/01-top-level-heading-takes-no-children-ticket.md).
- Change `headingFoldDepth` and `classifyContent` in [Md outline](src/Shared/documents/MdOutline.fs) so a File with no `#` heading keeps staging `normalizeHeadingDepth` nesting. Keep the H1 rule: nothing under `#`, and later `##` headings stay siblings of each other at File level.
- Keep `headWriteDepth`, `md-level-N`, and `headHashes` so cold write still emits today's `#` count.
- Add tests in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) that `MdRead.read` of `## alpha` then `## beta` places `beta` as a child of `alpha`, and that `MdRead.read` of `# top` then `## alpha` then `## beta` places both `##` headings as File children of `top`.
- Helpers: `readDoc`, `kids`, and `childTexts` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs).
