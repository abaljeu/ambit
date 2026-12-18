# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [05: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/746) against `origin/staging`. This round scores the branch as a whole, with focus on commit `21146f93` Write the first depth-1 markdown heading with one hash.

[Document formats](plan/document-formats/project.md) has no `spec.md` and no `arch.md`. This review scores Spec against the ticket named above and [Workspace .md text format](plan/document-formats/workspace-format-md.md). This review scores Arch against [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). This review leaves the **Tables** section of Workspace .md text format unread.

The latest source change is `headingHashCount` in [Md write](src/Shared/documents/MdWrite.fs). The file's first depth-1 heading writes `#`. Every later depth-1 heading writes `##`. A heading at depth d > 1 writes d+1 hashes. `SerializedLine.hasChildren` is gone.

## 1. Standards

- **Judgement** — Argument Count. `outlineOf` in [Md outline](src/Shared/documents/MdOutline.fs) takes five positional arguments: `depth`, `text`, `kind`, `tableHeader`, and `hashCount`. Source: [Smell baseline](plan/context/SMELLS.md).
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan printed `headingOutlineDepth` at 3 lines and `headingHashCount` at 17 lines.
- Md write is 415 lines. Md outline is 249 lines. [Md read](src/Shared/documents/MdRead.fs) is 366 lines. [Document format](src/Shared/documents/DocumentFormat.fs) is 278 lines.
- `serializeLines` in Md write is 39 lines. `placeFileLine` in Md read is 28 lines. `splitLineSentences` in Md outline is 25 lines. `headingHashCount` in Md write is 16 lines.
- [F# source](.agents/rules/fsharp-source.md) sets a function at 40 lines or under, a file at 800 lines or under, and a source line at 100 characters or under.
- The 110-character line in `classifyCodecForWrite` in Document format is already on `origin/staging`.

## 2. Spec

- `MdRead.read` of the Hierarchy example places `# level 1`, the line after it, and both `##` headings as File children. The first `##` keeps its deeper lines. A file that starts at `## title` keeps `body` under `title`.
- `placeFileLine` in Md read pops the stack after a heading whose `hashCount` is 1, so a following line sits beside that `#` heading.
- `classifyContent` in Md outline sets `active` to 0 after a `#` heading. `##` through `######` sit at hash count − 1.
- `MdRead.read` of `# One. Two.` yields one heading Node with text `One. Two.`, class `md-head`, and no children. ``heading body stays one node`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) checks that read.
- `DocumentFormat.parseMdText` of `# One. Two.` yields one span Node with text `One. Two.` and no children. The Md `parse` arm of `coldHandlerFor` in Document format calls `parseMdText`.
- `MdReconcile.handler.parse` of `# One. Two.` yields one span Node with text `One. Two.` and no children. `sentenceSpanLines` in [Md reconcile](src/Shared/documents/MdReconcile.fs) calls `MdOutline.splitLineSentences`.
- `DocumentColdParse.planPasteOps` of `# One. Two.` then `body` emits `NewNode` text `One. Two.` and class `md-head`. Paste uses `MdRead.read`.
- `headingHashCount` in Md write writes `#` for the first substantive depth-1 heading, `##` for every later depth-1 heading, and d+1 hashes at depth d > 1.
- `serializeLines` in Md write leaves `plainTails` unused for a heading Node. Every child of that heading starts its own file line.
- Cold write and warm write of `# title` then `body` keep that text. Cold write and warm write of `intro` then `# Later` then `body` emit `# Later`, and write-read-write keeps that text.
- Cold write and warm write of `intro` then `# A` then `x` then `# B` then `y` emit `# A` then `## B`. Write-read-write keeps that written text. Re-read of `## B` parents `y` under `B`.
- Cold write and warm write of `## title` then `body` emit `# title` then `body`. Write-read-write keeps that written text.
- **Wrong** — Write then read then write of `## title` then `### nested` then `body` changes the text. Cold write emits `# title` then `### nested` then `body`. Re-read places `nested` as a File child, because `#` takes no children and `###` after active depth 0 skips to depth 1. The second cold write emits `# title` then `## nested` then `body`. Warm write of the same source emits `# title` then `### nested` then `body`, and the second warm write emits `# title` then `## nested` then `body`. The same hash-count change happens for `## A` then `### B` then `## C`, for `## A` then `#### B`, for `intro` then `## title` then `### nested`, for `## A` then `###### Z`, and for a Hierarchy-shaped file whose first heading is `##`.
- Latest source edits stay in Md outline, Md read, Md write, Document format, Workspace .md text format, and the named tests.

## 3. Arch

- No findings.
- Cold read still runs `MdOutline.parseOutlineLines` and `MdRead.read`.
- Cold write still runs `MdWrite.write`. Warm write still runs `MdWrite.writeWarm`.
- Md reconcile still calls `MdRead.read` and `MdRead.rebuildFromAligned`.
- Document format cold parse still calls `MdRead.read`.
- Document format Md `parse` calls `parseMdText`. Md reconcile `parse` still expands sentence pieces from `splitLineSentences`. A heading line yields one piece.

## 4. Tests

- The four named reads from the ticket Outputs still call `MdRead.read` in Md document tests.
- ``heading body stays one node`` in that file checks that `MdRead.read` of `# One. Two.` keeps text `One. Two.` and no children.
- ``heading list number does not end the sentence`` in that file checks that `## 1. Story paths. More.` stays one heading Node.
- ``parse of a heading sentence line stays one span node`` in that file calls `DocumentFormat.parseMdText` and `MdReconcile.handler.parse` of `# One. Two.`
- ``write of intro then two top-level headings uses one hash then two`` in that file checks warm write of `intro` then `# A` then `x` then `# B` then `y` emits `# A` then `## B`, and that warm and cold write-read-write keep that text.
- ``write cold emits headings and lists`` and ``write cold keeps plain siblings tight and pre-blanks heading`` in that file expect one hash on the first depth-1 heading.
- ``write read write of a later heading sentence line then body keeps the text`` in that file checks cold and warm bytes of `intro` then `# One. Two.` then `body`.
- `requireOk`, `readDoc`, `kids`, `childTexts`, `coldText`, `warmText`, `withRead`, `graphWithDocument`, `shape`, `hierarchyExample`, and `assertWriteReadWriteStable` live in Md document tests.
- `scripts/agent-test.sh --full` started pid 2999. `scripts/check-test.sh 2999` printed `DONE` and `/tmp/ambit-full-suite-20261218-215140.log`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1991, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.
- `scripts/agent-test.sh --full` runs Server.Tests and Shared.Tests.

## 5. Miss

- **Wrong** — Write then read then write of a file whose first depth-1 heading is `##` and that heading has a nested heading child changes the nested heading's hash count. `headingHashCount` in Md write writes `#` for that first heading and d+1 hashes for the nested heading. Re-read of the written `#` line leaves the nested heading as a File child at depth 1, so the second write emits `##` for that nested heading. The ticket requires write then read then write to give the same text, for all md. The probe file is `## title` then `### nested` then `body`. The test belongs in Md document tests.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** **Tables** in Workspace .md text format still says `Two.` is a child of `# One. Two.`
- **Fix.** This review leaves **Tables** unread.
- **Problem.** [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) still says `# One. Two.` keeps `md-head` on `One.` and `Two.` is a plain child.
- **Fix.** Record that a heading line stays one Node.
- **Problem.** Markdown parse and write design story path 2.3 still says `md-head` writes `#` repeated to the heading depth.
- **Fix.** Record Alan's 2026-12-18 write rule: `#` for the file's first depth-1 heading, `##` for every later depth-1 heading, and d+1 hashes for depth d > 1.

## 7. Judgement

- Read, paste, Document format parse, and Md reconcile parse keep `# One. Two.` as one heading Node with text `One. Two.`
- `splitLineSentences` holds the heading-line rule once. `placeFileLine`, `parseMdText`, and Md reconcile `sentenceSpanLines` call that function.
- ``parse of a heading sentence line stays one span node`` calls `DocumentFormat.parseMdText`.
- Write then read then write stayed byte-stable on the probed files whose first heading is `#`, and on `## title` then `body`.
- Write then read of a later depth-1 heading saved as `##` parents the following line under that heading. Alan accepted that parentage change on 2026-12-18.
- A file starting with `## title` then `body` writes `# title`. Alan accepted that write on 2026-12-18.
- `OutlineLine.hashCount` in Md outline is queried by `placeFileLine` when a `#` heading pops the stack.
- Next step: build. Miss names write-read-write of a first `##` heading that has a nested heading child.

## Fix brief

- Read `headingHashCount` and `serializeLines` in Md write, `classifyContent` in Md outline, and `placeFileLine` in Md read.
- Make write then read then write of `## title` then `### nested` then `body` keep the same text. The first write currently emits `### nested`. Re-read of `# title` then `### nested` places `nested` at depth 1. The second write emits `## nested`.
- Add a Md document tests fact that cold and warm write-read-write of that file keep the written text.
- Test helpers: `requireOk`, `readDoc`, `coldText`, `warmText`, and `assertWriteReadWriteStable` in Md document tests.
