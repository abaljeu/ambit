# 04 — Markdown parse handles tables build

Ticket: [04 — Markdown parse handles tables](04-markdown-parse-handles-tables-ticket.md)

## Edit

`mapPreviousLines` in [MdDocument](src/Shared/documents/MdDocument.fs) zips `parseOutlineLines` to the `serializeLines` rows that pass `isSubstantive`.

`classifyContent`, `placeTableHeader`, `fileSpanLines`, and the `rebuildFromAligned` length check stay.

## Test

``second planParseFile of a carrier table applies`` in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) calls `planParseFile`, then `applyGraphOnly`, then `planParseFile` again on the three-line table from 03 — Parse and write markdown lists, sentences, and tables.

The header node keeps `| first | second | third |`. The carrier node stays empty.

## Check

Check: pass

`scripts/agent-test.sh` with no arguments passed 68, failed 0. The run selected `ImportDocumentTests` and `MdDocumentTests`.

`scripts/agent-test.sh --filter` passed 3, failed 0.

- ``second planParseFile of a carrier table applies``
- ``three-line table hangs under an empty carrier``
- ``paste table line uses markdown path``

The first run of ``second planParseFile of a carrier table applies`` failed. Apply reported `invalid ownership semantics: expected exactly one owner occurrence`. The header text was on the carrier id.
