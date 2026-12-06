# 147 — Set the nodes update_time default

**Status**: `defined`

One job: The Server stores `0001-01-01T00:00:00Z` when an insert into `nodes` omits `update_time`, on a new table and on a table that already exists. `Database.initSchema` applies that same default to the existing column, matching the default `CREATE TABLE IF NOT EXISTS nodes` already declares in [Database.fs](../../../src/Server/Database.fs).

Type: bug-fixing

Blockers: none

## Inputs

### Working

[ ] `Database.initSchema` has signature `string -> Task` and runs one DDL batch through `executeWithDeadlockRetry`.
[ ] `CREATE TABLE IF NOT EXISTS nodes` declares `update_time TIMESTAMPTZ NOT NULL DEFAULT '0001-01-01T00:00:00Z'`.
[ ] The same batch then runs `ALTER TABLE nodes ADD COLUMN IF NOT EXISTS update_time TIMESTAMPTZ`, with no `NOT NULL` and no `DEFAULT`.
[ ] The same batch sets null `update_time` values to `'0001-01-01T00:00:00Z'::timestamptz`, then runs `ALTER TABLE nodes ALTER COLUMN update_time SET NOT NULL`.
[ ] After `SET NOT NULL`, the column default on an existing table stays unset.
[ ] A new `nodes` table takes the default from `CREATE TABLE`. `ADD COLUMN IF NOT EXISTS` finds the column and leaves it, so the default stays, and an insert that omits `update_time` succeeds.
[ ] A `nodes` table that already exists receives `update_time` from the add-column statement. After the backfill and `SET NOT NULL`, the column is `NOT NULL` and the default is absent.
[ ] `ADD COLUMN IF NOT EXISTS` leaves an existing column's default unchanged. A later run of this batch does not add the missing default.
[ ] `Database.resetStoredTables` has signature `string -> Task<unit>`. It awaits `initSchema`, then truncates `events`, `node_children`, `nodes`, and `graph` with `RESTART IDENTITY CASCADE`.
[ ] `ServerTestReset.resetBetweenTests` stops the previous server, clears the agent cache, and calls `Database.resetStoredTables`. [TestBackend.fs](../../../tests/Server.Tests/TestBackend.fs) `resetTestDatabase` forwards to that function.
[ ] Truncate clears rows and keeps the column definition. A test database that already has `update_time` `NOT NULL` with no default keeps that shape.
[ ] `loadPersistedState logs the fallback reason` in [DbAgentTests.fs](../../../tests/Server.Tests/DbAgentTests.fs) calls `resetTestDatabase`, then inserts a `graph` row and a `nodes` row with columns `id`, `text`, and `css_classes` only, then calls `Database.loadPersistedStateFor`.
[ ] `startup logs LOAD-FALLBACK and replays events after zero` in the same file uses that same insert, then starts `DbAgent`.
[ ] On a table whose `update_time` is `NOT NULL` and whose default is absent, both inserts fail with Npgsql SQL state `23502`, null value in column `update_time` violates the not-null constraint. On a table that has the default, both inserts succeed.
[ ] `DatabaseSetup.resolveDbConnection` calls `Database.initSchema` when a connection string is present. Read only.
[ ] The other `ADD COLUMN IF NOT EXISTS` statements on `nodes` are `kind TEXT NOT NULL DEFAULT 'normal'`, `document_state TEXT NOT NULL DEFAULT 'current'`, `persist_state TEXT NOT NULL DEFAULT 'persisted'`, `persisted_version INTEGER NOT NULL DEFAULT 0`, and `changed_version INTEGER NOT NULL DEFAULT 0`.
[ ] Those five columns are absent from `CREATE TABLE`. The add-column statement for each one carries `NOT NULL` and `DEFAULT`. A new table and an existing table receive that default from the same statement. Schema setup has no later statement that clears those defaults.

### Reference

[ ] `NodeUpdateTime.missing` in [Model.fs](../../../src/Shared/Model.fs) is `DateTime(0L, DateTimeKind.Utc)`, the same instant as `'0001-01-01T00:00:00Z'`.
[ ] [Status](../../../doc/agents/triage-labels.md) — `defined` means the spec is complete.
[ ] [Size limit](../../context/size-limit.md) — 8 source files, 4 tests.

## Do not load

[ ] Leave every function in `Database.fs` other than the `initSchema` DDL batch as written. `resetStoredTables` stays `initSchema`, then truncate.
[ ] Leave the five add-column statements for `kind`, `document_state`, `persist_state`, `persisted_version`, and `changed_version` as written.
[ ] Leave `DatabaseSetup.resolveDbConnection` as written.
[ ] Leave the SQL of `loadPersistedState logs the fallback reason` and `startup logs LOAD-FALLBACK and replays events after zero` as written.
[ ] Leave `Gambol.Server.Tests.fsproj`, Shared, and Client closed.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] Expand the DDL batch in `Database.initSchema`. After `ALTER COLUMN update_time SET NOT NULL`, add `ALTER TABLE nodes ALTER COLUMN update_time SET DEFAULT '0001-01-01T00:00:00Z'`.
3. [ ] Expand `DbAgentTests.fs` with the test `schema setup sets the nodes update_time default`. The test calls `resetTestDatabase`, runs `ALTER TABLE nodes ALTER COLUMN update_time DROP DEFAULT`, then calls `Database.initSchema`.

## Outputs

[ ] `src/Server/Database.fs` — `Database.initSchema` sets the `update_time` default on a table that already has the column.
[ ] `tests/Server.Tests/DbAgentTests.fs` — `schema setup sets the nodes update_time default`.
[ ] After `initSchema`, `information_schema.columns.column_default` for `nodes.update_time` names the instant `0001-01-01` at `00:00:00`.
[ ] An insert into `nodes` that lists `id`, `text`, and `css_classes` only succeeds.
[ ] The stored `update_time` on that row is the instant `0001-01-01T00:00:00Z`.
[ ] `loadPersistedState logs the fallback reason` and `startup logs LOAD-FALLBACK and replays events after zero` pass with their SQL unchanged.
[ ] Filter for the new test: `scripts/agent-test.sh --filter "FullyQualifiedName~schema setup sets the nodes update_time default" server`.

## Stop when

[ ] Rewrite `147-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the edit sets the default only on `ADD COLUMN IF NOT EXISTS` and leaves a column that already exists with no default.
[ ] Stop when the edit changes a column other than `update_time`.
[ ] Stop when the edit drops or recreates `nodes`.
[ ] Stop when the edit needs more than 8 source files or 4 tests.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``schema setup sets the nodes update_time default``
  - `tests/Server.Tests`: ``loadPersistedState logs the fallback reason``
  - `tests/Server.Tests`: ``startup logs LOAD-FALLBACK and replays events after zero``
[ ] All executed tests pass.
[ ] Rewrite `147-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
