# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [05: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/746) against `origin/staging`. This round scores the branch as a whole, with focus on commit `10922ac7` Keep a markdown heading line as one Node on parse.

[Document formats](plan/document-formats/project.md) has no `spec.md` and no `arch.md`. This review scores Spec against the ticket named above and [Workspace .md text format](plan/document-formats/workspace-format-md.md). This review scores Arch against [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). This review leaves the **Tables** section of Workspace .md text format unread.

The latest source change is `splitLineSentences` in [Md outline](src/Shared/documents/MdOutline.fs). A heading line stays one piece. `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) calls that function for every line kind. `sentenceScanStart` is gone.

## 1. Standards

- **Judgement** — Argument Count. `outlineOf` in Md outline takes five positional arguments: `depth`, `text`, `kind`, `tableHeader`, and `hashCount`. Source: [Smell baseline](plan/context/SMELLS.md).
- **Judgement** — Duplicated Code. `documentFormatMdParse` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) repeats the Md `parse` arm in [Document format](src/Shared/documents/DocumentFormat.fs): newline normalize, `flattenText`, `splitLineSentences`, and `nestOutlineRows`. Source: Smell baseline.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan printed `headingOutlineDepth` at 3 lines and `headingHashCount` at 15 lines.
- [Md write](src/Shared/documents/MdWrite.fs) is 414 lines. Md outline is 249 lines. Md read is 366 lines.
- `serializeLines` in Md write is 40 lines. `placeFileLine` in Md read is 28 lines. `splitLineSentences` in Md outline is 25 lines.
- [F# source](.agents/rules/fsharp-source.md) sets a function at 40 lines or under, a file at 800 lines or under, and a source line at 100 characters or under.

## 2. Spec

- `MdRead.read` of `# One. Two.` yields one heading Node with text `One. Two.`, class `md-head`, and no children. ``heading body stays one node`` in Md document tests checks that read.
- Document format Md `parse` of `# One. Two.` yields one span Node with text `One. Two.` and no children. The probe called the private `coldHandlerFor` Md handler.
- `MdReconcile.handler.parse` of `# One. Two.` yields one span Node with text `One. Two.` and no children.
- `DocumentColdParse.planPasteOps` of `# One. Two.` then `body` emits `NewNode` text `One. Two.` and class `md-head`. Paste uses `MdRead.read`.
- Cold `ImportDocument.planParseFile` of `# One. Two.` emits `NewNode` text `One. Two.` and class `md-head`.
- Read, Document format parse, and Md reconcile parse of `## One. Two.`, `## 1. Story paths. More.`, `# Hello? World!`, `# One. Two. Three.`, `# 1. Opening item` then `body`, `### Deep. Nested.`, and `#tag` then `# real. still.` keep each heading line as one Node.
- Read of the Hierarchy example places `# level 1`, the line after it, and both `##` headings as File children. The first `##` keeps its deeper lines. A file that starts at `## title` keeps `body` under `title`.
- `placeFileLine` pops the stack after a heading whose `hashCount` is 1, so a following line sits beside that `#` heading.
- `headingHashCount` in Md write writes d+1 hashes, except a childless first-line depth-1 heading, which writes `#`.
- `serializeLines` in Md write leaves `plainTails` unused for a heading Node. Every child of that heading starts its own file line.
- **Wrong** — `headingHashCount` writes `##` for a later depth-1 heading. Cold write and warm write of `intro` then `# One. Two.` then `body` emit `## One. Two.` then `body`. Re-read of those bytes parents `body` under that heading. The first read of the input parents `body` as a File child beside the heading. The same parentage change happens for `plain` then `# Later` then `body`, and for `intro` then `# One. Two.` then `| a |`.
- First-line `# Title` then `body` writes `# Title` then `body`. Re-read keeps `body` as a File child. A later childless `# Title` writes `## Title`. Re-read keeps one heading Node.
- Cold write then read then cold write of bytes is stable on the probed files, including later `# One. Two.` then `body`. Warm write then read then warm write of those same files is also byte-stable. The tree after the first write-read of a later `#` heading with a following line differs from the tree of the first read.
- Latest source edits stay in Md outline, Md read, and Md document tests.

## 3. Arch

- No findings.
- Cold read still runs `MdOutline.parseOutlineLines` and `MdRead.read`.
- Cold write still runs `MdWrite.write`. Warm write still runs `MdWrite.writeWarm`.
- Md reconcile still calls `MdRead.read` and `MdRead.rebuildFromAligned`.
- Document format cold parse still calls `MdRead.read`.
- Document format Md `parse` and Md reconcile `parse` still expand sentence pieces from `splitLineSentences`. A heading line now yields one piece.

