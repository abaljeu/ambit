# 05 — A top-level heading takes no children build

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## Edit

`splitLineSentences` in [Md outline](src/Shared/documents/MdOutline.fs) leaves a heading line as one piece. Document format Md `parse` in [Document format](src/Shared/documents/DocumentFormat.fs) and `MdReconcile.handler.parse` in [Md reconcile](src/Shared/documents/MdReconcile.fs) both call that function, so `# One. Two.` yields one span Node with text `One. Two.`

`placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) calls `splitLineSentences` for every line kind. The heading skip that kept a heading as one Node is gone, so the rule lives once.

`sentenceScanStart` in Md outline is gone. Heading lines no longer scan for sentence cuts, so a leading `N. ` on a heading needs no separate start index.

[Md document tests](tests/Shared.Tests/MdDocumentTests.fs) adds ``parse of a heading sentence line stays one span node``. Document format Md `parse` sits on a private cold handler, so the test rebuilds that same flatten, `splitLineSentences`, and `nestOutlineRows` composition, then calls `MdReconcile.handler.parse`. Both trees keep `# One. Two.` as one span Node with text `One. Two.`

## Test

The new parse fact failed before the split change: Document format parse of `# One. Two.` yielded text `One.`

`scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests|FullyQualifiedName~ImportTextTests|FullyQualifiedName~OutlineReconcileTests" shared`

Passed 112, failed 0, skipped 0.

``parse of a heading sentence line stays one span node``, ``heading body stays one node``, ``heading list number does not end the sentence``, ``parse span of two sentences yields two span nodes``, ``plain line splits on sentence marks``, and ``list and number bodies keep the marker on the first sentence`` passed.

## Side effects

- Parse of `## One. Two.` and `## 1. Story paths. More.` also keeps one heading span Node.
- Plain, list, star, and numbered sentence split stay as they were.
- Md read still keeps a heading line as one Node. The skip in `placeFileLine` is gone because `splitLineSentences` now returns that one piece.
- A heading Node that already has a childless plain child still writes that child on its own file line.
- **Tables** in [Workspace .md text format](plan/document-formats/workspace-format-md.md) still says `Two.` is a child of `# One. Two.` Alan left that section closed.
- [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) still says `# One. Two.` keeps `md-head` on `One.` and `Two.` is a plain child.
- [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) still says `md-head` writes `#` repeated to the heading depth.

## Check

Check: pass
