# 05 — A top-level heading takes no children build

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## Edit

`headingHashCount` in [Md write](src/Shared/documents/MdWrite.fs) writes `#` for the file's first depth-1 heading Node, whether or not that heading is the first line and whether or not it has children. Every later depth-1 heading writes `##`. A heading at depth d > 1 writes d+1 hashes. The children condition and the first-file-line condition are gone. `SerializedLine.hasChildren` is gone.

``write cold emits headings and lists`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) expects `# section`. ``write cold keeps plain siblings tight and pre-blanks heading`` expects `# Next`. ``write of intro then two top-level headings uses one hash then two`` warm-writes `intro` then `# A` then `x` then `# B` then `y` as `intro` then `# A` then `x` then `## B` then `y`, and warm write-read-write keeps that text.

[Workspace .md text format](plan/document-formats/workspace-format-md.md) states that write rule on **Heading**, **Heading text**, and the heading export row. **Tables** is unchanged. Md read, class, line parse, and re-parse stay unchanged.

## Test

`scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests|FullyQualifiedName~ImportTextTests|FullyQualifiedName~OutlineReconcileTests|FullyQualifiedName~DocumentAssemblyTests" shared`

Passed 134, failed 0, skipped 0.

``write of intro then two top-level headings uses one hash then two`` failed before the hash-count change: cold write emitted `## A` after `intro`. It passed after the change.

## Side effects

- Cold write still inserts a blank line before a heading that is not the first line. Warm write of the named intro file keeps the source blanks and changes only `# B` to `## B`.
- A later depth-1 heading writes `##`, so re-read of that write parents the following line under that heading. Alan accepted that parentage change on 2026-12-18. Write then read then write keeps the written text.
- A file whose first heading is `## title` then `body` writes `# title` then `body`, including when `body` was a child of `title`. Re-read then places `body` beside `title`.
- `intro` then `# Later` then `body` writes `# Later`, because that heading is the file's first depth-1 heading. Re-read keeps `body` beside it.
- [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) still says `md-head` writes `#` repeated to the heading depth.

## Check

Check: pass
