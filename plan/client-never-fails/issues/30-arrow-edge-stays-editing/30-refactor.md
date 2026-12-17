# 30 — Arrow at the outline's edge stays in edit mode

Check: pass

Ticket: [30 — Arrow at the outline's edge stays in edit mode](30-arrow-edge-stays-editing-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

Review: [30 — Review](30-review.md)

## Stage

[x] Stage is doc in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. Input name

[x] The Inputs line names [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md).
[x] The rule is [Refer by name](.agents/rules/refer-by-name.md): a number carries its name.
[x] The ticket Reference section keeps that name on its link. The Inputs line uses the same name.
[x] Product code stays as the build left it.

## 2. One move shape

[x] `UpdateHelpers.chooseMoveEditRow` in `src/Client/UpdateHelpers.fs` picks `MoveEditChoice` before any read of `edit-input`.
[x] Arrow up past the first visible row is `MoveEditChoice.Edge` with `EditCaret.Utf16Index 0`.
[x] Arrow down past the last visible row is `MoveEditChoice.Edge` with `EditCaret.EndOfText`.
[x] `UpdateHelpers.caretAtOutlineEdge` keeps `mode` as `Editing`, keeps that text, sets that caret, and returns empty effects.
[x] An unfocused selection, or a focused instance outside the visible rows, is `MoveEditChoice.Unmoved`. `UpdateHelpers.moveEditImpl` returns `model, []`.
[x] A neighbouring visible row goes through `UpdateHelpers.commitThenMoveEdit`.
[x] The two facts share `editingEdgeRow` and `assertStaysEditingAt` in `tests/Server.Tests/BrowserResidencyClientTests.fs`.
[x] ``Arrow up on the first visible row moves the caret to the start`` calls `UpdateEdit.moveEditUpAtClientX`.
[x] ``Arrow down on the last visible row moves the caret to the end`` calls `UpdateEdit.moveEditDownAtClientX`.

## 3. Behavior held

[x] Arrow up on the first visible row stays in edit mode. The caret is `EditCaret.Utf16Index 0`. The text stays `parent`. `selectedNodes` stays as it is. Effects stay empty. `syncInfo.pending` stays empty.
[x] Arrow down on the last visible row stays in edit mode. The caret is `EditCaret.EndOfText`. The text, `selectedNodes`, effects, and `syncInfo.pending` stay as they are on the arrow-up fact.
[x] A neighbouring visible row still posts through `commitTextEdit` and opens that row in `Editing`.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
[x] The measure list is `chooseMoveEditRow` lines 514–529 (16 lines), `caretAtOutlineEdge` lines 530–534 (5 lines), `commitThenMoveEdit` lines 535–560 (26 lines), `currentId` 1 line, `originalText` 4 lines, `targetEntry` 1 line, `targetText` 1 line, and `caret` 6 lines.
[x] `moveEditImpl` is lines 561–569 (9 lines). `src/Client/UpdateHelpers.fs` is 569 lines.
[x] Each of those bindings is within 40 lines. Each added source line is within 100 characters.
[x] The Inputs line names 11 — Type while others change. The scan exits 0 on that line.

## 5. Tests

[x] `scripts/agent-test.sh --filter` for the three facts in `tests/Server.Tests` passed 3, failed 0.
[x] The filter covers ``Arrow up on the first visible row moves the caret to the start``.
[x] The filter covers ``Arrow down on the last visible row moves the caret to the end``.
[x] The filter covers ``commitTextEdit posts text and stays Editing``.
[x] The full suite stayed unrun.

## 6. Overview

[x] [Projects overview](../../../index.md) keeps [01 — Accept Notices](../01-accept-notices/01-accept-notices-ticket.md) as the next ticket. That row stays at the top. Blockers: none, so Can start? is yes.