## 4. Tests

- The four named reads from the ticket Outputs still call `MdRead.read` in Md document tests.
- ``heading body stays one node`` in that file checks that `MdRead.read` of `# One. Two.` keeps text `One. Two.` and no children.
- ``heading list number does not end the sentence`` in that file checks that `## 1. Story paths. More.` stays one heading Node.
- ``parse of a heading sentence line stays one span node`` in that file checks Document format parse through the test helper `documentFormatMdParse`, and checks `MdReconcile.handler.parse` of `# One. Two.`
- ``write read write of a later heading sentence line then body keeps the text`` in that file checks cold and warm bytes. The fact leaves parentage after re-read unchecked.
- `requireOk`, `readDoc`, `kids`, `childTexts`, `coldText`, `warmText`, `withRead`, `graphWithDocument`, `shape`, `hierarchyExample`, `assertWriteReadWriteStable`, and `documentFormatMdParse` live in Md document tests.
- `scripts/agent-test.sh --full` started pid 2720. `scripts/check-test.sh 2720` printed `DONE` and `/tmp/ambit-full-suite-20261218-211414.log`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1990, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.
- `scripts/agent-test.sh --full` runs Server.Tests and Shared.Tests.

## 5. Miss

- **Wrong** — Alan's 2026-12-18 rule: a test that needs production logic calls one shared definition in the source. ``parse of a heading sentence line stays one span node`` in Md document tests rebuilds the private Document format Md `parse` composition in `documentFormatMdParse`. The helper copies newline normalize, `MdOutline.flattenText`, `MdOutline.splitLineSentences`, and `OutlineDocument.nestOutlineRows` from the Md `parse` arm of `coldHandlerFor` in Document format. The source change that lets the test call the real parse: lift that Md `parse` body out of private `coldHandlerFor` into one named function, call that function from the Md `parse` arm, and call the same function from the test. The test belongs in Md document tests.
- **Wrong** — `headingHashCount` in Md write writes `##` for a later `#` heading. Write then read of `intro` then `# One. Two.` then `body` parents `body` under that heading. The first read parents `body` beside the heading. The ticket job keeps lines after a `#` heading at the File level. The test belongs in Md document tests.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** **Tables** in Workspace .md text format still says `Two.` is a child of `# One. Two.`
- **Fix.** This review leaves **Tables** unread.
- **Problem.** [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) still says `# One. Two.` keeps `md-head` on `One.` and `Two.` is a plain child.
- **Fix.** Record that a heading line stays one Node.
- **Problem.** Markdown parse and write design story path 2.3 still says `md-head` writes `#` repeated to the heading depth.
- **Fix.** Record the write rule: depth d writes d+1 hashes, except a depth-1 heading that is the file's first line and has no children, which writes `#`.

## 7. Judgement

- Read, paste, import, Document format parse, and Md reconcile parse keep `# One. Two.` as one heading Node with text `One. Two.`
- `splitLineSentences` holds the heading-line rule once. `placeFileLine` calls that function for every line kind.
- Write then read then write stayed byte-stable on the probed markdown files.
- Write then read of a later `#` heading with a following line changes that following line's parent. The Write rule writes `##` for a later depth-1 heading, and `##` takes children.
- `SerializedLine.hasChildren` in Md write is queried by `headingHashCount`.
- `OutlineLine.hashCount` in Md outline is queried by `placeFileLine` when a `#` heading pops the stack.
- Next step: build. Miss names the test-side copy of Document format parse, and the later `#` heading write-read parentage change.

## Fix brief

- Read the Md `parse` arm of `coldHandlerFor` in Document format, and `documentFormatMdParse` in Md document tests.
- Lift that parse body into one named function. Call it from `coldHandlerFor`. Call the same function from ``parse of a heading sentence line stays one span node``.
- Read `headingHashCount` in Md write, `placeFileLine` in Md read, and `classifyContent` in Md outline.
- Keep lines after a later `#` heading as File children after write and re-read. A later `#` heading needs a write that re-reads as `#`, or Alan records that a later `#` becomes `##` and takes those lines.
- Add a Md document tests fact that write then read of `intro` then `# One. Two.` then `body` keeps `body` as a File child.
- Test helpers: `requireOk`, `readDoc`, `kids`, `childTexts`, `coldText`, and `warmText` in Md document tests. The existing parse seam is `(MdReconcile.handler OutlineLcs.diffTexts).parse`.
