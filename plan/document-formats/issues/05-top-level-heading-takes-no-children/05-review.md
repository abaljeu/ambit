# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [05: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/746) against `origin/staging`. This round scores the write-rule fix in commit `ebea40f1` Write markdown heading hashes from depth so a non-initial ## stays ## and commit `e8efd45d` Document the markdown heading write rule for ticket 05.

[Document formats](plan/document-formats/project.md) has no `spec.md` and no `arch.md`. This review scores Spec against [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md) and [Workspace .md text format](plan/document-formats/workspace-format-md.md). This review scores Arch against [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). This review leaves the **Tables** section of Workspace .md text format unread.

The latest source change is `headingHashCount` and `formatLine` in [Md write](src/Shared/documents/MdWrite.fs). `serializeLines` records `hasChildren` so the first-line exception can see the child list. [Md outline](src/Shared/documents/MdOutline.fs), [Md read](src/Shared/documents/MdRead.fs), class assignment, line parse, and re-parse are unchanged since the previous review.

A heading Node at depth d writes d+1 hashes. A depth-1 heading that is the file's first line and has no children writes `#`. Sentence tails stay children of a `#` heading, so `hasChildren` is true for `# One. Two.`

## 1. Standards

- **Judgement** — Argument Count. `outlineOf` in Md outline takes five positional arguments: `depth`, `text`, `kind`, `tableHeader`, and `hashCount`. Source: [Smell baseline](plan/context/SMELLS.md).
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan printed `headingOutlineDepth` at 3 lines and `headingHashCount` at 15 lines.
- Md write is 409 lines. Md outline is 258 lines. Md read is 365 lines.
- `headingHashCount` in Md write is 15 lines. `formatLine` is 16 lines. `serializeLines` is 36 lines.
- [F# source](.agents/rules/fsharp-source.md) sets a function at 40 lines or under, a file at 800 lines or under, and a source line at 100 characters or under.

## 2. Spec

- **Wrong** — `headingHashCount` in Md write writes `##` for a first-line `# One. Two.` heading because that heading has sentence child `Two.` Cold write of the graph from `# One. Two.` then `body` emits `## One. Two.` then `body`. Re-read of those bytes parents `body` under the heading. The second cold write joins `body` onto the heading line as `## One. Two. body`. Write then read then write changes the bytes. Warm write of the same pair also changes on the second write.
- **Wrong** — the same first write of `# One. Two.` then `| a |` emits `## One. Two.` then `| a |`. The second cold write emits `## One.` then `Two.` then `| a |`. Write then read then write changes the bytes.
- The Hierarchy example keeps `# level 1` on the first line because that heading has no children. File-level `## level 1` writes `##`. `### level 2` writes `###`. Cold write then read then cold write of that example keeps the same bytes. Warm write of that example equals the input.
- A childless first-line `## title` writes `# title`. A later write of that graph writes `# title`.
- A non-initial childless `# Title` writes `## Title`. A later write of that graph writes `## Title`.
- Commit `ebea40f1` changes Md write and [Md document tests](tests/Shared.Tests/MdDocumentTests.fs). Commit `e8efd45d` changes the ticket, [05-fix.md](05-fix.md), and the Heading rule, Heading text, and heading export row in Workspace .md text format.

## 3. Arch

- No findings.
- Cold read still runs `MdOutline.parseOutlineLines` and `MdRead.read`.
- Cold write still runs `MdWrite.write`. Warm write still runs `MdWrite.writeWarm`.
- [Md reconcile](src/Shared/documents/MdReconcile.fs) still calls `MdRead.read` and `MdRead.rebuildFromAligned`.
- [Document format](src/Shared/documents/DocumentFormat.fs) cold parse still calls `MdRead.read`.

## 4. Tests

- ``round trip of the Hierarchy example writes the same text`` in Md document tests reads the Hierarchy example and warm-writes it with that same text as `previousText`. Warm write keeps a previous line when the formatted line equals that previous line. The test fails when a `##` heading writes as `#`. The test is sound for that example. The example has no sentence tail on `# level 1`, so the test leaves the write-then-read-then-write break unobserved.
- ``write cold emits headings and lists`` in that file builds a heading Node `section` whose child is list Node `item`. Cold write still checks a heading line, one blank line, and `- item`. The expected heading line is now `## section`, which matches a depth-1 heading that has a child.
- ``write cold keeps plain siblings tight and pre-blanks heading`` in that file still checks tight plain siblings and one blank line before heading `Next`. The expected heading line is now `## Next`, which matches a depth-1 heading that is not the first line.
- ``sentence tail that owns a table writes on its own line`` in that file now expects first cold write `## One. Two.` then `| a |`. That first write joins the tail. The test then reads those written bytes and checks that `| a |` sits under `Two.` The test stops before a second write. The original intent was that a tail which owns a table writes on its own line.
- ``write with md-head emits hash line`` in that file still expects `# Title` for a childless first-line heading.
- The four named reads from the ticket Outputs still call `MdRead.read` in that file.
- `requireOk`, `readDoc`, `kids`, `childTexts`, `coldText`, `withRead`, `graphWithDocument`, and `hierarchyExample` live in Md document tests.
- `scripts/agent-test.sh --full` started pid 2739. `scripts/check-test.sh 2739` printed `DONE` and `/tmp/ambit-full-suite-20261218-194941.log`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1986, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.
- `dotnet test tests/CloudAgents.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1` passed 64, skipped 0, failed 0. `scripts/agent-test.sh --full` runs Server.Tests and Shared.Tests.

## 5. Miss

- **Wrong** — write then read then write is not idempotent when a first-line `#` heading has a sentence child and a following plain line. `headingHashCount` in Md write writes `##`. Re-read parents the following plain line under that heading. The second write joins that plain line. The test belongs in Md document tests.
- **Wrong** — ``sentence tail that owns a table writes on its own line`` in Md document tests no longer checks that the tail writes on its own line, and it does not write a second time after the re-read.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** Markdown parse and write design story path 2.3 still says `md-head` writes `#` repeated to the heading depth.
- **Fix.** Record the write rule: depth d writes d+1 hashes, except a depth-1 heading that is the file's first line and has no children, which writes `#`.

- **Problem.** `formatLine` in Md write wrote `#` repeated to tree depth, so a File-level `##` heading wrote as `#`.
- **Fix.** Emit d+1 hashes, with the first-line childless exception.
- Accepted. Commit `ebea40f1` writes those hashes. Warm write of the Hierarchy example keeps `## level 1`.

## 7. Judgement

- The Hierarchy warm round-trip is a sound check that formatted heading lines match that example.
- Counting sentence tails as children follows the written exception, and that count is what turns `# One. Two.` into `## One. Two.`
- `SerializedLine.hasChildren` in Md write is queried by `headingHashCount`.
- The latest source change stays in heading hash emission. Read, classes, line parse, and re-parse stay as the previous review left them.

## Fix brief

- Read `headingHashCount`, `serializeLines`, `plainTails`, and `formatLine` in Md write.
- Read `classifyContent` in Md outline and `placeFileLine` in Md read for `#` parentage and sentence tails.
- Change `headingHashCount` so write then read then write of a first-line `#` heading with a sentence child and a following plain line keeps the same bytes.
- Add that write-then-read-then-write check in Md document tests.
- Restore ``sentence tail that owns a table writes on its own line`` so a second write still matches the first write.
- Test helpers: `readDoc`, `coldText`, `withRead`, `kids`, and `childTexts` in Md document tests.
