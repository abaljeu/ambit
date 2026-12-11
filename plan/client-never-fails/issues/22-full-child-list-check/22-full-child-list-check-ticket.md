# 22 — Full child-list check in GraphMutate.replace
**Status**: 
One job: The Browser applies a Replace only when the Replace's old child list matches the parent's whole current child list, so a stale or partial Replace cannot rewrite a child list it does not describe. The reconcile audit of 2026-12-11, recorded in the Notes of [Client never fails on server data](plan/client-never-fails/project.md), found that `GraphMutate.replace` checks only the span it replaces.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[x] `GraphMutate.replace` in `src/Shared/GraphMutate.fs` starts at line 257 and takes `changedVersion`, `parentId`, `index`, `oldChildren`, and `newChildren`.
[x] It reads the parent's current children with `GraphChildren.get graph parentId`, and refuses when `index + oldCount > childCount`.
[x] It compares only the span `children |> List.skip index |> List.take oldCount` with `oldChildren`, and returns `Error "old span does not match"` when they differ.
[x] It sets `isFullListWireReplace = index = 0 && oldCount = childCount`, which is used only to decide which new children count as introduced.
[x] The children before `index` and after `index + oldCount` take no part in the check, so a Replace whose span matches but whose surrounding list differs from the list the sender saw still applies.
[ ] To confirm in a scope pass: which callers send a span Replace with `index` other than 0 or `oldCount` other than the full list, and whether each such Replace carries the whole old list. The scope pass writes that finding here.

### Reference

[x] [Size limit](plan/context/size-limit.md) caps a ticket at 8 source files and 4 tests.

## Do not load

[x] Closed: Want installs. [21 — Fill-only Want installs](plan/client-never-fails/issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) changes them.
[x] Closed: the reconcile paths. [23 — Confirmed-graph baseline](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) changes them.
[x] Closed: the wire format of `Op.Replace`. This ticket changes the check, not the op.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Run a short scope pass first. It confirms how a span Replace states the whole old list, and lists the callers and tests that send span Replaces.
3. [ ] Change `GraphMutate.replace` so the check compares the parent's whole current child list with the whole list the Replace describes, and returns `Error "old span does not match"` when any position differs.
4. [ ] Keep the placement checks, the append fast path, and the persist mark as they are.
5. [ ] Add the tests named in Outputs.

## Outputs

[ ] `src/Shared/GraphMutate.fs` — `replace` checks the whole child list.
[ ] Test — a Replace whose span matches but whose other children differ from the described list is refused, and the parent child list stays as it was.
[ ] Test — a Replace whose whole described list matches the parent's current list still applies.
[ ] `plan/client-never-fails/issues/22-full-child-list-check/22-full-child-list-check-ticket.md`

## Stop when

[ ] Rewrite `22-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the full-list check needs a wire change to `Op.Replace`.
[ ] Stop when the full-list check refuses a span Replace that the Server sends today.
[ ] Stop when the edit needs a source file outside Outputs.

## Check

[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names in Outputs. The builder runs targeted tests only.
[ ] All executed tests pass.
[ ] Rewrite `22-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
