# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [05: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/746) against `origin/staging`. This round scores the branch as a whole, with focus on commit `ee92040d` Refactor heading outline, write, parse, and tests without behavior change, recorded in [05 — A top-level heading takes no children refactor](05-refactor.md).

[Document formats](plan/document-formats/project.md) has no `spec.md` and no `arch.md`. This review scores Spec against the ticket named above and [Workspace .md text format](plan/document-formats/workspace-format-md.md). This review scores Arch against [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). This review leaves the **Tables** section of Workspace .md text format unread.

## 1. Standards

- No findings.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan printed `headingOutlineDepth` at 3 lines, `takesNoChildren` at 3 lines, `outlineLine` at 6 lines, `mdParseRows` at 7 lines, `tailsForWrite` at 10 lines, `isDepth1Heading` at 3 lines, and `headingHashCount` at 12 lines.
- [Md outline](src/Shared/documents/MdOutline.fs) is 250 lines. [Md read](src/Shared/documents/MdRead.fs) is 366 lines. [Md write](src/Shared/documents/MdWrite.fs) is 419 lines. [Document format](src/Shared/documents/DocumentFormat.fs) is 277 lines.
- `classifyContent` in Md outline is 39 lines. `placeFileLine` in Md read is 29 lines. `serializeLines` in Md write is 37 lines. `splitLineSentences` in Md outline is 26 lines.
- [F# source](.agents/rules/fsharp-source.md) sets a function at 40 lines or under, a file at 800 lines or under, and a source line at 100 characters or under.
- The 110-character line in `classifyCodecForWrite` in Document format is already on `origin/staging`.
- `outlineOf` is gone. `outlineLine` takes `depth`, `text`, and `kind`. A heading sets `hashCount`. A table header sets `tableHeader`.

## 2. Spec

- `MdRead.read` of the Hierarchy example places `# level 1`, the line after it, and both `##` headings as File children. The first `##` keeps its deeper lines. A file that starts at `## title` keeps `body` under `title`.
- `takesNoChildren` in Md outline names a `#` heading line. `classifyContent` sets `active` to 0 from that predicate. `placeFileLine` in Md read pops the stack from the same predicate.
- `headingOutlineDepth` in Md outline sets `#` at depth 1. `##` through `######` sit at hash count − 1.
- `MdRead.read` of `# One. Two.` yields one heading Node with text `One. Two.`, class `md-head`, and no children. ``heading body stays one node`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) checks that read.
- `DocumentFormat.parseMdText` of `# One. Two.` yields one span Node with text `One. Two.` and no children. The Md `parse` arm of `coldHandlerFor` in Document format calls `parseMdText`. `mdParseRows` expands one flatten row through `MdOutline.splitLineSentences`.
- `MdReconcile.handler.parse` of `# One. Two.` yields one span Node with text `One. Two.` and no children. `sentenceSpanLines` in [Md reconcile](src/Shared/documents/MdReconcile.fs) calls `MdOutline.splitLineSentences`.
- `isDepth1Heading` in Md write names a substantive depth-1 heading. `headingHashCount` writes `#` for the first such heading, `##` for every later depth-1 heading, and d+1 hashes at depth d > 1.
- `tailsForWrite` in Md write leaves heading children on their own file lines and calls `plainTails` for every other kind.
- Cold write and warm write of `# title` then `body` keep that text. Cold write and warm write of `intro` then `# Later` then `body` emit `# Later`, and write-read-write keeps that text.
- Cold write and warm write of `intro` then `# A` then `x` then `# B` then `y` emit `# A` then `## B`. Write-read-write keeps that written text.
- The refactor commit changes outline construction, the shared `#` predicate, write hash naming, parse row expansion, and test helpers. Observable read, parse, and write bytes stay the same as the pre-refactor branch.
- **Accepted by Alan (2026-12-18)** — Read is flexible. A file that starts at `## title` keeps `body` under `title`.
- **Accepted by Alan (2026-12-18)** — Write then read of a later depth-1 heading saved as `##` parents the following line under that heading.
- **Accepted by Alan (2026-12-18)** — Write then read then write of `## title` then `### nested` then `body` changes the nested heading hash count. The first heading of a markdown file is `#`. Md that starts with `##` is outside the cases this ticket special-codes. The write rule stays: the first depth-1 heading writes `#`, every later depth-1 heading writes `##`, and a heading at depth d > 1 writes d+1 hashes.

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
- ``write of intro then two top-level headings uses one hash then two`` in that file checks warm write of `intro` then `# A` then `x` then `# B` then `y` emits `# A` then `## B`, and that `assertWriteReadWriteStable` keeps the written text.
- ``write cold emits headings and lists`` and ``write cold keeps plain siblings tight and pre-blanks heading`` in that file expect one hash on the first depth-1 heading.
- ``write read write of a later heading sentence line then body keeps the text`` in that file calls `assertWriteReadWriteStable` on `intro` then `# One. Two.` then `body`.
- Md document tests call `MdRead.read`, `MdWrite.write`, `MdWrite.writeWarm`, `DocumentFormat.parseMdText`, and `MdReconcile.handler.parse`. They hold no copy of `parseMdText`, `headingHashCount`, `takesNoChildren`, or `splitLineSentences`.
- `requireOk`, `readDoc`, `kids`, `childTexts`, `coldText`, `warmText`, `withRead`, `graphWithDocument`, `shape`, `hierarchyExample`, and `assertWriteReadWriteStable` live in Md document tests.
- `requireOk` and `applyGraphOnly` live in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) and [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs).
- `pasteNested`, `hasClass`, and `newTexts` live in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs).
- `scripts/agent-test.sh --full` started pid 2919. `scripts/check-test.sh 2919` printed `DONE` and `/tmp/ambit-full-suite-20261218-220612.log`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1991, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.
- `scripts/agent-test.sh --full` runs Server.Tests and Shared.Tests.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** **Tables** in Workspace .md text format still says `Two.` is a child of `# One. Two.`
- **Fix.** This review leaves **Tables** unread.
- **Problem.** [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) still says `# One. Two.` keeps `md-head` on `One.` and `Two.` is a plain child.
- **Fix.** Record that a heading line stays one Node.
- **Problem.** Markdown parse and write design story path 2.3 still says `md-head` writes `#` repeated to the heading depth.
- **Fix.** Record Alan's 2026-12-18 write rule: `#` for the file's first depth-1 heading, `##` for every later depth-1 heading, and d+1 hashes for depth d > 1.

## 7. Judgement

- The refactor keeps read, parse, and write behavior. `outlineOf` is gone. `outlineLine` builds `OutlineLine`. `takesNoChildren` is shared by `classifyContent` and `placeFileLine`. `isDepth1Heading` names the write heading that `headingHashCount` treats as depth 1. Md document tests reuse `assertWriteReadWriteStable`, `warmText`, and one parse assertion.
- `takesNoChildren` names the Node status of a `#` heading. `isDepth1Heading` names the Node status of a substantive depth-1 heading on write.
- Tests call `DocumentFormat.parseMdText`, `MdRead.read`, `MdWrite.write`, and `MdWrite.writeWarm`. They hold no test-side parse or hash-count copy.
- Read, paste, Document format parse, and Md reconcile parse keep `# One. Two.` as one heading Node with text `One. Two.`
- `splitLineSentences` holds the heading-line rule once. `placeFileLine`, `parseMdText`, and Md reconcile `sentenceSpanLines` call that function.
- Alan accepted on 2026-12-18 that read is flexible, that a later depth-1 heading saved as `##` takes following lines as children, and that md starting with `##` is not special-coded because the first heading of a markdown file is `#`.
- Next step: doc. Miss is empty.
