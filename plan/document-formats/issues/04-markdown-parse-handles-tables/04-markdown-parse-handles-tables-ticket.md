# 04 — Markdown parse handles tables
**Status**: investigate
One job: A user Loads an Unparsed markdown File Node that contains a table, and Parse builds the table Nodes.

Alan reported this on 2026-12-12. The File Node was Unparsed and held table elements. Load completed after those tables were replaced.

03 — Parse and write markdown lists, sentences, and tables is Status done. It defines the pipe table and implements that read in `MdDocument.read`. This ticket is Load of an Unparsed markdown File Node that contains that table. The 03 tests call `MdDocument.read` and leave the Load plan uncalled.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[ ] **Field report** — On 2026-12-12 Alan Loaded an Unparsed markdown File Node that held table elements. Load completed after the tables were replaced.
[ ] **Table line** — `classifyContent` in `src/Shared/documents/MdDocument.fs` sets kind `Table` when `TrimEnd` of the line starts with `|`. A header line has depth active heading + 2 and `tableHeader` true. A later pipe line in the same table has depth header + 1.
[ ] **Carrier** — `placeTableHeader` in `src/Shared/documents/MdDocument.fs` inserts an empty carrier at depth active heading + 1 when the open stack has no node at that depth. `pushNode` reads `stack'.Head`. `placeTableHeader` reads `opened.Head`. The fold stack starts at `(-1, documentRootId)`.
[ ] **Cold read** — `read` in `src/Shared/documents/MdDocument.fs` calls `parseCold`, then `foldOutline`.
[ ] **Load plan** — `planParseFile` in `src/Shared/dotnet/ImportDocument.fs` calls `DocumentParseOps.planApplyArtifact` for an Unparsed File Node.
[ ] **Cold plan** — `planApplyCold` in `src/Shared/documents/DocumentColdParse.fs` calls `DocumentFormat.readArtifactCold`. The Md `readCold` hook is `MdDocument.read`.
[ ] **Warm plan** — `planApplyArtifact` in `src/Shared/dotnet/DocumentParseOps.fs` calls `DocumentWarm.readArtifact` when previous text is `Some`. `previousArtifactText` in `ImportDocument.fs` uses that path for Unparsed when the graph export length is greater than 0.
[ ] **Warm read** — `readWarm` in `src/Shared/documents/MdReconcile.fs` calls `MdDocument.rebuildFromAligned`.
[ ] **Warm length reject** — `rebuildFromAligned` in `src/Shared/documents/MdDocument.fs` returns `Error "aligned row count does not match edited outline"` when the aligned row count differs from `parseOutlineLines`.
[ ] **Span index** — `fileSpanLines` in `src/Shared/documents/MdReconcile.fs` reads `substantive.[i]` for each flatten row.
[ ] **Traced Ok** — `ImportDocument.planParseFile` returns `Ok` for the pipe-table examples in 03 and for these files:
  - `README.md`
  - `plan/document-formats/workspace-format-md.md`
  - `plan/index.md`
  - `GLOSSARY.md`
[ ] **Traced read** — `MdDocument.read` returns `Ok` for the same texts. `DocumentWarm.readArtifact` with previous text `prior line` returns `Ok` for the same texts.
[ ] **Existing table test** — ``three-line table hangs under an empty carrier`` in `tests/Shared.Tests/MdDocumentTests.fs` checks the three-line pipe table from 03.
[ ] **Existing paste test** — ``paste table line uses markdown path`` in `tests/Shared.Tests/DocumentColdParseTests.fs` checks one pipe line plans `md-table`.

### Reference

[ ] [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) Status done. Pipe-table read and write.
[ ] [Workspace .md text format](plan/document-formats/workspace-format-md.md) section Tables.
[ ] [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). A carrier row on the warm align list fails the length check. The carrier stays out of flatten rows.
[ ] `plan/context/bug-fix-sequence.md`
[ ] `GLOSSARY.md` terms Load, Parse, Unparsed, File Node, user

## Do not load

[ ] Closed: silence of a parse Error. Home is [19 — Load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-load-parse-failure-is-not-silent-ticket.md). `parseFile` in `src/Server/ParseThread.fs` stays unchanged.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Name the table text that makes `planParseFile` return `Error` or throw. The traced texts in Inputs return `Ok`. An edit applies to that named text, in `classifyContent`, `placeTableHeader`, `fileSpanLines`, or `rebuildFromAligned`.

## Outputs

[ ] Source outputs wait on the table text named in Process step 2.
[ ] ``three-line table hangs under an empty carrier`` stays green.
[ ] ``paste table line uses markdown path`` stays green.

## Stop when

[ ] Rewrite `04-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The fix edits a file named in Do not load.
[ ] The fix contradicts the table rules in 03 — Parse and write markdown lists, sentences, and tables.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``three-line table hangs under an empty carrier``
  - `tests/Shared.Tests`: ``paste table line uses markdown path``
[ ] All executed tests pass.
[ ] Rewrite `04-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
