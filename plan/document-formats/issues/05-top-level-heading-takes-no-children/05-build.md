# 05 — A top-level heading takes no children build

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## Edit

`placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) keeps a heading line as one Node. `# One. Two.` has text `One. Two.` and no sentence-tail children.

`headingHashCount` in [Md write](src/Shared/documents/MdWrite.fs) still writes `#` for a childless first-line depth-1 heading. `serializeLines` records `hasChildren` from the heading's children. The sentence-tail ignore is gone.

[Md document tests](tests/Shared.Tests/MdDocumentTests.fs) now check that a heading line stays one Node. ``write read write of a later heading sentence line then body keeps the text`` and ``write read write of a later heading sentence line then a pipe line keeps the text`` run cold write and warm write.

[Workspace .md text format](plan/document-formats/workspace-format-md.md) states that a heading line is not split into sentences.

## Test

`scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests|FullyQualifiedName~ImportTextTests" shared`

Passed 94, failed 1, skipped 0.

``heading body stays one node``, ``heading list number does not end the sentence``, ``heading line before a table stays one node``, ``write read write of a first-line heading sentence tail keeps the input``, and ``write read write of a later heading sentence line then a pipe line keeps the text`` passed.

``write read write of a later heading sentence line then body keeps the text`` failed. Cold write of `intro`, `# One. Two.`, and `body` emits `intro`, `## One. Two.`, and `body`. Re-read parents `body` under that `##` heading. The second cold write joins `body` onto the heading line as `## One. Two. body`. Warm write of that triple also joins on the second write.

## Side effects

- A later `#` heading still writes `##`. Re-read of `## One. Two.` then `body` parents `body` under the heading, and write joins that childless plain line because the heading text ends a sentence.
- `splitLineSentences` in [Md outline](src/Shared/documents/MdOutline.fs) still splits a heading body. [Document format](src/Shared/documents/DocumentFormat.fs) parse and [Md reconcile](src/Shared/documents/MdReconcile.fs) parse still use that split.
- **Tables** in Workspace .md text format still says `Two.` is a child of `# One. Two.` Alan left that section closed.
- [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) still says `# One. Two.` keeps `md-head` on `One.` and `Two.` is a plain child.
- [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) still says `md-head` writes `#` repeated to the heading depth.
- A childless first-line `## title` still writes `# title`.
- Cold write still inserts a blank line before a heading that is not the first line.

## Check

Check: fail: write then read then write of `intro`, `# One. Two.`, and `body` joins `body` onto the heading on the second write.
