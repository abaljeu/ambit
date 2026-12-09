# Fix children wipe

Stage: build
Summary: In the live store, Nodes lost their owned child lists in three kinds of Workspace (graph-only, git-backed, desktop-mapped). Only some Nodes were hit. The UI showed each one as a filled circle: Parsed with an empty child list. [[evidence/investigation-report.md]] ranks the candidate causes; [[evidence/event-log-queries.sql]] (Q0–Q18) confirms which one actually fired.
Updated: 2026-12-08
Started: 2026-11-23

2026-12-08 — Alan: obsolete; struck from the index.

## Goal

Find why Nodes lost their owned children, recover what was lost, then fix the code path that caused it. Recovery comes before any code fix: the investigation report section 7 is the candidate recovery plan, and nothing in that plan has run yet. Follow-on, Alan, 2026-11-25: recovery has now been agreed unnecessary.

## Affected nodes

A filled circle is a Directory, File, or Workspace Node that is Parsed with an empty owned-child list (`src/Shared/ViewModelChildrenIndicator.fs` `rowChildrenIndicator`, drawn by `src/Client/RowView.fs` `nodeBullet`).

The event log, checked by [01 — Run the event-log queries](issues/01-run-event-log-queries.md), shows one Node that lost its content: [07 — Document the command-line actor](../../command-line-actor/issues/07-document-the-command-line-actor.md) in the ambit Workspace, emptied by a Save on an Unparsed Node. No Workspace or Directory had its owned children removed. The filled circles seen on 2026-11-23 were the display bug in [06 — Children missing on the first connect after idle](issues/06-children-missing-on-connect.md).

The code paths below can still empty a list, but the log does not show any of them firing. The investigation report section 2 has the code references, and section 9 has the evidence.

| Workspace kind | What the log shows | Code path (not seen) |
|---|---|---|
| Graph-only (unbased) | LAPS kept its list: 14 children at event 27784, 15 on 2026-12-08. Every removal from it was a one-child Browser edit (Q14) | The Workspace has no `DataDir/<name>/` folder, so the first Load trashes every owned File/Directory child |
| Git-backed (ambit) | Issue 07 only. The Load after the Nov 21 manual merge grew ambit from 27 to 31 children | `GithubTransportActor` reconciles only its own pull range, so a manual server merge is never reconciled |
| Desktop-mapped (life) | One Directory, `bentley` under `companies`, is Parsed and empty in the 2026-12-08 rerun. Q19, the full history of `bentley`, shows no event that gave it or removed its children, apart from event 23592 (Oct 12), whose old-format payload Q19 did not read. So the log shows no loss of children on `bentley`. The only Parse removal in W1 and W2 moved 9 children of an unnamed node to TRASH, during the re-parse of the file `AGENTS.md` | A Directory Upload stub has no server folder yet, or a case collision (`AGENTS` vs `agents`) |

## Findings (2026-11-24)

Ticket 01's event-log queries ran against production Postgres, read-only. The newest event is 27784 at 2026-11-22 11:57 EST, when the user stopped using the app; as of that event LAPS (`161b30c1-73e6-4909-b477-e32060e223ad`) had 14 children and the ambit workspace (`56df2956-22d0-4434-95f6-16dc1d486328`) had 31. No event ever emptied LAPS's child list; every change was a 1–2 child user edit, and there are no orphans. [[evidence/results/results.txt]] holds the result sets.

On 2026-11-23, when the user first connected, LAPS's descendants and the ambit workspace showed no children (filled-circle bullets, Parsed with empty lists) before the user did anything. On 2026-11-24 the same Nodes showed their children again, with no event between those times that touched either list. The data was intact on the server throughout; the client, or the initial feed, was missing it. This is a display/load bug, not data loss, and it is [06 — Children missing on the first connect after idle](issues/06-children-missing-on-connect.md).

The only confirmed real loss is issue 07, emptied by a Save on an Unparsed Node (events 27360→27362→27364, 2026-11-21 16:37 EST). That is ticket 04's cause. The causes behind tickets 03 and 05 were not seen in the event log; they stand as hardening, not as proven causes of an actual loss.

