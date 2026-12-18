# Document formats

Stage: build
Summary: Remaining document formats (including XML read/write) after the workspace file model baseline.
Updated: 2026-12-18
Started: 2026-09-29
Actual: 4h10m

## Notes

- 2026-12-18 — [05 — A top-level heading takes no children](plan/document-formats/issues/05-top-level-heading-takes-no-children/05-top-level-heading-takes-no-children-ticket.md) Status `build`. Review Miss names the test-side copy of Document format parse, and write-read of a later `#` heading that parents the following line under that heading. Read, paste, import, Document format parse, and Md reconcile parse keep `# One. Two.` as one Node. Full suite passed. Stage stays `build`.
- 2026-12-18 — [05 — A top-level heading takes no children](plan/document-formats/issues/05-top-level-heading-takes-no-children/05-top-level-heading-takes-no-children-ticket.md) Status `build`. Review Miss names heading sentence split on Document format parse and Md reconcile parse. Cold read, paste, import, and Md reconcile read keep `# One. Two.` as one Node. Full suite passed. Stage stays `build`.
- 2026-12-18 — [05 — A top-level heading takes no children](plan/document-formats/issues/05-top-level-heading-takes-no-children/05-top-level-heading-takes-no-children-ticket.md) Status `refactor`. Review Miss is empty. Five Shared tests now find body, list, and `##` nodes as File children beside `#`. Full suite passed. Stage stays `build`.
- 2026-12-18 — [05 — A top-level heading takes no children](plan/document-formats/issues/05-top-level-heading-takes-no-children/05-top-level-heading-takes-no-children-ticket.md) Status `build`. Review Miss names five failing tests and sentence tails under `#`. Parse places lines after `#` beside that heading. `##` through `######` sit at depth `#` count − 1. Stage stays `build`.
- 2026-12-12 — 04 — Markdown parse handles tables Status `try`. [04 — Doc](plan/document-formats/issues/04-markdown-parse-handles-tables/04-doc.md) records the module map and the table header id on a re-parse. Stage stays `build`.
- 2026-12-12 — 04 — Markdown parse handles tables Status `doc`. `MdDocument.fs` is split into `MdOutline.fs` (245 lines), `MdWrite.fs` (388 lines), and `MdRead.fs` (355 lines). Stage stays `build`.
- 2026-12-12 — 04 — Markdown parse handles tables Status `refactor`. Review Miss is empty. `MdDocument.fs` is 936 lines. The refactor round splits that file. Stage stays `build`.
- 2026-12-12 — 04 — Markdown parse handles tables Status `review`. `mapPreviousLines` zips outline lines to the `serializeLines` rows that pass `isSubstantive`. The second Parse of a carrier table applies. Stage stays `build`.
- 2026-12-12 — 04 — Markdown parse handles tables Status `build`. The second Parse of a pipe table that hangs on an empty carrier returns ops that apply rejects. `mapPreviousLines` zips the outline to `serializeLines`, and that list includes the empty carrier. Cause: [04 — Investigate markdown parse handles tables](plan/document-formats/issues/04-markdown-parse-handles-tables/04-investigate.md). Stage stays `build`.
- 2026-12-12 — [04 — Markdown parse handles tables](plan/document-formats/issues/04-markdown-parse-handles-tables/04-markdown-parse-handles-tables-ticket.md) Status `investigate`. Alan: Load of an Unparsed markdown File Node held table elements, and Load completed after the tables were replaced. Silence of that failure is [19 — Load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-load-parse-failure-is-not-silent-ticket.md). The pipe-table reader from 03 — Parse and write markdown lists, sentences, and tables returns `Ok` on the traced table shapes. Stage stays `build`.
- 2026-09-30 — Alan locked the Paste markdown line test on [Document formats](plan/document-formats/map.md). External paste uses that test. Stage stays `build`.
- 2026-09-29 — [03 — Parse and write markdown lists, sentences, and tables](plan/document-formats/issues/03-parse-and-write-markdown-lists-sentences-and-tables.md) Status `done`. Alan accepted; squash-landed onto staging. The rest of this chart stays open. Stage stays `build`.
- 2026-09-29 — Cold read, warm write, and Persist bytes for that ticket are [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md). Persist file-format processing in that design keeps `DocumentWarm.writeArtifact` as the caller and names the write amendments in `MdWrite` and `MdRead`. That file is not a project-wide architecture.
