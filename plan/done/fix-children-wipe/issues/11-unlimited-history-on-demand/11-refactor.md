# 11 — Unlimited history on demand

Ticket: [11 — Unlimited history on demand](../11-unlimited-history-on-demand.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [11 — Unlimited history on demand](11-review.md)

Check: pass

## 1. Change

[x] `EventLog.coversCursor` in `src/Shared/EventLog.fs` is the one check for a cursor at or after the oldest kept id minus one.
[x] An empty log answers a cursor at or after `nextId` minus one.
[x] `CoreMailboxLoop.replyEventsSince` calls `EventLog.coversCursor`.
[x] `DbAgentHistory.eventsSince` calls `EventLog.coversCursor`.

## 2. Hard finding

[x] The review Hard section is empty.

## 3. Suite

[x] `bash scripts/check-test.sh 4449` printed `DONE` and `/tmp/ambit-full-suite-20261201-174919.log`.
[x] Server passed 799, failed 0, skipped 1, total 800.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1948, failed 0, skipped 4, total 1952.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] The measure block lists each new binding at 40 lines or under.
[x] `EventLog.coversCursor` is 7 lines.
