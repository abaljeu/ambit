# Ambit child-list investigation (read-only), revised 2026-11-23 ~21:45 EST

Store: Azure Postgres gambol-pg / db gambol (src/Server/Database.fs `initSchema`: events, graph, nodes,
node_children) + server DataDir. Not reachable from this box. Run `event-log-queries.sql` (Q0–Q18, all SELECT
in a READ ONLY transaction). On-box evidence: server-committed git trees /workspace/ambit, /workspace/life.

## 1. Glyph
src/Shared/ViewModelChildrenIndicator.fs `rowChildrenIndicator` (drawn in src/Client/RowView.fs `nodeBullet`):
Unparsed -> slashed hollow; children not resident -> hollow; Parsed + [] -> FILLED; Parsed + children -> chevron.
Filled = Parsed with an empty list. d57b5be6 Unparsed nodes draw slashed, so they are not the filled nodes.

## 2. One path explains all three workspace kinds
Server reconcile against a missing or mismatched folder:
- src/Server/DocumentPersistPath.fs `discoverInDirectory` returns `Ok []` when the folder does NOT exist.
- src/Shared/dotnet/DirectoryReconcile.fs `planFromEntries`: every owned File/Directory child whose name is not
  in that listing is moved to TRASH (`ViewModelDeleteOps.planDeleteDroppedOwnedMany`); Normal outline children are kept.
- src/Server/ParseThread.fs `parseDirectory` posts it as a "Parse" change, then `finishParse` posts NodeParsed
  -> the Directory/Workspace is Parsed with no File/Directory children = filled circle. The subtrees are in TRASH with their lists.
- Trigger: any Load that reaches the node. `CoreMailboxApi.mbLoadNode` (Order.Load) -> `CoreMailboxFilesAxis.markUnparsedThenPush`
  marks Unparsed and re-parses, so even a Parsed node is re-reconciled. GithubTransportActor `runLoadBody`
  -> `runGitOrNeither` -> `runNeither` -> `finishLoadOn` -> `startParse` loads the WORKSPACE. Between d57b5be6 (Nov 11)
  and PR 632 (merged Nov 20, deploy unknown) every plain Load anywhere went through this. After PR 632 a Workspace Load still does.
| Workspace | Why the folder is missing or mismatched | Which nodes get hit |
|---|---|---|
| Unbased (graph-only) | DataDir/<name>/ never exists (`DocumentPartition.artifactDirectoryRelative` still yields `<name>/`); `gitRemoteArm` -> Neither | ALL owned File/Directory children of the workspace on the first Load that reached it. Normal children survive. Still live after PR 632. |
| Git (ambit) | Manual server merge a4e17e56 (Nov 21 13:36 EST, author "Ambit", not the actor) moved HEAD from 45397f77 (Oct 18) by 448 commits / 1285 paths (700 A, 31 D, 419 M, 138 R). The actor reconciles only `beforeHead..afterHead` of ITS OWN pull (`mergeLocked` / `changedAfterPull`), so this merge was never reconciled. 97 folders the graph knew are gone or renamed on disk (`ambit_dirs_gone_in_nov21_merge.txt`). | Only folders Loaded while their disk folder was missing (empty listing -> all File/Dir children trashed), and folders whose names differ only by case (Linux `Directory.Exists` is case-sensitive; `knownNamed` is not). Folders never Loaded, or whose folder still exists, keep their lists: the partial pattern. |
| Desktop (life) | Directory stubs from Upload TreeStructure/StubOnly mode (`WorkspaceSyncLimits.classify`) have no server folder yet; case collisions (`AGENTS` vs `agents`) | Stubs that were Loaded before bytes landed. Also, Upload stubs (commandName "Load", `WorkspaceUploadStructure.planStubOps`) start Parsed with no children (`ChangeAmendment.markCreatedUnparsed` marks only "Parse"). |

## 3. Client edits (unbased workspace)
- Stale or empty client list in a Replace cannot erase server children: `ChangeAmendment.tryAmendReplace` -> `ChildListMerge.acceptBoth`
  removes only anchor items missing from the posted list; an empty anchor removes nothing. A filled client view submitted as a Replace does not make the loss real.
