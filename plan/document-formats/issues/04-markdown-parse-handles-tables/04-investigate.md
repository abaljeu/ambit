# 04 — Investigate markdown parse handles tables

Present: the second Parse of a pipe table that hangs on an empty carrier returns ops that apply rejects. The cold Parse of that same text applies.

## Cause

`mapPreviousLines` in `src/Shared/documents/MdDocument.fs` zips `parseOutlineLines` to every row from `serializeLines`.

`serializeLines` includes the empty carrier that `placeTableHeader` inserts. `isSubstantive` drops that carrier from `writeArtifact`. `parseOutlineLines` skips it. The header outline row receives the carrier id. Each later row receives the previous row's id.

`previousOutlineIds` returns that zip. `rebuildUnchanged` in `src/Shared/documents/MdReconcile.fs` uses it when `flattenText` of the export matches `flattenText` of the file. The flatten counts match, so that path calls `fromAligned` with the shifted ids.

`placeTableHeader` pushes the carrier id as the empty carrier and again as the header. The ops include a `Replace` whose child list contains that same id. Apply rejects the ops. The message is `invalid ownership semantics: expected exactly one owner occurrence`. The owners are that id and its parent. The header text sits on the carrier id.

`ImportDocument.planParseFile` returns `Ok` for this second call. Apply is the step that rejects the ops.

`classifyContent` marks each of these rows `Table`.

## Texts

The three-line table from 03 — Parse and write markdown lists, sentences, and tables fails the second apply:

```
| first | second | third |
|-----|------|-----|
|first | second | third |
```

The first `planParseFile` on an Unparsed File Node with no children returns `Ok`. Apply builds the empty carrier and three `md-table` rows. The second `planParseFile` returns eight ops. Apply rejects them. A repeat of that pair does the same.

A heading, a blank line, and that table fails the same way. The carrier sits under the heading.

These tables from abaljeu/life at `561fe6b^` and `e6b5326^` fail the same way. Cold read gives each row `md-table`.

- Totals table in `moving/furniture-options.md`. Cells hold `$`, `+`, `'`, and `½`.
- One housing row in `moving/housing-quebec.md`. The alignment row is `|---|---|--:|---|---|---|---|`. Cells hold a URL, `½`, and accents.
- Date rows in `moving/timeline.md`. Cells hold `~`, quotes, an en dash, and `+`.

A heading, the paragraph `Para.`, and the three-line table applies on the second call. `placeTableHeader` uses that paragraph as the parent. It inserts no carrier. The second plan returns no ops.

A heading and the line `plain line` applies on the second call.

After the three-line table is in the graph, `planParseFile` of two list lines applies.

## Fix

In `mapPreviousLines`, zip `parseOutlineLines` to the `serializeLines` rows that pass `isSubstantive`.

`placeTableHeader` stays. The id it receives is the one to change. `classifyContent` and `fileSpanLines` stay.

## Probe

`tests/Shared.Tests` called `ImportDocument.planParseFile`, then `ParseApplyHelpers.applyGraphOnly`, then `planParseFile` again, on an Unparsed `.md` File Node.
