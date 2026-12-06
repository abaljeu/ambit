# 147 — Set the nodes update time default

## Signatures

[ ] `Database.initSchema` has signature `connectionString: string -> Task`.
[ ] `Database.initSchema` runs one DDL batch through `executeWithDeadlockRetry` on the connection string.
[ ] The DDL batch includes `CREATE TABLE IF NOT EXISTS nodes` with `update_time TIMESTAMPTZ NOT NULL DEFAULT '0001-01-01T00:00:00Z'`.
[ ] The same batch uses `ALTER TABLE nodes ADD COLUMN IF NOT EXISTS update_time TIMESTAMPTZ` with no default.
[ ] The same batch backfills null `update_time` values to `'0001-01-01T00:00:00Z'::timestamptz`.
[ ] The same batch uses `ALTER TABLE nodes ALTER COLUMN update_time SET NOT NULL`.
[ ] The batch has no `ALTER COLUMN update_time SET DEFAULT` today.
[ ] `Database.resetStoredTables` has signature `connectionString: string -> Task<unit>`.
[ ] `Database.resetStoredTables` awaits `initSchema connectionString`, then truncates `events`, `node_children`, `nodes`, and `graph` with `RESTART IDENTITY CASCADE`.
[ ] `ServerTestReset.resetBetweenTests` has signature `connectionString: string -> Task<unit>`.
[ ] `ServerTestReset.resetBetweenTests` calls `ServerRunRegistry.stopAll`, `DatabaseSetup.resetAgentCacheForTest`, then `Database.resetStoredTables connectionString`.
[ ] `TestBackend.resetTestDatabase` in [tests/Server.Tests/TestBackend.fs](tests/Server.Tests/TestBackend.fs) forwards to `ServerTestReset.resetBetweenTests`.

## Match sites

[ ] The schema DDL string lives in `Database.initSchema` in [src/Server/Database.fs](src/Server/Database.fs).
[ ] `executeWithDeadlockRetry` in the same module runs that DDL on a new connection.
[ ] `Database.resetStoredTables` in [src/Server/Database.fs](src/Server/Database.fs) is the only caller of `initSchema` besides `DatabaseSetup.resolveDbConnection`.
[ ] `DatabaseSetup.resolveDbConnection` in [src/Server/DatabaseSetup.fs](src/Server/DatabaseSetup.fs) calls `Database.initSchema` at server startup when a connection string is present.
[ ] `ServerTestReset.resetBetweenTests` in [src/Server/ServerTestReset.fs](src/Server/ServerTestReset.fs) calls `Database.resetStoredTables` between server tests.
[ ] The slice adds `ALTER TABLE nodes ALTER COLUMN update_time SET DEFAULT '0001-01-01T00:00:00Z'` inside the `initSchema` DDL batch after the `SET NOT NULL` step for `update_time`.
[ ] An existing `nodes` table that gained `update_time` through the add-column path ends with `update_time` `NOT NULL` and no column default until that `SET DEFAULT` runs.
[ ] `Database.resetStoredTables` keeps table shape across test runs while clearing rows, so the missing-default shape survives in long-lived test databases.

## Existing tests

[ ] `loadPersistedState logs the fallback reason` in [tests/Server.Tests/DbAgentTests.fs](tests/Server.Tests/DbAgentTests.fs) calls `resetTestDatabase`, inserts `graph` and `nodes` rows, then calls `Database.loadPersistedStateFor`.
[ ] That test inserts into `nodes` with columns `id`, `text`, and `css_classes` only.
[ ] That test expects `EventId.zero`, an empty graph from `Graph.create ()`, and a `LOAD-FALLBACK` line with reason `graphFromPersistence: root id missing from nodes` in the error log.
[ ] On a test database whose `nodes.update_time` is `NOT NULL` without a default, that insert fails with Npgsql SQL state `23502` before load runs.
[ ] `startup logs LOAD-FALLBACK and replays events after zero` in [tests/Server.Tests/DbAgentTests.fs](tests/Server.Tests/DbAgentTests.fs) calls `resetTestDatabase`, uses the same `graph` and `nodes` inserts, then `fillWindow` and `DbAgent.createWithDataDir`.
[ ] That test inserts into `nodes` with columns `id`, `text`, and `css_classes` only.
[ ] That test expects startup readiness, replayed event id and graph text, and `LOAD-FALLBACK` in the data-dir error log.
[ ] On the same missing-default shape, that insert fails with Npgsql SQL state `23502` before the agent starts.

## Copy-from

[ ] `CREATE TABLE IF NOT EXISTS nodes` in `Database.initSchema` declares `update_time TIMESTAMPTZ NOT NULL DEFAULT '0001-01-01T00:00:00Z'`.
[ ] That literal `'0001-01-01T00:00:00Z'` is the value for `ALTER COLUMN update_time SET DEFAULT`.
[ ] No `SET DEFAULT` for `nodes.update_time` exists in [src/Server/Database.fs](src/Server/Database.fs) today.

### `ADD COLUMN IF NOT EXISTS` on `nodes`

[ ] `update_time`: statement is `ADD COLUMN IF NOT EXISTS update_time TIMESTAMPTZ` — no `NOT NULL`, no `DEFAULT`.
[ ] `kind`: statement includes `NOT NULL DEFAULT 'normal'`.
[ ] `document_state`: statement includes `NOT NULL DEFAULT 'current'`.
[ ] `persist_state`: statement includes `NOT NULL DEFAULT 'persisted'`.
[ ] `persisted_version`: statement includes `NOT NULL DEFAULT 0`.
[ ] `changed_version`: statement includes `NOT NULL DEFAULT 0`.
[ ] Only `update_time` splits default between `CREATE TABLE` and a separate add-column line without default.

## write-ticket

[ ] Source file for the slice: [src/Server/Database.fs](src/Server/Database.fs) (`Database.initSchema` DDL).
[ ] Add one Server.Tests case that simulates the legacy shape: `update_time` column present, `NOT NULL`, no column default.
[ ] That new test runs `Database.initSchema` on that shape.
[ ] That new test asserts PostgreSQL reports default `'0001-01-01 00:00:00+00'` (or equivalent) on `nodes.update_time`.
[ ] That new test inserts into `nodes` with `id`, `text`, and `css_classes` only and expects success.
[ ] Place the new test in [tests/Server.Tests/DatabaseProjectionContractTests.fs](tests/Server.Tests/DatabaseProjectionContractTests.fs) or a new compile item under [tests/Server.Tests/Gambol.Server.Tests.fsproj](tests/Server.Tests/Gambol.Server.Tests.fsproj).
[ ] The two `DbAgentTests` cases above pass once schema setup sets the default; this slice does not require edits to those tests.