Complete rerun, 2026-12-08: Alan ran Q0 to Q18 again, with the log now at event 29375 ([[evidence/results/results-2026-12-08.txt]]; [[evidence/results/README.md]] maps both files to their queries). LAPS has 15 children, ambit 32, and life 23. TRASH grew by 25 unnamed Normal nodes. No Workspace was emptied, and Q14 has no new row. Q15, Q16, and Q18 add rows, all covered in the investigation report section 9. One Directory, `bentley` in life, is now Parsed with no children.

`bentley` history, 2026-12-08: Alan ran Q19 ([[evidence/bentley-history.sql]]; output [[evidence/results/bentley-history-2026-12-08.txt]]). Seven events mention `bentley` (`7552d913`). None that Q19 read has a Replace on `bentley` or removes `bentley` from a list. Event 28648, the Parse after the Dec 3 github-load (event 28647), only adds `tessonics` to `companies` and keeps `bentley`. The one gap is event 23592 (Oct 12 17:30 EDT), stored in the old payload format, which Q19 did not read.

## Candidate causes, ranked

The evidence for each verdict is the investigation report section 9. [01 — Run the event-log queries](issues/01-run-event-log-queries.md) checked the ranking against the results. Ranks keep their numbers because [03 — Guard DirectoryReconcile against a missing folder](issues/03-reconcile-missing-folder-guard.md) and [05 — Desktop Upload Directory stubs start Unparsed](issues/05-upload-stubs-unparsed.md) cite them.

| Rank | Cause | Code | Verdict |
|---|---|---|---|
| 1 | Load → `DirectoryReconcile` against a missing or wrong-case folder | `src/Server/DocumentPersistPath.fs` `discoverInDirectory` can return an empty listing for a folder that does not exist; `src/Shared/dotnet/DirectoryReconcile.fs` `planFromEntries` then trashes every owned child not in that listing | Not proven. No Parse-authority removal from any Workspace, and the Loads in W1 and W2 only added children (Q14, Q9, Q17). Q19 shows no event that removed children from the Directory `bentley`, so `bentley` no longer supports this rank. [03 — Guard DirectoryReconcile against a missing folder](issues/03-reconcile-missing-folder-guard.md) is hardening, not a proven cause |
| 2 | Run on the Node itself | `?ai`/Amble Run replacing the focus Node's children | Ruled out. 47 removals, all Browser Delete, none orphaned, none by an Actor (Q18, Q7) |
| 3 | Save on an Unparsed Node | `GithubTransportActor.focusCanBeParsed`; emptied [07 — Document the command-line actor](../../command-line-actor/issues/07-document-the-command-line-actor.md) at `3a1a0aa8` | Confirmed. Q8 events 27360 to 27364 show it, and it is the only real loss in the log |
| 4 | Desktop Upload stubs created Parsed | `WorkspaceUploadStructure.planStubOps` | Not seen: no NewSpecialNode has command Load (Q10), and no life root id is Parsed and empty (Q5). `bentley` is an existing Directory, not a new stub. [05 — Desktop Upload Directory stubs start Unparsed](issues/05-upload-stubs-unparsed.md) is hardening, not a proven cause |
| 5 | Chunked partial apply | `GraphOnlyChangeChunks.split`, `GraphOnlyChangePost.postChunks` | Failures seen, no wipe. Two Loads timed out (Q8 events 26217 and 26929); no list was emptied |
| 6 | Run hitting a Node other than its focus | — | Ruled out. No code path found (investigation report section 8), and Q18 shows no Run removal |

## Slices

The tickets, in order, are in [[slices.md]].

## Decisions

