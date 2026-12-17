# 30 — Arrow at the outline's edge stays in edit mode

Check: pass

`UpdateHelpers.chooseMoveEditRow` in `src/Client/UpdateHelpers.fs` picks the destination before any read of `edit-input`.

Arrow up past the first visible row keeps `mode` as `Editing`, keeps the same text, sets the caret to `EditCaret.Utf16Index 0`, leaves `selectedNodes` unchanged, and returns no effects.

Arrow down past the last visible row does the same with the caret `EditCaret.EndOfText`.

No focused instance, or a focused instance outside the visible rows, returns `model, []`.

A neighbouring visible row still posts through `commitTextEdit` and opens that row in `Editing`.

The build added two tests. The ticket names them:

- ``Arrow up on the first visible row moves the caret to the start``
- ``Arrow down on the last visible row moves the caret to the end``

Each fact failed before the change because `moveEditImpl` read `edit-input`. Each fact passes after the change.

`scripts/agent-test.sh` with no arguments passed: 14 tests in `tests/Server.Tests` for `BrowserResidencyClientTests`.

`scripts/agent-test.sh --filter` in `tests/Server.Tests` passed:

- ``Arrow up on the first visible row moves the caret to the start``: 1 test
- ``Arrow down on the last visible row moves the caret to the end``: 1 test
- ``commitTextEdit posts text and stays Editing``: 1 test

Status is `review`. Stage is `review`.

[Projects overview](plan/index.md) still names [02 — Survive a server crash](plan/client-never-fails/issues/02-survive-server-crash/02-survive-server-crash-ticket.md) as the next ticket. That row stays at the top.

## Found elsewhere

**Problem.** `plan/index.md` line 5 sets Can start? to yes for that next ticket. The ticket Blockers line names [01 — Accept Notices](plan/client-never-fails/issues/01-accept-notices/01-accept-notices-ticket.md), and that ticket's Status is `coded`.

**Fix.** Set Next ticket to the first ticket in the slices list that is not `done` and not `cancelled`, and set Can start? from that ticket's Blockers line.
