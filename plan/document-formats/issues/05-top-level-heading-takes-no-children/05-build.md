# 05 — A top-level heading takes no children build

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## Edit

`serializeLines` in [Md write](src/Shared/documents/MdWrite.fs) leaves `plainTails` unused for a heading Node. Every child of that heading starts its own file line. `plainTails` still joins childless plain children onto a parent whose text ends a sentence, for a parent that is not a heading.

[Workspace .md text format](plan/document-formats/workspace-format-md.md) **Sentences** adds that a heading Node writes each child on its own file line. **Tables** stays as it was.

Read, class assignment, line parse, and re-parse stay as the previous build left them. [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) needed no edit. ``write read write of a later heading sentence line then body keeps the text`` now passes.

## Test

`scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests|FullyQualifiedName~ImportTextTests" shared`

Passed 95, failed 0, skipped 0.

``write read write of a later heading sentence line then body keeps the text`` failed before this write change: the second write joined `body` onto `## One. Two.` It passed after the change. ``write read write of a later heading sentence line then a pipe line keeps the text``, ``heading body stays one node``, ``heading list number does not end the sentence``, ``heading line before a table stays one node``, and ``write read write of a first-line heading sentence tail keeps the input`` also passed.

## Side effects

- A heading Node that already has a childless plain child now writes that child on its own file line, including when the heading text ends a sentence. That graph can come from [Document format](src/Shared/documents/DocumentFormat.fs) parse or [Md reconcile](src/Shared/documents/MdReconcile.fs) parse, which still call `splitLineSentences` on a heading body.
- After cold write of `intro`, `# One. Two.`, and `body`, the later heading writes `## One. Two.` Re-read parents `body` under that heading. The second write keeps `body` on its own line.
- Sentence join still applies to a plain parent, a list parent, and a numbered parent.
- A childless first-line `## title` still writes `# title`.
- A later childless `#` still writes `##`.
- Cold write still inserts a blank line before a heading that is not the first line.
- `splitLineSentences` in [Md outline](src/Shared/documents/MdOutline.fs) still splits a heading body. Document format parse and Md reconcile parse still use that split.
- **Tables** in Workspace .md text format still says `Two.` is a child of `# One. Two.` Alan left that section closed.
- [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) still says `# One. Two.` keeps `md-head` on `One.` and `Two.` is a plain child.
- [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) still says `md-head` writes `#` repeated to the heading depth.

## Check

Check: pass
