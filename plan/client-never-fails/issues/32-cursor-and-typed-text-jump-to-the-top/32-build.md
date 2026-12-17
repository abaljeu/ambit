# 32 — Cursor and typed text jump to the top on a Server response

Check: pass

Server sync keeps the cursor on the focused instance when siblings shift. A server response that removes the edited node ends `Editing` and selects the remaining row. `ViewModelSelection.refreshSelection` and `UpdateHelpers.withSiteMap` still clamp the focus index, so a local move-down keeps the destination index.

`EditingCaretPreserve.sameFocus` compares the focused instance and node. A newly mounted edit box places the stored caret after `focusPreventScroll`.

## Tests

The four tests the ticket names are in `tests/Shared.Tests/ViewModelTests.fs`.

`scripts/agent-test.sh --filter` for those four names passed.

- Passed: 4
- Failed: 0

`scripts/agent-test.sh` with no arguments passed `ViewModelRowStateTests` and `ViewModelTests`.

- Passed: 228
- Failed: 0

## Ask

Review is the next step.

[Projects overview](plan/index.md) keeps [01 — Accept Notices](plan/client-never-fails/issues/01-accept-notices/01-accept-notices-ticket.md) as the next ticket. That row is at the top.

## Found elsewhere

**Problem.** `src/Client/UpdateActorLive.fs` `applyCommandEvents` applies a server tail, then calls `withSiteMap`. A sibling shift on that path still clamps the focus index.

**Fix.** Call `withSiteMapAfterServerSync` from `applyCommandEvents`. That file is outside this ticket's server-sync list.
