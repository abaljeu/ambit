# 28 — Undo succeeds inside an unparsed document

Check: pass

Ticket: [28 — Undo succeeds inside an unparsed document](28-undo-succeeds-in-unparsed-document-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

Review: [28 — Review](28-review.md)

## Stage

[x] Stage is refactor in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. Reference name

[x] Alan approved the refactor on 2026-12-12.
[x] The Reference item names [Ticket 27 — Name the unparsed owning Directory Node when a delete is refused (PR #720 — Name the unparsed owning Directory Node when a delete is refused)](https://github.com/abaljeu/ambit/pull/720).
[x] That pull request merged on 2026-12-12. The sentence states that [27 — Investigate](../27-delete-in-unparsed-directory-message/27-investigate.md) is in that ticket.

## 2. One command-name gate

[x] `Op.guardsUnparsedForEvent` in `src/Shared/History.fs` (lines 415–418) calls `Op.guardsUnparsedForBody` with `Op.guardsUnparsedDocument` of the event command name.
[x] `Ev.apply` calls `Op.guardsUnparsedForEvent`.
[x] `BootCache.applyLoggedEvent` calls `Op.guardsUnparsedForEvent`.
[x] `SyncLogic.foldProjectedEvents` calls `Op.guardsUnparsedForEvent`.
[x] `ChangeAmendment.applyPosted` calls `Op.guardsUnparsedForBody` with `not graphOnly`. A graph-only post stays open. A posted Parse command on that path keeps the gate it had.

## 3. Behavior held

[x] `Op.undo` calls `undoAllowed` for every document state.
[x] An Undo body and a Redo body pass `guardUnparsed` false.
[x] `Op.isBlockedByInaccessibleDocument` gates ordinary edits.
[x] `ResidentProjection.undoAllPending` keeps the prior Graph when an inverse is Invalid.
[x] `SyncLogic.undoPendingGraph` keeps the prior Graph when an inverse is Invalid.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 1.
[x] The scan prints `src/Shared/History.fs::internal` at lines 393–394 (2 lines).
[x] That binding is `marksOwningPersist`. The scanner reads `let internal` as the name `internal`.
[x] `Op.guardsUnparsedForEvent` is lines 415–418 (4 lines).
[x] `src/Shared/History.fs` is 668 lines.
[x] The Reference line names Ticket 27 — Name the unparsed owning Directory Node when a delete is refused, and the scan prints no bare id for 720.
[x] The scan exits 1 on `28-review.md` line 20. That line cites three arch-section numbers.
[x] The scan exits 1 on `28-undo-succeeds-in-unparsed-document-ticket.md` line 40 at `#715`. [28 — Review](28-review.md) records that link text as 715 — Confirmed-graph baseline.

## 5. Tests

[x] `scripts/agent-test.sh --filter` for the History tests this ticket touches passed 6, failed 0.
[x] The filter covers these tests:
    - ``undo of SetText inside an Unparsed File restores the text``
    - ``applyLocalUndo inside an Unparsed File restores the text``
    - ``Op.undo of each Op kind on a Current graph leaves parse state``
    - `edit or rename of unparsed file`
    - `edit of no-server-file document is rejected`
[x] The full suite stayed unrun.

## 6. Overview

[x] [Projects overview](../../../index.md) stays on [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).
