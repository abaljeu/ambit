# 147 — Set the nodes update_time default

Ticket: [[../147-set-the-nodes-update-time-default.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Code under review is `a8d47c01`. `origin/staging` at `f62d1382` is the merge base.

## 1. Standards

- `python` is absent. `python scripts/standards-scan.py --diff origin/staging` reports `python: command not found`.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan prints no row.
- **Hard.** `.agents/rules/fsharp-source.md` says 40 lines or less per function. `Database.initSchema` in `src/Server/Database.fs` is lines 47–131, 85 lines. On `origin/staging` that binding is lines 47–127, 81 lines. This diff adds `ALTER TABLE nodes ALTER COLUMN update_time SET DEFAULT '0001-01-01T00:00:00Z'` inside that binding.
- The diff matches `.agents/rules/core-api.md`.
- The diff matches `.agents/rules/refer-by-name.md`.
- The diff matches `.agents/rules/writing-markdown.md`.
- The diff matches `.agents/rules/main-agent-behavior.md`.
- The diff matches `.agents/rules/all-agents.md`.
- The diff shows no smell from [[plan/context/SMELLS.md]].

## 2. Spec

- The spec covers document-state events. The ticket is the spec for this default.
- The One job holds. `CREATE TABLE IF NOT EXISTS nodes` keeps `update_time TIMESTAMPTZ NOT NULL DEFAULT '0001-01-01T00:00:00Z'`. After `ALTER COLUMN update_time SET NOT NULL`, `Database.initSchema` runs `ALTER TABLE nodes ALTER COLUMN update_time SET DEFAULT '0001-01-01T00:00:00Z'`.
- A new `nodes` table takes that default from `CREATE TABLE`. `ADD COLUMN IF NOT EXISTS update_time` finds the column and leaves it. `SET DEFAULT` sets the same literal.
- A `nodes` table that already has the column receives that default from `SET DEFAULT`.
- The five `ADD COLUMN` statements for `kind`, `document_state`, `persist_state`, `persisted_version`, and `changed_version` stay as written.
- The diff leaves `Database.resetStoredTables`, `DatabaseSetup.resolveDbConnection`, Shared, and Client as written.
- The scope note stays in `plan/core-refinement/reports/147-set-the-nodes-update-time-default-scope.md`. The test lives in `tests/Server.Tests/DbAgentTests.fs`, which is the ticket Process.
- No findings.

## 3. Arch

- §9 Story paths name the expand-contract hops. §10 Module map names Core loop, Parse thread, and Persist thread. The diff stays in `Database.initSchema` in `src/Server/Database.fs` and in ``schema setup sets the nodes update_time default`` in `tests/Server.Tests/DbAgentTests.fs`.
- No findings.

## 4. Tests

- ``schema setup sets the nodes update_time default`` calls `resetTestDatabase`, runs `ALTER TABLE nodes ALTER COLUMN update_time DROP DEFAULT`, then calls `Database.initSchema`.
- `information_schema.columns.column_default` for `nodes.update_time` contains `0001-01-01` and `00:00:00`.
- The insert lists `id`, `text`, and `css_classes` only. The stored `update_time` equals `NodeUpdateTime.missing`, the instant `0001-01-01T00:00:00Z`.
- ``loadPersistedState logs the fallback reason`` keeps its insert of `id`, `text`, and `css_classes` only.
- ``startup logs LOAD-FALLBACK and replays events after zero`` keeps that same insert.
- `bash scripts/check-test.sh 2994` prints `DONE` and `/tmp/ambit-full-suite-20261206-120935.log`. The log starts `AMBIT_FULL_SUITE=1` and ends `full suite finished`.
- `tests/Server.Tests` passed 804, failed 0, skipped 1. The skip is ``Change.upload structure persistence preserves existing file mtime``. Total 805. Duration 3 m 26 s.
- `tests/Shared.Tests` passed 1948, failed 0, skipped 4. The skips are ``listForPush without git still returns walk``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``recover silently drops a stale Replace and freezes the parent's children empty``. Total 1952. Duration 29 s.

## 5. Miss

- No findings.

## 6. Found elsewhere

The following issues were found beyond the ticket scope.  The fixes are suggested.

- **Problem.** The 2026-12-06 note and the issue list in `plan/core-refinement/project.md` say 147 — Set the nodes update_time default is `defined`. The ticket status is `coded`.
- **Fix.** Set both lines to `coded`.
- Accepted.
