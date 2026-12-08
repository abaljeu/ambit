# 01 — Run the event-log queries

**Status**: done
Blockers: none.

## Scope

Alan runs the queries in [[evidence/event-log-queries.sql]] (Q0–Q18, every statement a `SELECT` inside a `READ ONLY` transaction) against the Azure Postgres `gambol-pg` / `gambol` database, starting with Q3, then Q14 through Q18, then the rest as needed to follow up. Each result set is pasted into a new file under `evidence/results/`. Once the results are in, the candidate cause ranking on [[../project.md]] and in [[evidence/investigation-report.md]] section 9 is confirmed or revised.

## Done

[x] Q3, Q14, Q15, Q16, Q17, and Q18 have each run, and their result sets are pasted into `evidence/results/`.
[x] Q0 through Q13 have run as far as those results call for.
[x] `project.md` "Candidate causes, ranked" table is confirmed or revised against the results, and the losing candidates are marked as ruled out.
[x] `project.md` "Affected nodes" summary is confirmed or revised against the results.

## Stop

[ ] Stop if a query errors against the live schema; name the query and the error, and do not retry with a changed `WHERE` clause without Alan's say.
[ ] Stop before running anything outside a `SELECT` inside `BEGIN TRANSACTION READ ONLY`.
[ ] Stop if a result set holds a production credential or secret; redact it before it is pasted anywhere.

## Result

Alan ran the queries twice. [[../evidence/results/README.md]] maps both result files to their queries. The 2026-11-24 run covers Q0–Q18. The 2026-12-08 rerun stops after Q10: Q11 reads an unset `psql` variable, which would abort the rest (likely, not confirmed), so Q14–Q18 have not run against events 27785 to 29375.

[[../project.md]] "Candidate causes, ranked" and "Affected nodes" now carry the verdicts, and [[../evidence/investigation-report.md]] section 9 holds the evidence. In short: Save on an Unparsed Node is confirmed and is the only real loss; Run is ruled out; reconcile and Upload stubs are not seen in the log.
