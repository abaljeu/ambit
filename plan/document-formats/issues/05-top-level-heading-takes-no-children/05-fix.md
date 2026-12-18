# 05 — A top-level heading takes no children: write-rule fix

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## What changed

- `formatLine` in [Md write](src/Shared/documents/MdWrite.fs) writes heading hashes from the write rule: depth d writes d+1 hashes, except a depth-1 heading that is the file's first line and has no children, which writes `#`.
- `serializeLines` records whether the heading Node has children, so that first-line exception can see the child list.
- [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) adds ``round trip of the Hierarchy example writes the same text``. Warm write of the Hierarchy example equals the input.
- The same test file updates ``write cold emits headings and lists``, ``write cold keeps plain siblings tight and pre-blanks heading``, and ``sentence tail that owns a table writes on its own line`` so their expected hashes follow the write rule.
- [Workspace .md text format](plan/document-formats/workspace-format-md.md) states the write rule on the Heading rule, on Heading text, and on the heading export row.
- The ticket scope names that write rule in one line.
- Alan dropped the Tables-section edit on 2026-12-18. This fix leaves **Tables** unchanged.

## Tests run and results

`scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests" shared`

Passed 91, failed 0, skipped 0.

``round trip of the Hierarchy example writes the same text`` failed before the write change: warm write turned `## level 1` into `# level 1`. It passed after the write change.

## Side effects

- Read still parents sentence tails of `#` under that heading. A first-line `# One. Two.` heading therefore has a child, so cold write emits `## One. Two.`
- Re-read of that written `## One. Two.` plus `| a |` parents the pipe line under `Two.`
- A file whose first heading is a childless `## title` writes `# title`.
- A non-initial childless `#` writes `##`.
- Cold write still inserts a blank line before a heading that is not the first line. The Hierarchy round-trip uses warm write so those blanks stay as in the input.
- [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) still says `md-head` writes `#` repeated to the heading depth.
- **Tables** still says the carrier under `# H` is a child of that heading. Alan left that section closed for this fix.
