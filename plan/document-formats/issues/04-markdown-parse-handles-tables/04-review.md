# 04 — Markdown parse handles tables

Ticket: [[04-markdown-parse-handles-tables-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [19 and 04: Parse failure on Load is not silent; Markdown parse handles tables](https://github.com/abaljeu/ambit/pull/722) against `origin/staging`.

`mapPreviousLines` in [Md write](src/Shared/documents/MdWrite.fs) zips `MdOutline.parseOutlineLines` to the `serializeLines` rows that pass `isSubstantive`. The second `ImportDocument.planParseFile` of the three-line carrier table applies. The header node keeps `| first | second | third |`. The empty carrier stays empty.

The former MdDocument functions sit in three files. Behavior stays the same. `MdWrite.write` still returns `warm artifact write requires MdDocument.writeWarm` when `previousText` is `Some`.

- [Md outline](src/Shared/documents/MdOutline.fs) classifies file lines, splits sentences, and builds previous-text entities. 245 lines. `parseOutlineLines` and `buildPrevEntities` are `internal`.
- [Md write](src/Shared/documents/MdWrite.fs) serializes the Graph and writes cold and warm bytes. 388 lines. `writeWarmImpl` keeps the previous warm plan.
- [Md read](src/Shared/documents/MdRead.fs) folds the outline into Nodes. 355 lines. `writeArtifact` and `writeArtifactWarm` pass `complementForWrite` into `MdWrite.write` and `MdWrite.writeWarm`.

## 1. Standards

- No findings.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
- [Md outline](src/Shared/documents/MdOutline.fs) is 245 lines.
- [Md write](src/Shared/documents/MdWrite.fs) is 388 lines.
- [Md read](src/Shared/documents/MdRead.fs) is 355 lines.
- [F# source](.agents/rules/fsharp-source.md) sets a split piece under 400 lines and a function at 40 lines or under.
- Each binding the scan measured is 40 lines or under. `writeWarmImpl` in [Md write](src/Shared/documents/MdWrite.fs) is lines 339–363.

## 2. Spec

- **Unnamed** — [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) section 3 Module map names `MdDocument` in `src/Shared/documents/MdDocument.fs`. `flattenText` lives on `MdOutline` in [Md outline](src/Shared/documents/MdOutline.fs).
- **Unnamed** — `write` and `writeWarm` live on `MdWrite` in [Md write](src/Shared/documents/MdWrite.fs). Section 3 names `MdDocument.write` and `MdDocument.writeWarm`.
- **Unnamed** — `read` and `writeArtifact` live on `MdRead` in [Md read](src/Shared/documents/MdRead.fs). Section 3 names `MdDocument.read` and `MdDocument.writeArtifact`.
- **Unnamed** — `MdLineKind` in [Md outline](src/Shared/documents/MdOutline.fs) is the line kind. `classifyContent` in that file and `kindOfNode` in [Md write](src/Shared/documents/MdWrite.fs) use it. Section 3 names a private line kind inside `MdDocument`.

## 3. Arch

- No findings.
- Cold read runs `MdOutline.flattenText` and `MdRead.read`.
- Warm write runs `MdWrite.writeWarm` and `writeWarmImpl`.
- [Md reconcile](src/Shared/documents/MdReconcile.fs) `handler` calls `MdRead.writeArtifact` when previous text is absent and `MdRead.writeArtifactWarm` when previous text is present.
- [Document format](src/Shared/documents/DocumentFormat.fs) cold parse calls `MdRead.read`. Cold artifact write calls `MdRead.writeArtifact`.

## 4. Tests

- No findings.
- ``second planParseFile of a carrier table applies`` in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) calls `ImportDocument.planParseFile`, then `applyGraphOnly`, then `planParseFile` again. It reads carrier text `""` and header text `| first | second | third |`. After the second apply it reads the same carrier id, the same header id, and those same texts.
- ``three-line table hangs under an empty carrier`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) calls `MdRead.read` through `readDoc`. It checks the empty carrier and the `md-table` rows.
- ``paste table line uses markdown path`` in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs) calls `DocumentColdParse.planPasteOps` through `pasteNested`. It checks class `md-table` and text `| a |`.
- `requireOk` lives in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) and in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs).
- `readDoc` and `graphWithDocument` live in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs).
- `applyGraphOnly` lives in [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs). It calls `ChangeAmendment.applyForGraphOnly` in [Change amendment](src/Shared/ChangeAmendment.fs).
- `pasteNested`, `hasClass`, and `newTexts` live in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs).
- `Graph.create` and `Graph.addDetachedNode` live in [Graph build](src/Shared/GraphBuild.fs).
- `Graph.children` lives in [Graph ops](src/Shared/GraphOps.fs).
- `Node.Create` and `NodeId.New` live in [Model](src/Shared/Model.fs).
- `Filename.create` lives in [Filename](src/Shared/Filename.fs).
- `ImportDocument.planParseFile` lives in [Import document](src/Shared/dotnet/ImportDocument.fs).
- The suite build wrote
  - `Gambol.Shared.Documents.dll`
  - `Gambol.Client.dll`
  - `Gambol.Server.dll`
  - `Gambol.Shared.dll`
  - `Gambol.Shared.DotNet.dll`
  - `Gambol.CloudAgents.dll`
- `scripts/check-test.sh 12826` printed `DONE` and `/tmp/ambit-full-suite-20261212-170406.log`. The log ends `full suite finished`.
- `tests/Server.Tests` passed 835, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1956, skipped 4, failed 0. The skips are
  - ``recover silently drops a stale Replace and freezes the parent's children empty``
  - ``reuses existing owned path without duplicating``
  - ``planServerFilePresentOps transitions only matching absent files``
  - ``listForPush without git still returns walk``

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** [19 — Investigate load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-investigate.md) records that the second parse of the three-line pipe table posts `Notice.ParseFailed` with `invalid ownership semantics: expected exactly one owner occurrence`.
- **Fix.** That reject is the bug this build fixes. The second parse of that table applies. The silence work already names a `.png` plan error of `cannot parse binary file` as its probe, and it already says 04 — Markdown parse handles tables owns the ownership reject.
- Accepted. ``second planParseFile of a carrier table applies`` applies that second parse. This review keeps the [19 — Load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-load-parse-failure-is-not-silent-ticket.md) files as they stand.