- Real client removals (Delete, Move/drag, Paste over, Undo/Redo of an add) are possible and would carry authority Browser and a
  user command name. Q14 separates them from authority "Parse" reconcile removals; Q15 pairs each removal with the Load order before it.
- No boot, migration or Workspaces-list rebuild edits child lists: `initSchema` only DDL and kind fixes.
  Save Neither (`runSaveAfterPersist`) only persists and maybe commits; it doesn't reconcile. Its persist can create DataDir/<name>/.amb,
  and a later Load then reconciles against a folder holding only `.amb` -> same trash result.

## 4. Other git-side paths checked
| Path | Parsed+[]? | Partial because |
|---|---|---|
| Save `focusCanBeParsed`/`persistFocus` on File or Directory focus | Yes: flips Unparsed->Parsed without parsing; File persist writes empty content | Only the Save focus (issue 07). Persist never deletes disk files. |
| git pull reconcile (`LazyLoadReconciliationReport.planReceivedFiles`) | No for files (stubs and Modified marked Unparsed). A Modified `.amb` is applied as the directory's list (`parseDirInfoIfPresent`) then NodeParsed, so a stale `.amb` shortens the list. | Only paths in that pull's diff; per-path failures (kind conflict, "cannot modify an unparsed document") are skipped and only logged. |
| Chunked post (`GraphOnlyChangeChunks.split`, 80 ops; `GraphOnlyChangePost.postChunks`) | Partial apply: earlier chunks stay if a later one fails; ParseFailed for parsedDirIds, no rollback | Large pulls or reconciles stop partway |
| Boot rebuild | No: graph loads from DB rows; no disk reparse | — |
| ParseThread `alreadyParsed`, `requeueOnUnparsed=false` | Keeps filled nodes filled until an explicit Load | — |

## 5. Server commits Nov 19–23 (server_commits_nov19_23_filtered.txt)
| Commit | Time (EST) | Loss |
|---|---|---|
| ambit 3a1a0aa8 gambol: git Save | 2026-11-21 16:37 | `plan/command-line-actor/issues/07-…md` -> 0 bytes (52 lines) |
| life e31beb60 "edits" (manual, Ambit) | 2026-11-20 10:05 | root `.amb` lost `prompts` (and its self-entry); 18 root + 10 contacts ids re-minted |
| ambit a4e17e56 / life 62ec2d0 merges | 11-21 13:36 / 11-20 09:57 | none vs upstream parent (took upstream cleanly) |
| (earlier) life fe87092 daily autosave | 2026-10-16 | `AGENTS/README.md` deleted (case collision) |
No other emptied files and no other `.amb` lost entries.

## 6. Root cause (revised)
The query results changed this section. Section 9 holds the verdicts: reconcile is not seen in the log, Run is ruled out, and Save on an Unparsed focus is the only confirmed loss.

Main (Run ranked 2nd, see sections 8 and 9): Load -> reconcile of a Workspace/Directory against a disk folder that is missing (unbased workspace, folders moved by the
unreconciled manual merge, Upload stubs with no folder) or differs in case. The empty listing moves all File/Directory children to TRASH
and marks the parent Parsed -> filled. Secondary: Save on an Unparsed focus (issue 07); Upload stubs created Parsed (life root).

## 7. Recovery plan (nothing executed)
| # | Step | Risk | Go-ahead |
|---|---|---|---|
| 0 | No Load/Save/Upload on the affected workspaces, especially the unbased one (each Load repeats the trash move) | none | Alan |
| 1 | Run Q3, Q14, Q15, Q16, Q17, Q18 to list removal events and where each subtree went | none | Alan runs |
| 2 | Move the TRASH subtrees back to their parents in original order: one Replace per parent restoring `oldChildren` from the Q14 event, plus a TRASH Replace removing them. Ids, children and Refs are preserved. Do this as one reviewed change, not via Undo. | medium | Alan + cloud-agent tool |
| 2b | If Q18 shows Run removals: those children are orphaned, not in TRASH. Re-attach them by restoring that event's Replace `oldChildren` (the nodes are still in `nodes`, and Q7 lists them). Remove the AI output only after review | medium | Alan |
| 3 | Git workspace: before any Load, run a full reconcile of the manual merge (or reset the tracked head so the actor diffs 45397f77..HEAD) so renamed folders move instead of being emptied | medium | Alan |
| 4 | Issue 07: restore file from b3b612d5 to staging and the server tree, then Load | low | Alan |
| 5 | life: restore `AGENTS/README.md` (fe87092^), re-link `prompts`, decide on re-minted root nodes (old ids in TRASH/orphaned, Q4) | low–med | Alan |
| 6 | Code tickets: `discoverInDirectory` must return Error for a missing folder, and reconcile must skip graph-only (unbased) workspaces; Save must parse or refuse Unparsed focus; Upload Directory stubs start Unparsed; case-sensitive name match; manual merges need a reconcile hook; chunked parse posts need all-or-nothing or resume | — | Alan |

