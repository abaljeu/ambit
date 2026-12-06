# state.vscdb breakdown (fast metadata only)

Read-only, `mode=ro&immutable=1`, 5 s interrupt timer. No full-table scan was completed. The first scan attempt (`SUM(LENGTH(value))` by prefix) was killed after more than 10 minutes. Nothing was written to the DB.

## Page and freelist stats
- `page_count` 2,693,974 × `page_size` 4096 = 11.03 GB.
- `freelist_count` = 0. **A `VACUUM` alone reclaims nothing.** All 11 GB is live data.
- `immutable=1` ignores the WAL (`state.vscdb-wal`, 24 MB, and `-shm`). Counts below can lag the live DB slightly.
- `state.vscdb.backup` (1.07 GB, dated May 20 2026) sits beside it.

## Tables
- `ItemTable(key, value BLOB)`: 1,513 rows.
- `cursorDiskKV(key, value BLOB)`: row count not measured, because `COUNT(*)` was not run. Rowids are in the 400k+ range.
- `composerHeaders(composerId, workspaceId, createdAt, lastUpdatedAt, isArchived, isSubagent, recency, checkpointAt, value TEXT, subagentTypeName)`: 3,650 rows.
- `remoteAgentHeaders(sessionId, hostKey, updatedAtMs, value)`.
- Each table has a unique autoindex. `composerHeaders` also has `idx_composerHeaders_0` and `idx_composerHeaders_1`.

## Oddity
`SELECT key FROM cursorDiskKV LIMIT 30` returned `NULL` for every key (`typeof(key)='null'`). Key prefixes could not be sampled. The likely cause is that `immutable=1` ignores the WAL and reads a stale or inconsistent index. Key sampling needs a copy of the DB together with its `-wal`, or a read with Cursor closed.

## Chat age (`composerHeaders`, timestamps in epoch ms)
Cutoffs are measured back from the newest header (max of `createdAt` and `lastUpdatedAt`). Header timestamps reach 1795185778682. Treat them as relative: their absolute dates do not line up with the file dates.

| Window | Chats |
|---|---|
| last 7 days | 131 |
| last 14 days | 160 |
| last 30 days | 470 |
| last 60 days | 945 |
| last 90 days | 1,864 |
| all | 3,650 |

21 chats are archived. So 14 days keeps about 4% of chats and 30 days keeps about 13%.

## Where the 11 GB sits
Not measured, because `dbstat` and `LENGTH(value)` both require reading every page. The likely bulk is `cursorDiskKV` values (`bubbleId:`, `composerData:`, `checkpointId:`, `codeBlockDiff:` and similar). That is inferred from the table layout, not from evidence.

## Options (run only with Cursor fully closed; back up first)
1. **Cheapest:** from `composerHeaders`, list `composerId` where `max(createdAt, lastUpdatedAt)` is older than the cutoff. Delete `cursorDiskKV` rows whose key contains those IDs (`LIKE '%:<composerId>%'`, or the `bubbleId:<id>:%` and `composerData:<id>` forms). Then delete the matching `composerHeaders` rows, then run `VACUUM`. `VACUUM` needs about 11 GB of free disk space.
2. **Transient-only (lower risk):** delete only `checkpointId:%` and `codeBlockDiff:%` keys for old composers, and keep their messages. Do this first and re-measure.
3. **Measure first, with Cursor closed:** run `SELECT substr(key,1,instr(key,':')), COUNT(*), SUM(LENGTH(value)) ... GROUP BY 1` on a copy (DB plus `-wal`). Expect it to take a long time. This will show which prefixes actually dominate.
4. **Always:** copy `state.vscdb` plus `-wal` and `-shm` to a safe place first. Run `PRAGMA integrity_check` after pruning.
