# 05 — A top-level heading takes no children

Check: pass

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

Review: [05 — A top-level heading takes no children](05-review.md)

## 1. Refactors (no behavior change)

[x] `src/Shared/documents/OutlineDocument.fs`: replaced 5-argument `flatLeafLine` with 1-argument `asLeaf`.
[x] `src/Shared/documents/MdOutline.fs`: replaced 5-argument `outlineOf` with 3-argument `internal outlineLine` (defaults `tableHeader = false`, `takesChildren = true`) and record `with` overrides in `classifyContent`.
[x] `src/Shared/documents/MdOutline.fs`: bundled `(expand, normalized, spanned, substantive)` into `private SpanContext` so `lineEndInArtifact`, `absorbedSpan`, `sentenceSpanLines`, and `fileSpanLines` pass the context record instead of repeating positional arguments.
[x] `src/Shared/documents/MdOutline.fs`: updated `makeOutlineSpan` to call `OutlineDocument.flatLine` and wrap with `OutlineDocument.asLeaf` when `not line.takesChildren`.
[x] `src/Shared/documents/MdRead.fs`: changed `pushNode` from 7 positional parameters to 4 by reusing `MdOutline.OutlineLine`, updating `addSentenceTails`, `placeFileLine`, and `placeTableHeader`.
[x] `src/Shared/documents/MdWrite.fs`: introduced `private VisitContext` and extracted `private buildSerializedLine` (29 lines) so `serializeLines` stays under the 40-line cap.
[x] `src/Shared/documents/MdWrite.fs`: extracted `private resolveEdit` to remove duplicated `nodeId` / `sameTextLine` lookup between `formatEdit` and `kindOfEdit`.
[x] `src/Shared/documents/MdReconcile.fs`: removed unused `open System` and forwarding wrappers `toSpanTree` and `toAlignTree`, calling `MdOutline.spanTree` directly.

## 2. Verification

[x] `python3 scripts/standards-scan.py` exited 0 with no violations (`buildSerializedLine`: 29 lines, `resolveEdit`: 8 lines, `asLeaf`: 3 lines, `absorbedSpan`: 21 lines, `lineEndInArtifact`: 6 lines).
[x] Targeted tests (`scripts/agent-test.sh --filter "MdDocumentTests|ImportDocumentTests|DocumentColdParseTests|OutlineDocumentTests"`): 97 passed, 0 failed, 0 skipped (before tightening `buildSerializedLine` whitespace).
[x] Client Fable compile and esbuild bundle (`dotnet fable src/Client --outDir src/Server/wwwroot --sourceMaps && npm run bundle`): exited 0 (`Program.bundle.js` 533.4kb).
[x] Full suite (`ensure-test-postgres && scripts/agent-test.sh --full`, log `/tmp/ambit-full-suite-20261219-030531.log`):
  - `tests/Server.Tests`: 853 passed, 1 skipped, 0 failed.
  - `tests/Shared.Tests`: 1994 passed, 4 skipped, 0 failed.
