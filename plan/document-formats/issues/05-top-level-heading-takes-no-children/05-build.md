# 05 — A top-level heading takes no children build

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## Edit

`parseMdText` in [Document format](src/Shared/documents/DocumentFormat.fs) holds the Md cold-parse body: newline normalize, `MdOutline.flattenText`, `MdOutline.splitLineSentences`, and `OutlineDocument.nestOutlineRows`. The Md `parse` arm of private `coldHandlerFor` calls `parseMdText`.

``parse of a heading sentence line stays one span node`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) calls `DocumentFormat.parseMdText` on `# One. Two.` and still calls `(MdReconcile.handler OutlineLcs.diffTexts).parse` on that same text. `documentFormatMdParse` is gone.

This run leaves `headingHashCount` and later `#` write-read parentage unchanged. That Miss waits on Alan.

## Test

`scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests|FullyQualifiedName~ImportTextTests|FullyQualifiedName~OutlineReconcileTests|FullyQualifiedName~DocumentAssemblyTests" shared`

Passed 133, failed 0, skipped 0.

``parse of a heading sentence line stays one span node`` passed. Document format parse and Md reconcile parse of `# One. Two.` each keep one span Node with text `One. Two.` and no children.

## Side effects

- Md parse still yields the same span tree. The handler still ignores graph and document root id.
- `parseMdText` returns `Result<SpanNode, string>` and always wraps `Ok`, matching the prior Md `parse` arm.
- Later `#` heading write still emits `##` when that heading is not the first substantive line.

## Check

Check: pass
