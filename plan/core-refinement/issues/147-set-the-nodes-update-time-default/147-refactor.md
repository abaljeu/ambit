Check: pass

# 147 — Set the nodes update_time default

Ticket: [147 — Set the nodes update_time default](../147-set-the-nodes-update-time-default.md)

Review: [147 — Set the nodes update_time default](147-review.md)

## 1. Schema batch

`Database.initSchema` passes one schema string to `executeWithDeadlockRetry`. That string is the embedded file `schema.sql`. The statements stay in this order.

- The first part drops `snapshots` and `changes`, then creates `events` and `graph`.
- The next part creates `nodes` and sets the `update_time` default after `SET NOT NULL`.
- The next part adds `kind`, `document_state`, `persist_state`, `persisted_version`, and `changed_version`.
- The next part sets `kind` on the workspace row, the workspaces row, and the trash row.
- The last part creates `node_children` and the child index.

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

`loadSql`, `ensureSqlLoaded`, `initSchema`, and `DatabaseSetup.resolveDbConnection` are within the 40 line limit.

## 5. SQL text files

Multi-line SQL from `Database` is embedded from `src/Server/Sql`. `Gambol.Server.fsproj` marks those files as embedded resources. `dotnet run`, the test host, and the published build read them from the `Gambol.Server` assembly.

- `schema.sql` is the schema batch in section 1.
- Each other multi-line statement has its own file.
- One-line SQL stays in `Database.fs`.
- `Database.ensureSqlLoaded` runs in `DatabaseSetup.resolveDbConnection` before the connection try. A missing file throws, and that throw is outside the connection-failure handler.

The check saved each SQL string from `Database` before this step. After the step, it loaded each string from the assembly. Each loaded string matched the saved string. That includes `schema.sql`.

`scripts/agent-test.sh --full` sets `AMBIT_FULL_SUITE=1` and writes `/tmp/ambit-full-suite-20261206-130701.log`. That run is after `origin/staging` is merged into this branch. `bash scripts/check-test.sh` for that run prints `DONE`. The log ends `full suite finished`.

- `tests/Server.Tests` passed 804, failed 0, skipped 1, total 805, duration 3 m 33 s. The skip is the same name as in section 3.
- `tests/Shared.Tests` passed 1948, failed 0, skipped 4, total 1952, duration 29 s. The skips are the same four names as in section 3.