## 8. Run / command-line actor (Alan's theory)
**The command-line actor does not exist yet.** It is only a plan: b3b612d5, PR #633, Nov 21 12:40 EST, docs and tickets only.
`CommandRequest.tryStart` accepts only `?test` and `?ai`. Any other `?name` gets "unknown actor" and changes nothing.
A `>` line is the old Amble Run, `AmbleRun.legacyRun`, which is a search that adds Refs.

Run end to end (src/Client/Commands.fs `execRunOp`, the target is always `focusedNodeId committed.graph sel`):
| Branch | Chosen by | Op on target | Old children go to |
|---|---|---|---|
| Query (`=` in focus text) | `CommandRequest.tryQueryStart`: focus must contain `=` | server query actor, Replace on focus | orphaned |
| Amble `=` scan-stop / `name = expr` / `>` line | `isAmbleScanStop` + `AmbleRun.shouldExec`. This requires the FOCUS itself to be a statement or a `>` line | `execAmbleRunOp`: `deleteChildSpan` (all focus children, "Delete") then `runAmbleOp` -> `ExprRun.replaceChildren` / `AmbleRun.replaceAllChildrenOp` Replace(focus, …) | TRASH (delete step) |
| `?ai` / `?test` actor | `actorNodeOnOwnerPath`: the first `?`/`=` owner from focus up to zoom, inclusive. **The focus can be any node under the `?ai` line.** | `ActorOrderFromStart` focusId = `start.focusId`. RunAgentActor `postAdd`/`nextChildren`: the first add gives Replace(focus, current, [edge]). TextReady `FocusChildrenReplace.plan`: an empty reply gives Replace(focus, old, []) | orphaned, with no TRASH op |

Wrong-target check:
- I found no wrong-target bug in the code.
- The target is the start focus captured at the keypress. The start also records the definition node, `commandId`, separately.
- `FocusXmlStream` parents are only the focus or newly minted ids, so the AI output cannot address an existing node.
- `AmbleEval` RefSpec nodes come from the same graph, so they always become Refs. Nothing is re-created or stolen.
- The "wrong node" effect is possible **by design**:
  - Pressing Run with the cursor on a DESCENDANT of a `?ai` line runs the AI with that descendant as focus.
  - That erases the descendant's children, and an empty or whitespace reply leaves it empty (filled glyph).
- A trap for anyone reading the event log: an `actorOrder` event's JSON `focusId` is actually `actorNodeId` (`EventJson.actorOrderFields`), so it names the definition node, not the target.

Git log for the Run files (Commands.fs, CommandRequest.fs, AmbleRun.fs, ExprRun.fs, FocusXmlStream.fs, RunAgentActor.fs, ActorOrderFromStart.fs, SearchActor.fs), Nov 15–21:
- **No commits in that window.** The most recent changes are all Nov 13 or earlier.
- None of the changes below altered how the target is chosen. The real choice of target was made in #573 (Nov 10).

| Commit | PR | Date (EST) | What changed |
|---|---|---|---|
| 80cad19c | #619 | 11-13 16:48 | ActorStopped notice (plumbing) |
| 9c9e1aac, 6c9ada45 | #618, #616 | 11-13 | server search actor |
| 4273ef22 | #617 | 11-13 15:11 | ActorResult (plumbing) |
| 9e1ec14b | #609 | 11-13 12:41 | Commands.fs: Save routing, not Run |
| 264a02cb | #608 | 11-13 10:26 | limits the AI extract |
| 8a64e2bb | #605 | 11-12 20:41 | reject unknown Run commands before the queue |
| f8b26535 | #579 | 11-10 15:53 | query command start |
| a66cdded, b19181a7 | #621, #628 | 11-15 | remove CoreMsg.ActorStop (server core plumbing, no target logic) |