1. **Its own Project** — Alan, 2026-11-24: this bug gets its own fix Project, separate from any feature Project already in flight.
2. **Recovery first** — Recovery comes before any code fix. Ticket 02 is not blocked on 03–05, and 03–05 do not start before recovery is agreed. Follow-on, Alan, 2026-11-25: recovery has now been agreed unnecessary.
3. **No Load, Save, or Upload on the affected Workspaces** — Every Load repeats the trash move on an unbased Workspace. No Load, Save, or Upload runs on ambit, life, or any other affected Workspace until recovery is agreed. Follow-on, Alan, 2026-11-25: recovery has now been agreed unnecessary. The hold is lifted (Decision 7).
4. **Confirmation is the query results, not this report** — The ranking above is a candidate, read from the code and the commits. The cause is confirmed only once Alan runs the queries against the Azure Postgres store (read-only) and the results are pasted into `evidence/results/`.
5. **Database intact; 06 — Children missing on the first connect after idle is the display/load fix** — Alan, 2026-11-25: the database was intact; a startup process error masked the issues. The database-repair dependency is dropped; 06 — Children missing on the first connect after idle is the display/load fix.
6. **Recovery is agreed unnecessary** — 2026-11-25 Alan: recovery is agreed unnecessary. The data was intact; the missing children came from a startup error, not data loss.
7. **Load, Save, and Upload hold lifted** — Alan, 2026-11-25: the Load, Save, and Upload hold on ambit, life, and the other affected Workspaces is lifted.
8. **The only Save guard is the Unparsed refusal** — Alan, 2026-11-24: Save on an Unparsed focus (File, Directory, or Workspace) is refused with an Error before any persist write, commit, pull, or push. This replaces ticket 04's earlier read-from-disk-then-save approach. A file or folder missing from disk is not an Unparsed case, so that refusal does not apply to it; Save on a missing file or folder proceeds exactly as it did before ticket 04. No other Save guards.
9. **Startup keeps only a fixed window of events** — Alan, 2026-11-26: skip the old part of the event log at startup and keep only the last `WindowSize` events. `WindowSize` is 1024, an arbitrary value stated only here; every other mention uses the name `WindowSize`. Alan does not care about old event bodies. The bound is applied in SQL. A LOAD-FALLBACK empty graph is not rebuilt from the window. The kept events are for Undo and for poll catch-up of clients still inside the window; a client older than the window is Stale. That bound is [10 — Fixed history window at startup](issues/10-fixed-history-window-at-startup.md). Follow-on, Alan, 2026-11-29: the fixed `WindowSize` length is replaced by unlimited history (Decision 10).
10. **History is unlimited and loads on demand** — Alan, 2026-11-29, revising Decision 9: the fixed `WindowSize` history length is replaced by unlimited history length. The database holds all events. They are not loaded at startup. Events load on demand when the client or the server needs history. A client on an old version polls saying "pull from 576", and the response includes all changes since 576. When the requested events are not already in the server's in-memory hot window, the server queries the database for them. This needs a new dynamic server database read path. A client behind the window is therefore no longer Stale for that reason alone. Ticket [10 — Fixed history window at startup](issues/10-fixed-history-window-at-startup.md) is revised to match.
11. **Read errors.log beside a live writer** — Alan, 2026-12-06: the fix for reading `errors.log` while a writer holds it belongs in this Project, which added the log. Ticket [12 — Read errors.log beside a live writer](issues/12-read-errors-log-beside-a-live-writer.md), Status `defined`.
12. **Program version in the error log** — Alan, 2026-12-06: errors.log lines carry no program version, so a log cannot be matched to the build that wrote it. Each time the server process starts, it appends one `START` line to `<dataDir>/SYSTEM/errors.log` holding the program version. The version is the git commit the server was published from, stamped at publish. No other errors.log line changes. Ticket [13 — Program version in the error log](issues/13-program-version-in-error-log/13-program-version-in-error-log-ticket.md), Status `defined`.
13. **Store the event before the projection** — Alan, 2026-12-07: the startup-sweep investigation is dropped. The event is written to the event log before the change is applied, so a crash or a failed append can never leave the graph or the projection ahead of the log. Ticket 14 — Store the event before the projection.
14. **Hold Poll and Save and Load until the first GraphAtEvent** — 2026-12-08: before `StateLoaded`, the Browser can send event id 0, and `EventLog.since` on event id 0 returns every stored event. The Browser sends Poll, Save, and Load only after `StateLoaded` has applied the GraphAtEvent from GET `/state`. After that, the event id is that GraphAtEvent's event id or a later event id. A GraphAtEvent whose event id is `EventId.zero` counts as loaded, so Poll from that event id stays allowed. After `StateLoaded`, Decision 8 stands: the only Save guard is the Unparsed refusal. Ticket [15 — Hold polling until the first state loads](issues/15-hold-polling-until-the-first-state-loads/15-hold-polling-until-the-first-state-loads-ticket.md), Status `coded`.

## See also

[[evidence/investigation-report.md]], [[evidence/event-log-queries.sql]]
