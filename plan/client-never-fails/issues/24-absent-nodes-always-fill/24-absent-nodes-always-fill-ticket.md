# 24 — Absent Nodes always fill
**Status**: 
One job: The outliner sees every visible Absent Node fill in, whichever way the view was reached, including through Find, zoom, and navigation. The residency audit of 2026-12-11, recorded in the Notes of [Client never fails on server data](plan/client-never-fails/project.md), traced this to the Want walk, which caps a request at 100 ids and keeps no memory of ids it asked for and did not receive.

Type: bug-fixing
Blockers: [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md)

## Incident

[ ] Incident B: in some views, depending on how the outliner got there, many Absent Nodes show and never fill.
[ ] Suspected cause, not yet confirmed: the Want walk returns the first 100 Absent ids in walk order on every Poll, so when the first 100 stay Absent, or the Server returns nothing for them, later Absent ids are never asked for.
[ ] This ticket needs a short scope pass before its build. The scope pass confirms or corrects the cause of incident B and writes its findings into Inputs here.

## Inputs

### Working

[x] `Want.compose` in `src/Shared/Want.fs` (lines 41–47) walks `IncludedDescendantIds.throughChildrenOfExpandedNodes`, then `IncludedDescendantIds.plusChildrenOfEach` three times, keeps ids whose Header is absent, and returns `List.truncate 100` of that list in walk order.
[x] `Want.composeWhenServerReady` in `src/Shared/Want.fs` (lines 50–58) adds Parsed Headers Loaded with no Children after the Absent ids. [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) removes it.
[x] `currentWant` in `src/Client/UpdateHelpers.fs` (lines 49–56) builds the Want for the Poll request and the Change request.
[x] `continueAutoWant` in `src/Client/Update.fs` (lines 45–57) starts another Poll when the response carried a Want answer and `currentWant model` is non-empty.
[x] The Browser keeps no record of the ids a Poll asked for, or of ids the Server answered with nothing.
[x] ``compose returns the first 100 Absent ids in walk order`` in `tests/Shared.Tests/WantTests.fs` checks the cap from [19 — Want third child rank and cap](plan/client-never-fails/issues/19-want-third-child-rank-and-cap/19-want-third-child-rank-and-cap-ticket.md).
[ ] To confirm in the scope pass: which views show Absent Nodes that the walk never lists, such as views reached through Find, zoom, or navigation.

### Reference

[x] [Size limit](plan/context/size-limit.md) caps a ticket at 8 source files and 4 tests.
[x] The 2026-11-05 Notes bullet in `plan/client-never-fails/project.md` sets the 100-id cap on the Want list.

## Do not load

[x] Closed: the fill-only install. [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) builds it.
[x] Closed: the 2026-10-29 decision that child-id lists have no width limit. The cap stays on the Want id list only.
[x] Closed: Server code, unless the scope pass shows the Server answers a Want differently from the rule.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Run the short scope pass. Confirm the cause of incident B and record it in Inputs.
3. [ ] Change the Want so each Poll asks for Absent ids the earlier Polls did not already ask for without an answer, while the 100-id cap holds, and so every visible Absent id is asked for within a bounded number of Polls.
4. [ ] Keep the rule simple: one walk, one record of asked-but-unanswered ids, and one choice of the next ids.
5. [ ] Add the tests named in Outputs.

## Outputs

[ ] `src/Shared/Want.fs` and the client state that records asked-but-unanswered ids.
[ ] Test — more than 100 visible Absent ids fill over successive Polls, and no visible Absent id is left unasked.
[ ] Test — ids the Server answered with nothing do not block the ids after them in the walk.
[ ] Test — a view reached through Find or zoom asks for its visible Absent ids.
[ ] `plan/client-never-fails/issues/24-absent-nodes-always-fill/24-absent-nodes-always-fill-ticket.md`

## Stop when

[ ] Rewrite `24-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the scope pass finds a cause other than the Want walk, and report it.
[ ] Stop when the fix needs a wire change past the Want id list.
[ ] Stop when the edit needs a source file outside Outputs.

## Check

[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names in Outputs. The builder runs targeted tests only.
[ ] All executed tests pass.
[ ] Rewrite `24-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
