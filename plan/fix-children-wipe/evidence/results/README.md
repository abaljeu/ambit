# Event-log query results

Alan ran [[../event-log-queries.sql]] against Azure Postgres `gambol-pg` / `gambol` more than once, and on 2026-12-08 he also ran [[../bentley-history.sql]] (Q19, the full event history for the Directory `bentley`). All three files are the raw `psql` output, unedited. `psql` prints no query labels, so this table maps each result set to its query by line range.

| Query | `results.txt` (run 2026-11-24, log to event 27784) | `results-2026-12-08.txt` (complete rerun, log to event 29375) |
|---|---|---|
| Q0 span, then `graph` | lines 1–6, 7–11 | lines 1–6, 7–11 |
| Q1 nodes of interest | 12–31 (16 rows) | 12–31 (16 rows) |
| Q2 Workspaces children | 32–43 (8 rows) | 32–43 (8 rows) |
| Q3 TRASH, newest 200 | 44–247 | 44–247 |
| Q4 old life root ids | 248–271 (20 rows) | 248–271 (20 rows) |
| Q5 new life root ids | 272–294 (19 rows) | 272–294 (19 rows) |
| Q6 Parsed and empty | 295–306 (8 rows) | 295–307 (9 rows) |
| Q7 orphans | 307–310 (0 rows) | 308–311 (0 rows) |
| Q8 events in W1 and W2 | 311–1433 (1119 rows) | 312–1434 (1119 rows) |
| Q9 Replace ops in W1 and W2 | 1434–2204 (767 rows) | 1435–2205 (767 rows) |
| Q10 NewSpecialNode in W1 and W2 | 2205–2290 (82 rows) | 2206–2291 (82 rows) |
| Q11 issue 07 history | 2291–2294 (0 rows) | 2292–2305 (10 rows) |
| Q12 per-node history, W1 and W2 | 2295–2389 (91 rows) | 2306–2400 (91 rows) |
| Q13 Load and Save orders | 2390–3198 (805 rows) | 2401–3714 (1310 rows) |
| Q14 removals from watched parents | 3199–3216 (14 rows) | 3715–3732 (14 rows) |
| Q15 Load before each removal | 3217–3234 (14 rows) | 3733–3754 (18 rows) |
| Q16 hit versus unhit | 3235–3334 (96 rows) | 3755–3974 (216 rows) |
| Q17 removed from Workspaces | 3335–3350 (12 rows) | 3975–3990 (12 rows) |
| Q18 Run and actor removals | 3351–3378 (24 rows) | 3991–4041 (47 rows) |

`bentley-history-2026-12-08.txt` (Alan ran `bentley-history.sql`, Q19, on 2026-12-08):

| Query | Lines |
|---|---|
| `BEGIN` and `SET` | 1–2 |
| Q19a every event whose payload mentions `bentley` (`7552d913`) | 3–12 (7 rows) |
| Q19b full payload of event 28648, plus events with a Replace on `bentley` or that remove `bentley` from a list | 13–1757 (1 row, event 28648 only) |
| Q19c `bentley`'s `nodes` row | 1758–1762 (1 row) |
| Q19c `node_children` rows where `bentley` is the child or the parent | 1763–1767 (1 row, `bentley` is the child) |
| `ROLLBACK` | 1769 |

Read these facts before comparing the files:

- The 2026-12-08 file is the complete rerun. It has 20 result sets, Q0 through Q18, and ends in `ROLLBACK`. Alan set the Q11 variable first with `\set issue07 '60b56102-56a8-4fda-9da1-21f345235e3c'` and pressed Ctrl+C at the end. An earlier 2026-12-08 capture stopped after Q10; this file replaced it.
- Q8, Q9, and Q10 are identical in both files, because W1 and W2 are fixed time windows. Q12 is also identical.
- Q11 returned 0 rows in the 2026-11-24 run and 10 rows in the complete rerun, because the variable is set there.
- Q13 holds events since Nov 19 whose payload contains one of its filter words (`load`, `save`, `startActor`, `actorOrder`, `order`). It skips notices, so gaps such as events 27897–27971 have no rows. Its `payload_head` column is cut at 400 characters, so large Replace ops show only the start of their child lists.
- Q15 pairs each removal with the nearest earlier Load, startActor, or actorOrder within 50 events, whatever node that order named. The pairing does not show a cause.
- No credential, token, or connection string is in either file. Node text in the Q8 `payload_head` column carries one contact email address from Alan's own notes. Nothing was redacted.
- In Q19a, event 23592 has `body_kind` `change`. Before "107 — Add EventBody.Order" (commit `1ee2559b`, 2026-10-31), a Change was stored as `body: {kind: "change", ops: [...]}` with no `order` wrapper. Q19a and Q19b read ops only from `body.order.ops`, so they do not read the ops of event 23592. `bentley_old_n` and `bentley_new_n` are empty for event 23592 for that reason, not because it has no Replace on `bentley`. Q19b still includes event 23592 among its candidates, so it would have printed it only if it found a Replace.
- No credential, token, or connection string is in `bentley-history-2026-12-08.txt`. Nothing was redacted.