How Run would look in the DB (Q18):
- An authority-Actor or Exec/Delete removal.
- `target_is_start_focus` = true.
- The removed children are **orphaned** (Actor) or in TRASH with a "Delete" right before an Exec Replace (Amble).
- A start event exists, and its `run_definition_text` starts with `?ai`.

How the reconcile path looks instead (Q14/Q15):
- Authority/command "Parse".
- A `load` order just before it.
- File/Directory children moved to TRASH, with Normal children kept.

## 9. Ranking (checked against the query results)

Sources: [[results/results.txt]] (run 2026-11-24, Q0–Q18, log to event 27784) and [[results/results-2026-12-08.txt]] (rerun, Q0–Q10 only, log to event 29375). [[results/README.md]] maps each result set to its query. Ranks keep their numbers because tickets 03 and 05 cite them. The Verdict column is the new part.

| Rank | Path | Verdict | Evidence |
|---|---|---|---|
| 1 | Load → reconcile against a missing or case-mismatched folder (section 2) | Not seen in the log. The code path stays, so [03 — Guard DirectoryReconcile against a missing folder](../issues/03-reconcile-missing-folder-guard.md) is hardening | Q14, Q9, Q17, Q3, Q16 |
| 2 | Run on the affected node itself | Ruled out | Q18, Q7, Q8 |
| 3 | Save on an Unparsed focus | Confirmed. It is the only real loss | Q8, Q16, Q6 |
| 4 | Upload stubs created Parsed | Not seen in W1 and W2. One open lead (see "Open" below) | Q10, Q5, Q6 |
| 5 | Chunked partial apply | Failures seen, no list emptied | Q8 |
| 6 | Run hitting a node other than its focus | Ruled out | Q18 |

### Coverage (Q0)

The log holds events 21595 (2026-10-02 09:18 EDT) to 27784 (2026-11-22 11:57 EST) in the first run, and to 29375 (2026-12-08 18:13 EST) in the rerun. So it covers both windows: W1 is events 26198–26322 (125 events) and W2 is events 26678–27671 (994 events). The log was not reset.

### Rank 1: reconcile — not seen

- **Four Loads started in W1 and W2, and none removed a child.** Q13 and Q8 show a `github-load` start on life at event 26202 and another at event 26251, one on ambit at event 26886, and an Actor Load of ambit at event 27365 (after the `github-save` on issue 07 at event 27360). The first and third failed with "change processing timed out" (events 26217 and 26929) and applied nothing. The life Load at event 26252 gave a Parse change (event 26255) that grew life from 19 to 20 children. The ambit Load at event 27365 gave a Parse change (event 27367) that grew ambit from 27 to 31. So the unreconciled Nov 21 manual merge did not empty ambit.
- **No reconcile removed a Workspace, Directory, or File child.** Q14 lists every removal from a Workspace, the Workspaces node, TRASH, and the issue 07 parent: 14 events, all authority Browser (Indent, Outdent, Delete, and one Undo). None is authority Parse. Q17 lists every child removed from a Workspace: 12 events, all Browser. Each removed child is an unnamed Normal node, and one of them no longer exists.
- **One Parse change shrank a list in W1 and W2.** Q9 event 26225 took a node with an empty name from 9 children to 0 and moved those 9 to TRASH. It is the re-parse of life `AGENTS.md` (nodeParsing event 26224, nodeParsed event 26226). A File or Directory is never nameless, so this is an outline edit inside a file, not a folder listing. The other 14 Parse changes that start from a non-empty list only grow it.
- **TRASH holds no reconcile-trashed Directory from W1 or W2.** Q3 shows 200 of 601 entries (626 in the rerun). Four are not Normal nodes: `adam-castle-wetech.md`, `skills`, `prompts`, and `logs`. They are dated July to September 2026, and each kept its children.
- **No Directory or Workspace is a "filled circle" hit.** Q16 returns five hit nodes. All five are Files: issue 07, three `.gitkeep` files, and `novatek.md`.
- **Q15 proves nothing.** It pairs each removal with any Load, startActor, or actorOrder within 50 events before it, whatever node that order named. Every Q14 removal is a Browser edit regardless of its pairing.
- **The Nov 15 and Nov 22 `church` rows are unexplained.** Q15 lists two removals from the directory `church` (events 25139 and 27695). Q14 does not watch that parent, and Q18 does not list either event, so neither is an actor post or a Delete, Exec, or Run command. The results do not name the command.

