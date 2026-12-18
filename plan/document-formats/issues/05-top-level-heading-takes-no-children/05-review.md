# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [05: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/746) against `origin/staging`. This round scores the latest write-rule fix in commit `a8b5cd61` Ignore sentence tails when a first-line markdown heading writes hashes and commit `ebe9076d` Document that sentence tails do not count as heading children on write.

[Document formats](plan/document-formats/project.md) has no `spec.md` and no `arch.md`. This review scores Spec against [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md) and [Workspace .md text format](plan/document-formats/workspace-format-md.md). This review scores Arch against [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). This review leaves the **Tables** section of Workspace .md text format unread.

The latest source change is `serializeLines` and `headingHashCount` in [Md write](src/Shared/documents/MdWrite.fs). `serializeLines` records `hasChildren` from the children that remain after `plainTails`. `headingHashCount` then lets a first-line depth-1 heading write `#` when those remaining children are empty. [Md outline](src/Shared/documents/MdOutline.fs), [Md read](src/Shared/documents/MdRead.fs), class assignment, line parse, and re-parse are unchanged since the previous review.

A heading Node at depth d writes d+1 hashes. A depth-1 heading that is the file's first line and has no children other than its own sentence tails writes `#`. Write then read then write of `# One. Two.` then `body` keeps those bytes. The same cycle on a later `# One. Two.` heading still changes the bytes.

## 1. Standards

- **Judgement** — Argument Count. `outlineOf` in Md outline takes five positional arguments: `depth`, `text`, `kind`, `tableHeader`, and `hashCount`. Source: [Smell baseline](plan/context/SMELLS.md).
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0 after this report. The scan printed `headingOutlineDepth` at 3 lines and `headingHashCount` at 17 lines.
- Md write is 412 lines. Md outline is 258 lines. Md read is 365 lines.
- `headingHashCount` in Md write is 17 lines. `formatLine` is 16 lines. `serializeLines` is 36 lines.
- [F# source](.agents/rules/fsharp-source.md) sets a function at 40 lines or under, a file at 800 lines or under, and a source line at 100 characters or under.

## 2. Spec

- Cold write, read, and cold write of `# One. Two.` then `body` both equal that input. Warm write of that pair is also idempotent. The previous Miss on that first-line pair is closed.
- After read of `# One. Two.` then `| a |`, `Two.` is a childless sentence tail and `| a |` sits beside the heading. Cold write emits `# One. Two.` then `| a |`. A second cold write equals the first.
- Read of `## One. Two.` then `| a |` parents `| a |` under `Two.` Cold write emits `## One.` then `Two.` then `| a |`. A second cold write equals the first. A constructed first-line heading whose sentence tail owns `| a |` writes those same three lines, and the second cold write equals the first.
- **Wrong** — `headingHashCount` in Md write writes `##` for a later depth-1 heading `One.` whose sentence child is `Two.` Cold write of `intro`, `# One. Two.`, and `body` emits `intro`, `## One. Two.`, and `body`. Re-read parents `body` under that heading. The second cold write joins `body` onto the heading line as `## One. Two. body`. Warm write of the same triple also changes on the second write.
- **Wrong** — the same later heading before `| a |` writes `## One. Two.` then `| a |`. Re-read parents `| a |` under `Two.` The second cold write emits `## One.` then `Two.` then `| a |`. Warm write of that triple also changes on the second write.
- A childless first-line `## title` writes `# title`. A later write of that graph writes `# title`.
- A later childless `# Title` writes `## Title`. A later write of that graph writes `## Title`.
- Commit `a8b5cd61` changes Md write and [Md document tests](tests/Shared.Tests/MdDocumentTests.fs). Commit `ebe9076d` changes [05-fix.md](05-fix.md) and the Heading rule, Heading text, and heading export row in Workspace .md text format.

## 3. Arch

- No findings.
- Cold read still runs `MdOutline.parseOutlineLines` and `MdRead.read`.
- Cold write still runs `MdWrite.write`. Warm write still runs `MdWrite.writeWarm`.
- [Md reconcile](src/Shared/documents/MdReconcile.fs) still calls `MdRead.read` and `MdRead.rebuildFromAligned`.
- [Document format](src/Shared/documents/DocumentFormat.fs) cold parse still calls `MdRead.read`.

## 4. Tests

- ``write read write of a first-line heading sentence tail keeps the input`` in Md document tests reads `# One. Two.` then `body`, cold-writes, reads those bytes, and cold-writes again. Both writes equal the input. The test is sound for that first-line pair.
- ``sentence tail that owns a table writes on its own line`` in that file reads `# One. Two.` then `| a |`. After that read, `Two.` has no children, and `| a |` sits beside the heading. The test then checks that the first cold write equals `# One. Two.` then `| a |`, that re-read keeps the same shape, and that the second cold write equals the first. Those checks are sound for that file. The test leaves a sentence tail that owns a table unobserved.
- ``round trip of the Hierarchy example writes the same text`` in that file still warm-writes the Hierarchy example against that same text.
- ``write with md-head emits hash line`` in that file still expects `# Title` for a childless first-line heading.
- The four named reads from the ticket Outputs still call `MdRead.read` in that file.
- `requireOk`, `readDoc`, `kids`, `childTexts`, `coldText`, `withRead`, `graphWithDocument`, `shape`, and `hierarchyExample` live in Md document tests.
- `scripts/agent-test.sh --full` started pid 2741. `scripts/check-test.sh 2741` printed `DONE` and `/tmp/ambit-full-suite-20261218-203530.log`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1987, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.
- `dotnet test tests/CloudAgents.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1` passed 64, skipped 0, failed 0. `scripts/agent-test.sh --full` runs Server.Tests and Shared.Tests.

## 5. Miss

- **Wrong** — write then read then write is not idempotent when a later `#` heading has a sentence child and a following plain line. `headingHashCount` in Md write writes `##`. Re-read parents the following plain line under that heading. The second write joins that plain line. The test belongs in Md document tests.
- **Wrong** — write then read then write is not idempotent when a later `#` heading has a sentence child and a following pipe line. The first write emits `## One. Two.` then `| a |`. Re-read parents `| a |` under `Two.` The second write emits `Two.` on its own line. The test belongs in Md document tests.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** Markdown parse and write design story path 2.3 still says `md-head` writes `#` repeated to the heading depth.
- **Fix.** Record the write rule: depth d writes d+1 hashes, except a depth-1 heading that is the file's first line and has no children other than its own sentence tails, which writes `#`.

## 7. Judgement

- The latest source change stays in heading hash emission. Read, classes, line parse, and re-parse stay as the previous review left them.
- Ignoring childless sentence tails on a first-line heading is the change that keeps `# One. Two.` then `body` idempotent.
- `SerializedLine.hasChildren` in Md write is queried by `headingHashCount`.
- A later `# Title` then `body` writes `## Title` then `body`. Re-read parents `body` under that heading. The second write still emits those same bytes, because `Title` does not end a sentence.
- Next step: build. Miss names two remaining write-then-read-then-write breaks.

## Fix brief

- Read `headingHashCount`, `serializeLines`, `plainTails`, and `formatLine` in Md write.
- Read `classifyContent` in Md outline and `placeFileLine` in Md read for `#` parentage and sentence tails.
- Change `headingHashCount` so write then read then write of a later `#` heading with a sentence child and a following plain line keeps the same bytes.
- Keep the same cycle stable when that later heading is followed by a pipe line.
- Add those write-then-read-then-write checks in Md document tests.
- Test helpers: `readDoc`, `coldText`, `withRead`, `kids`, `childTexts`, and `shape` in Md document tests.
