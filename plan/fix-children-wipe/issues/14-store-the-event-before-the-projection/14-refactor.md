# 14 — Store the event before the projection

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [14 — Store the event before the projection](14-review.md)

Check: pass

## 1. Change

[x] `DbAgent.finishAppliedPostChange` takes `PendingProjection`.
[x] `DbAgent.appliedPost` takes `PendingProjection`.
[x] `DbAgent.processPostEvents` builds that record. `fresh` comes from `freshConfirmations`.
[x] `DbAgent.runProjection` runs `persistGraphProjection` inside `CoreMailboxEvents.runBounded`.
[x] `DbAgent.publishStoredChange` calls `DbAgent.runProjection`.
[x] `DbAgent.writePendingProjection` calls `DbAgent.runProjection`.
[x] `appendRootChild` in `tests/Server.Tests/PersistApplyTests.fs` builds the second root child.
[x] `DbAgent.persistGraphProjection` keeps the `Map.toList` emptiness test. The review keeps that line for a later ticket.

## 2. Hard finding

[x] The review Hard section is empty.

## 3. Suite

[x] `bash scripts/check-test.sh 3495` printed `DONE` and `/tmp/ambit-full-suite-20261208-024329.log`.
[x] Server passed 814, failed 0, skipped 1, total 815.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1952, failed 0, skipped 4, total 1956.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``

[x] The four tests in Outputs passed 4, failed 0, skipped 0.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 1.
[x] The scan printed `tests/Server.Tests/PersistApplyTests.fs:664 LONG (114)`.
[x] The F# source rule leaves the line limit off tests.
[x] The measure block lists each new binding at 40 lines or under.
[x] `DbAgent.runProjection` is 9 lines.
[x] `DbAgent.publishStoredChange` is 27 lines.
[x] `DbAgent.appliedPost` is 12 lines.
[x] `DbAgent.processPostEvents` is 24 lines.
