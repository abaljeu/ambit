Check: pass

# 147 — Set the nodes update_time default

Ticket: [147 — Set the nodes update_time default](../147-set-the-nodes-update-time-default.md)

Review: [147 — Set the nodes update_time default](147-review.md)

## 1. Schema batch

`Database.initSchema` joins five private strings and passes that one string to `executeWithDeadlockRetry`. The joined text equals the batch `initSchema` held before the split, and the statements stay in the same order.

- `legacyDropsEventsAndGraph` is 21 lines. It drops `snapshots` and `changes`, then creates `events` and `graph`.
- `nodesTableAndUpdateTime` is 24 lines. It creates `nodes` and sets the `update_time` default after `SET NOT NULL`.
- `nodesAddedColumns` is 18 lines. It adds `kind`, `document_state`, `persist_state`, `persisted_version`, and `changed_version`.
- `builtInNodeKinds` is 13 lines. It sets `kind` on the workspace row, the workspaces row, and the trash row.
- `nodeChildrenTable` is 13 lines. It creates `node_children` and the child index.
- `initSchema` is 9 lines.

## 2. Project status

The 2026-12-06 note and the issue list in [Core refinement](../../project.md) both say 147 — Set the nodes update_time default is `coded`. The ticket status is `coded`.

## 3. Suite

`scripts/agent-test.sh --full` sets `AMBIT_FULL_SUITE=1` and writes `/tmp/ambit-full-suite-20261206-124435.log`. That run is after `origin/staging` is merged into this branch. `bash scripts/check-test.sh` for that run prints `DONE`. The log ends `full suite finished`.

- `tests/Server.Tests` passed 804, failed 0, skipped 1, total 805, duration 3 m 27 s. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1948, failed 0, skipped 4, total 1952, duration 28 s. The skips are

  - ``listForPush without git still returns walk``
  - ``reuses existing owned path without duplicating``
  - ``planServerFilePresentOps transitions only matching absent files``
  - ``recover silently drops a stale Replace and freezes the parent's children empty``

## 4. Size

`python3 scripts/measure-fs-size.py` reports the six bindings in section 1. Each binding is within the 40 line limit.
