# Event-log query results

Alan ran [[../event-log-queries.sql]] against Azure Postgres `gambol-pg` / `gambol` twice. Both files are the raw `psql` output, unedited. `psql` prints no query labels, so this table maps each result set to its query by line range.

| Query | `results.txt` (run 2026-11-24, log to event 27784) | `results-2026-12-08.txt` (rerun, log to event 29375) |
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
| Q11 issue 07 history | 2291–2294 (0 rows) | no result set |
| Q12 per-node history, W1 and W2 | 2295–2389 (91 rows) | no result set |
| Q13 Load and Save orders | 2390–3198 (805 rows) | no result set |
| Q14 removals from watched parents | 3199–3216 (14 rows) | no result set |
| Q15 Load before each removal | 3217–3234 (14 rows) | no result set |
| Q16 hit versus unhit | 3235–3334 (96 rows) | no result set |
| Q17 removed from Workspaces | 3335–3350 (12 rows) | no result set |
| Q18 Run and actor removals | 3351–3378 (24 rows) | no result set |

Read these facts before comparing the files:

- Q8, Q9, and Q10 are identical in both files, because W1 and W2 are fixed time windows.
- The 2026-12-08 file stops after Q10 and ends in `ROLLBACK`. Q11 reads an unset `psql` variable, `:'issue07'`, which would be a syntax error that aborts the transaction, so every later statement would fail. `psql` writes errors to the terminal, not into the `\o` file, so the error text is not in the file. This is the likely reason and is not confirmed.
- Q11 returned 0 rows in the 2026-11-24 run. Issue 07's history is in Q8 instead, events 27360 to 27364 (see [[../investigation-report.md]] section 9).
- Q14 through Q18 have not run against events 27785 to 29375 (2026-11-22 to 2026-12-08).
- No credential, token, or connection string is in either file. Node text in the Q8 `payload_head` column carries one contact email address from Alan's own notes. Nothing was redacted.
