# 147 — Set the nodes update_time default

Ticket: [147 — Set the nodes update_time default](147-set-the-nodes-update-time-default.md)

`Database.initSchema` sets the `nodes.update_time` default to `'0001-01-01T00:00:00Z'` after `SET NOT NULL`.

``schema setup sets the nodes update_time default`` builds the old shape with `DROP DEFAULT`, runs `Database.initSchema`, and checks `information_schema.columns.column_default` plus an insert of `id`, `text`, and `css_classes`.

`origin/staging` at `f62d1382` merged into this branch.

Check: pass

- `scripts/agent-test.sh` with no arguments passed Server `DbAgentTests` 26. Failed 0. Skipped 0.
- `scripts/agent-test.sh --filter` for ``schema setup sets the nodes update_time default`` passed 1. Failed 0. Skipped 0.
- `scripts/agent-test.sh --filter` for ``loadPersistedState logs the fallback reason`` passed 1. Failed 0. Skipped 0.
- `scripts/agent-test.sh --filter` for ``startup logs LOAD-FALLBACK and replays events after zero`` passed 1. Failed 0. Skipped 0.
- `scripts/agent-test.sh --full` with `AMBIT_FULL_SUITE=1` passed Server 804, skipped 1, and Shared 1948, skipped 4. Failed 0.
