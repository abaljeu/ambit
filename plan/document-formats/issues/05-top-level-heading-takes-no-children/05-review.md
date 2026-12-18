# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [05: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/746) against `origin/staging`. This round scores the branch as a whole, with focus on commit `c2f6afd5` Keep a markdown heading line as one Node on read, commit `0b6f5914` Document that a markdown heading line is not split into sentences, and commit `00be1af2` Keep heading children on their own markdown write lines.

[Document formats](plan/document-formats/project.md) has no `spec.md` and no `arch.md`. This review scores Spec against the ticket named above and [Workspace .md text format](plan/document-formats/workspace-format-md.md). This review scores Arch against [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). This review leaves the **Tables** section of Workspace .md text format unread.

The latest source change is `serializeLines` in [Md write](src/Shared/documents/MdWrite.fs). A heading Node skips `plainTails`, so every child of that heading starts its own file line. `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) keeps a heading line as one Node. `headingHashCount` in Md write writes d+1 hashes, except a childless first-line depth-1 heading, which writes `#`.

## 1. Standards

- **Hard** — `serializeLines` in Md write is 41 lines. [F# source](.agents/rules/fsharp-source.md) sets a function at 40 lines or under.
- **Judgement** — Argument Count. `outlineOf` in [Md outline](src/Shared/documents/MdOutline.fs) takes five positional arguments: `depth`, `text`, `kind`, `tableHeader`, and `hashCount`. Source: [Smell baseline](plan/context/SMELLS.md).
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan printed `headingOutlineDepth` at 3 lines and `headingHashCount` at 15 lines.
- Md write is 414 lines. Md outline is 258 lines. Md read is 369 lines.
- `headingHashCount` in Md write is 15 lines. `formatLine` is 16 lines. `placeFileLine` in Md read is 32 lines.
- F# source sets a function at 40 lines or under, a file at 800 lines or under, and a source line at 100 characters or under.

## 2. Spec

- `MdRead.read` of `# One. Two.` yields one heading Node with text `One. Two.`, class `md-head`, and no children. ``heading body stays one node`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) checks that read.
- `DocumentColdParse.planPasteOps` of `# One. Two.` emits `NewNode` text `One. Two.` and class `md-head`. Paste uses `DocumentColdParse.planApplyCold`, which calls `MdRead.read`.
- Cold `ImportDocument.planParseFile` of `# One. Two.` emits `NewNode` text `One. Two.` and class `md-head`. Warm import of the same bytes returns no ops. `DocumentWarm.readArtifact` of those bytes keeps one heading Node with text `One. Two.`
- `MdReconcile.reconcile` of unchanged `# One. Two.` keeps one heading Node with text `One. Two.` Warm reconcile rebuilds through `MdRead.rebuildFromAligned` and `placeFileLine`.
- **Wrong** — `splitLineSentences` in Md outline still returns two pieces for `MdLineKind.Head` and text `One. Two.`: `One.` and `Two.`
- **Wrong** — Document format Md `parse` in [Document format](src/Shared/documents/DocumentFormat.fs) still calls `splitLineSentences` on each flatten row. Parse of `# One. Two.` yields span text `One.` with child `Two.`
- **Wrong** — `sentenceSpanLines` in [Md reconcile](src/Shared/documents/MdReconcile.fs) still calls `splitLineSentences`. `MdReconcile.handler.parse` of `# One. Two.` yields span text `One.` with child `Two.` Parse of `## One. Two.` yields the same split.
- Cold read, paste, import, and Md reconcile read therefore give one tree for `# One. Two.` Document format parse and Md reconcile parse give a different tree. That split contradicts Alan's 2026-12-18 decision that a heading line stays one Node, and it contradicts **Line breaks**, **Heading**, and **Sentences** in Workspace .md text format.
- `serializeLines` in Md write leaves `plainTails` unused for a heading Node. A constructed heading `One.` with childless plain child `Two.` writes `## One.` then `Two.` on the next line. Re-read keeps `Two.` under that `##` heading. A second cold write equals the first.
- Cold write then read then cold write is stable for `# One. Two.`, `# One. Two.` then `body`, later `# One. Two.` then `body`, later `# One. Two.` then `| a |`, `## title`, `## title` then `body`, later `# Title` then `body`, `## One. Two.` then `body`, `# One. Two. Three.`, `# Hello? World!`, and `## 1. Story paths. More.` Warm write of the later-heading pairs with `body` and with `| a |` is also stable.
- A childless first-line `## title` writes `# title`. A later childless `# Title` writes `## Title`. A first-line `## title` with body writes `## title`.
- ``write read write of a later heading sentence line then body keeps the text`` and ``write read write of a later heading sentence line then a pipe line keeps the text`` in Md document tests both pass. The previous Miss on those later-heading cycles is closed.
- Source edits stay in Md outline, Md read, Md write, and the Shared tests those edits need. Document format parse and Md reconcile parse stay as they were.

## 3. Arch

- No findings.
- Cold read still runs `MdOutline.parseOutlineLines` and `MdRead.read`.
- Cold write still runs `MdWrite.write`. Warm write still runs `MdWrite.writeWarm`.
- Md reconcile still calls `MdRead.read` and `MdRead.rebuildFromAligned`.
- Document format cold parse still calls `MdRead.read`.
- Document format Md `parse` and Md reconcile `parse` still expand sentence pieces from `splitLineSentences`.

## 4. Tests

- The four named reads from the ticket Outputs still call `MdRead.read` in Md document tests.
- ``heading body stays one node`` in that file checks that `MdRead.read` of `# One. Two.` keeps text `One. Two.` and no children.
- ``heading list number does not end the sentence`` in that file checks that `## 1. Story paths. More.` stays one heading Node.
- ``heading line before a table stays one node`` in that file reads `# One. Two.` then `| a |`, checks one heading Node, and checks cold write-read-write.
- ``write read write of a first-line heading sentence tail keeps the input`` in that file cold write-read-writes `# One. Two.` then `body` and asserts both passes equal the input bytes.
- ``parse span of two sentences yields two span nodes`` in that file still checks plain `One. Two.` Md document tests have no fact that parse of `# One. Two.` stays one span Node.
- `requireOk`, `readDoc`, `kids`, `childTexts`, `coldText`, `withRead`, `graphWithDocument`, `shape`, `hierarchyExample`, and `assertWriteReadWriteStable` live in Md document tests.
- `scripts/agent-test.sh --full` started pid 2733. `scripts/check-test.sh 2733` printed `DONE` and `/tmp/ambit-full-suite-20261218-210247.log`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1989, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.
- `scripts/agent-test.sh --full` runs Server.Tests and Shared.Tests.

## 5. Miss

- **Wrong** — Document format Md `parse` in Document format and `MdReconcile.handler.parse` in Md reconcile still split a heading body through `splitLineSentences` in Md outline. Parse of `# One. Two.` yields `One.` with child `Two.` Cold read, paste, import, and Md reconcile read of that same text yield one heading Node with text `One. Two.` The test belongs in Md document tests.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `splitLineSentences` in Md outline still splits a heading body. Document format parse and Md reconcile parse still use that split.
- **Fix.** Stop sentence splitting for heading lines on those parse paths so they match md read. This review records that split under Miss, because Spec requires one Node for a heading line.
- **Problem.** **Tables** in Workspace .md text format still says `Two.` is a child of `# One. Two.`
- **Fix.** This review leaves **Tables** unread.
- **Problem.** [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) still says `# One. Two.` keeps `md-head` on `One.` and `Two.` is a plain child.
- **Fix.** Record that a heading line stays one Node.
- **Problem.** Markdown parse and write design story path 2.3 still says `md-head` writes `#` repeated to the heading depth.
- **Fix.** Record the write rule: depth d writes d+1 hashes, except a depth-1 heading that is the file's first line and has no children, which writes `#`.

## 7. Judgement

- Md read, paste, import, and Md reconcile read keep `# One. Two.` as one heading Node. Document format parse and Md reconcile parse still split that heading body. Those parse trees contradict decision (1).
- Md write keeps every child of a heading Node on its own file line. Decision (2) holds on the write path.
- `headingHashCount` writes d+1 hashes, except a childless first-line depth-1 heading, which writes `#`. Decision (3) holds on the probed files.
- Write then read then write stayed stable on the probed markdown files, including later `# One. Two.` headings.
- `SerializedLine.hasChildren` in Md write is queried by `headingHashCount`.
- `OutlineLine.hashCount` in Md outline is queried by `placeFileLine` when a `#` heading pops the stack.
- Next step: build. Miss names the heading split that remains on Document format parse and Md reconcile parse.

## Fix brief

- Read `splitLineSentences` in Md outline, the Md `parse` arm in Document format, and `sentenceSpanLines` in Md reconcile.
- Read `placeFileLine` in Md read for the heading path that already keeps one Node.
- Stop heading sentence split on Document format parse and Md reconcile parse so `# One. Two.` yields one span Node with text `One. Two.`
- Keep plain, list, and numbered sentence split as it is.
- Add a parse fact in Md document tests that `# One. Two.` stays one span Node. Cover Document format parse if that seam is reachable from Shared tests.
- Test helpers: `requireOk` in Md document tests. The existing parse seam is `(MdReconcile.handler OutlineLcs.diffTexts).parse`.