### Rank 2 and rank 6: Run — ruled out

- Q18 lists 24 removals. All are authority Browser and command Delete. None has an Actor authority, and `removed_orphaned` is 0 in all 24. `removed_in_trash` is 1 in 21 of them and 0 in the three from Nov 5.
- Only those three Nov 5 rows (events 25061, 25066, and 25067: two Deletes and an Undo) have a startActor within 200 events before them. Its start focus is ROOT, and `target_is_start_focus` is false. They are not a Run.
- Q13 shows an `ai` actor start in W2 (event 27406, 16:40:51 EST). No Q18 row follows it.
- Q8 shows 80 Actor change orders in W1 and W2. None removed a child, because Q18 would list it.
- Q7 returns no orphan in either run. A Run removal leaves orphans (section 8).

### Rank 3: Save on an Unparsed node — confirmed

Q8 events 27360 to 27364 on issue 07 (`60b56102-56a8-4fda-9da1-21f345235e3c`), 2026-11-21 16:37:41 EST: an actorOrder from the Browser, then nodeUnpersisted, then nodeParsed with no nodeParsing and no Parse change before it, then nodePersisting, then nodePersisted. That is `persistFocus` flipping an Unparsed File to Parsed without reading disk and writing empty content. A later Parse change (events 27373 to 27375) re-parsed the node. Q16 and Q6 both list issue 07 as Parsed with no children.

### Rank 4: Upload stubs — not seen in W1 and W2

- Q10 returns 82 NewSpecialNode ops in W1 and W2. All 82 have command Parse. None has command Load, which is what an Upload stub carries.
- Q5: none of the 19 new life root ids is Parsed with no children. The four with no children are Unparsed, which draws a slashed hollow glyph.
- Q4: all 20 old life root ids are gone from `nodes`. No event in W1 or W2 names them (Q12), so they were not trashed or orphaned in those windows. Where they went is outside the log.

### Rank 5: chunked partial apply — failures, no wipe

Two Loads failed with "change processing timed out". On life (Nov 20), Q8 events 26212 to 26216 are five parseFailed notices at 09:58:45 EST, then an actorStopped with result failed (event 26217). On ambit (Nov 21), the `github-load` started at 13:36:03 EST ends in an actorStopped with result failed at 13:45:13 (event 26929), with no Parse change at all. No result set names the five life nodes, so their state now is unknown. No list was emptied.

### Rerun on 2026-12-08 (Q0–Q10)

- Q0 and Q2: revision 29363. LAPS has 15 children (14 before), ambit 32 (31), life 23 (20). No Workspace was emptied.
- Q3: TRASH grew from 601 to 626. The 25 new entries are all unnamed Normal nodes with 0 to 2 children, dated Nov 30 to Dec 7.
- Q5: the directory `positioning` is now Unparsed with 31 children. It was Parsed with 30.
- Q6: 9 nodes against 8. The new one is `bentley`, a Directory under `companies`, last updated 2026-10-12 17:29:59 EDT. It is now Parsed with no children, and the first run did not list it.

### Open

- **`bentley` is a possible rank 4 or rank 1 case.** Q6 shows it Parsed and empty now, but no result set shows what made it so. Q11 through Q18 have not run against events 27785 to 29375.
- **Q11 needs `\set issue07 '60b56102-56a8-4fda-9da1-21f345235e3c'` before it runs**, or it stops the rest of the run.
- **Q6 also lists** ambit `AGENTS.md` (last updated Sep 27), `x` (a Workspace, empty since 2026-08-10), and five files last updated Jul 25: `2026-05-19.md`, three `.gitkeep` files, and `novatek.md`. None changed in W1 or W2. Only the disk can say whether those files are empty.
