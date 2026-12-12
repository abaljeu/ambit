# 04 — Markdown parse handles tables

Check: pass

Ticket: [04 — Markdown parse handles tables](04-markdown-parse-handles-tables-ticket.md)

Review: [04 — Markdown parse handles tables](04-review.md)

## 1. File split

[x] [F# source](.agents/rules/fsharp-source.md) limits a file to 800 lines. A file past that limit splits into three pieces, each under 400 lines. This split keeps the same behavior.
[x] [Md outline](src/Shared/documents/MdOutline.fs) is 245 lines. It classifies file lines, splits sentences, and builds the previous-text entities.
[x] [Md write](src/Shared/documents/MdWrite.fs) is 388 lines. It serializes the Graph and writes cold and warm bytes.
[x] [Md read](src/Shared/documents/MdRead.fs) is 355 lines. It folds the outline into Nodes. `writeArtifact` and `writeArtifactWarm` pass `complementForWrite` into `MdWrite.write` and `MdWrite.writeWarm`.
[x] `MdDocument.fs` is removed.
[x] [Gambol shared documents](src/Shared/documents/Gambol.Shared.Documents.fsproj) compiles `MdOutline.fs`, then `MdWrite.fs`, then `MdRead.fs`.

## 2. Callers

[x] [Document format](src/Shared/documents/DocumentFormat.fs) calls `MdOutline.flattenText`, `MdOutline.splitLineSentences`, `MdRead.read`, and `MdRead.writeArtifact`.
[x] [Document cold parse](src/Shared/documents/DocumentColdParse.fs) calls `MdOutline.parseAtxHeading` and `MdOutline.parseMarker`.
[x] [Md reconcile](src/Shared/documents/MdReconcile.fs) calls `MdOutline`, `MdRead`, and `MdWrite`.
[x] [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) call `MdRead.read`, `MdWrite.write`, and `MdWrite.writeWarm`.
[x] [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) call `MdRead.read`.
[x] The warm-write error text stays `warm artifact write requires MdDocument.writeWarm`.

## 3. Warm write

[x] `writeWarmImpl` in `MdWrite` is under 40 lines.
[x] `WarmLines` holds the serialized lines, the substantive lines, the id index, and the previous entities.
[x] `mapPreviousLines` zips `MdOutline.parseOutlineLines` to the `serializeLines` rows that pass `isSubstantive`.

## 4. Overview

[x] [Projects overview](../../index.md) lists [Document formats](../../project.md) first.
[x] The next ticket stays [01 — Which formats are in the first destination besides XML](../01-which-formats-besides-xml.md).
[x] Status is `doc`.

## 5. Tests

[x] `scripts/agent-test.sh --filter` for `MdDocumentTests`, `ImportDocumentTests`, and `DocumentColdParseTests` passed 86, failed 0.
[x] [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) contributed 49.
[x] [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) contributed 19.
[x] [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs) contributed 18.

## 6. Scan

[x] `python3 scripts/standards-scan.py --diff HEAD` exited 0.
[x] Every measured binding is 40 lines or under.
