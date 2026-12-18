# 05 — A top-level heading takes no children: write-rule fix

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## What changed

- `headingHashCount` in [Md write](src/Shared/documents/MdWrite.fs) treats a first-line depth-1 heading as childless when its only children are its own sentence tails, so that heading writes `#`.
- `serializeLines` in Md write records `hasChildren` from the children that remain after `plainTails`, so `headingHashCount` can ignore those sentence tails.
- [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) adds ``write read write of a first-line heading sentence tail keeps the input``. Cold write, read, and cold write of `# One. Two.` then `body` both equal that input.
- ``sentence tail that owns a table writes on its own line`` in that file expects first cold write `# One. Two.` then `| a |`, then reads those bytes and checks that the second cold write equals the first.
- [Workspace .md text format](plan/document-formats/workspace-format-md.md) adds that sentence tails do not count as children on the Heading rule, on Heading text, and on the heading export row.
- Alan dropped the Tables-section edit on 2026-12-18. This fix leaves **Tables** unchanged.
- Read, classes, line parse, and re-parse stay unchanged.

## Tests run and results

`scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests|FullyQualifiedName~ImportTextTests" shared`

Passed 93, failed 0, skipped 0.

``write read write of a first-line heading sentence tail keeps the input`` failed before the hash-count change: cold write turned `# One. Two.` into `## One. Two.` It passed after the change.

``sentence tail that owns a table writes on its own line`` failed before the hash-count change for the same first-write hash. It passed after the change, and the second cold write equalled the first.

## Side effects

- Read still parents sentence tails of `#` under that heading. Those tails join onto the heading line on write.
- A sentence tail that still has children, such as a pipe line under that tail, still counts as a child. A first-line heading with that tail writes `##`.
- After read of `# One. Two.` then `| a |`, the pipe line sits beside the `#` heading, so `Two.` is a childless sentence tail and cold write emits `# One. Two.` then `| a |`.
- A file whose first heading is a childless `## title` writes `# title`.
- A non-initial childless `#` writes `##`.
- Cold write still inserts a blank line before a heading that is not the first line. The Hierarchy round-trip uses warm write so those blanks stay as in the input.
- [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) still says `md-head` writes `#` repeated to the heading depth.
- **Tables** still says the carrier under `# H` is a child of that heading. Alan left that section closed for this fix.
