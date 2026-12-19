# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../workspace-format-md.md]]
Arch: [[../../arch-md-parse-write.md]]

The range is pull request [PR 748 — Markdown: top-level # heading takes no children](https://github.com/abaljeu/ambit/pull/748) (`50d86c9`) against `origin/staging`.

## 1. Standards

- `python3 scripts/standards-scan.py --diff origin/staging` exited 0. All scan-measured functions are 29 lines or under, line lengths are 100 characters or under, and no tab, `mutable`, glossary phrase, or markdown rule hits occurred.
- **Hard** — `src/Shared/documents/MdRead.fs` `pushNode`: breaks [.agents/rules/fsharp-source.md](../../../../.agents/rules/fsharp-source.md) parameter grouping rule. Adding `keepOpen` raised `pushNode` to 7 positional parameters; reuse `MdOutline.OutlineLine` so `pushNode` takes 4 parameters.
- **Hard** — `src/Shared/documents/MdWrite.fs` `serializeLines` (lines 109–151, 43 lines): breaks `.agents/rules/fsharp-source.md` limit of 40 lines or less per function. Extract `VisitContext` and `buildSerializedLine` so every function is 40 lines or under.
- **Hard** — `src/Shared/documents/MdOutline.fs` `sentenceSpanLines` (6 params), `fileSpanLines` (5 params), `absorbedSpan` (4 params), and `outlineOf` (5 params with boolean flags): breaks `.agents/rules/fsharp-source.md` parameter grouping rule (and `SMELLS.md` **Data Clumps** and **Argument Count**). Bundle span state into `SpanContext` and replace `outlineOf` with 3-argument `outlineLine` plus record `with` overrides.
- **Judgement** — `src/Shared/documents/OutlineDocument.fs` `flatLeafLine`: **Duplicated Code** / **Argument Count** (`SMELLS.md`). Duplicates all 5 arguments of `flatLine` only to set `takesChildren = false`; replace with 1-argument `asLeaf`.
- **Judgement** — `src/Shared/documents/MdWrite.fs` `formatEdit` and `kindOfEdit`: **Duplicated Code** (`SMELLS.md`). Both repeat the `match edit.nodeId with | Some id -> Map.tryFind id warm.byId | None -> sameTextLine warm.expected edit` lookup. Extract `resolveEdit`.
- **Judgement** — `src/Shared/documents/MdReconcile.fs`: **Middle Man** (`SMELLS.md`) and unused import. `open System` is unused after moving span helpers out, and `toSpanTree` and `toAlignTree` only forward to `MdOutline.spanTree`.

## 2. Spec

- All read, write, span, and format specification requirements in [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md) and [Workspace .md text format](../../workspace-format-md.md) are met.
- **Unnamed** — `MdOutline.spanTree` in `src/Shared/documents/MdOutline.fs`: moved from private `MdReconcile.spanTree` so cold parse in `DocumentFormat` and warm reconcile in `MdReconcile` share one tree builder.
- **Unnamed** — `OutlineDocument.FlatOutlineLine.takesChildren` and `OutlineDocument.flatLeafLine` (to be refactored to `asLeaf`) in `src/Shared/documents/OutlineDocument.fs`: lets a flat line close immediately without staying on the parent stack.

## 3. Arch

- No findings.

## 4. Tests

- Targeted run on `50d86c9` (`scripts/agent-test.sh --filter "MdDocumentTests|ImportDocumentTests|DocumentColdParseTests"`): 95 passed, 0 failed, 0 skipped.
- Mapped run on `50d86c9` (`scripts/agent-test.sh`): 97 passed, 0 failed, 0 skipped (includes `OutlineDocumentTests`).
- Full suite on `50d86c9` (`ensure-test-postgres && scripts/agent-test.sh --full`, log `/tmp/ambit-full-suite-20261218-223003.log`):
  - `tests/Server.Tests`: 853 passed, 1 skipped, 0 failed.
  - `tests/Shared.Tests`: 1994 passed, 4 skipped, 0 failed.
- Client Fable compile and esbuild bundle (`dotnet fable src/Client --outDir src/Server/wwwroot --sourceMaps && npm run bundle`): exited 0 (`Program.bundle.js` 533.0kb).
- Test helpers used by the change's tests:
  - `readDoc`, `coldText`, `shape`, `assertColdRoundTrip`, `graphWithDocument`, `withRead`, `childTexts`, `structuralOf`, `requireOk` in `tests/Shared.Tests/MdDocumentTests.fs`.
  - `applyGraphOnly` in `tests/Shared.Tests/ParseApplyHelpers.fs`.
  - `pasteNested`, `hasClass`, `newTexts`, `stubRoot` in `tests/Shared.Tests/DocumentColdParseTests.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `plan/document-formats/arch-md-parse-write.md` still reflects pre-change heading depth, heading sentence splitting, and private `MdReconcile.spanTree`.
- **Fix.** Update story paths and section 3 Module map in the Doc step.
- **Problem.** `doc/user/guide/file-mapping.md` line 5 contains the typo `"a a markdown heading"` and omits top-level `#` File Node placement.
- **Fix.** Fix the typo and add checkbox claims for markdown heading nesting in the Doc step.
- **Problem.** `doc/reference/formats/code-shape.md` line 23 omits `MdOutline.spanTree` from the markdown module summary.
- **Fix.** Add `MdOutline.spanTree` in the Doc step.
