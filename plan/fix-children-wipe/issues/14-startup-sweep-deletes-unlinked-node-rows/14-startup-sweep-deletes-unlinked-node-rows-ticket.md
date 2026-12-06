# 14 — Startup sweep deletes unlinked node rows
**Status**: defined
One job: Alan names the cause that deletes unlinked node rows at startup. The production error log since 2026-12-01 is the reason. That confirmation belongs with the Goal in [Fix children wipe](../../project.md).

Type: investigation
Blockers: none

## Inputs

### Working

#### Sweep

[ ] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` runs `DatabaseProjection.startupSweepPatch` through `DatabaseProjection.maintenanceCommand` into `DatabaseProjection.executeMaintenance`.
[ ] `DbAgent.liveStartupSweep` takes a `Graph` and ignores that argument.
[ ] `DatabaseProjection.startupSweepPatch` in `src/Server/DatabaseProjection.fs` sets `protectedNodeIds` from `canonicalNodeIds`: `Graph.rootId`, `Graph.trashId`, `Graph.workspacesId`, and `Graph.systemId`.
[ ] `DatabaseProjection.executeMaintenance` reads `root_id` from `graph` where `singleton = 1`, then reads `nodes`, then reads `node_children`, inside one transaction.
[ ] `ProjectionOwnershipRepair.plan` in `src/Shared/ProjectionOwnershipRepair.fs` calls `ProjectionOwnershipRepair.reachableFrom` on that `root_id` and the `node_children` rows.
[ ] `ProjectionOwnershipRepair.reachableFrom` walks every `node_children` edge from that root.
[ ] `ProjectionOwnershipRepair.plan` puts a `nodes` id in `deleteNodeIds` when the id is outside that walk and outside `protectedNodeIds`.
[ ] `DatabaseProjection.applyDeletes` runs `DELETE FROM nodes` for `deleteNodeIds`.
[ ] `ProjectionOwnershipRepair.plan` also runs `repairSurvivors` on the rows the walk keeps. That repair can insert canonical nodes and children.
[ ] `DbAgent.liveStartupSweep` logs the plan through `ErrorLog.appendProjectionRepair` in `src/Server/ErrorLog.fs`. The kind is `PROJECTION-REPAIR`. The count is `deletedCount`.

#### Incremental projection

[ ] `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `DatabaseProjection.plan`, then `DatabaseProjection.persistWithTx` on `DatabaseProjection.commands`, then commits that transaction.
[ ] `DatabaseProjection.commands` emits `UpsertNodes`, `DeleteChildren`, `InsertChildren`, and `UpsertGraph`.
[ ] The selective `DELETE FROM nodes` in `src/` is `DatabaseProjection.applyDeletes` during `executeMaintenance`. A full rebuild uses `TRUNCATE` in `Database.replaceGraphProjectionWithTx`.

#### Unlinks

[ ] `Op.invertAll` in `src/Shared/History.fs` drops `Op.NewNode` and `Op.NewSpecialNode`. The inverse list keeps an inverted `Op.Replace`.
[ ] `ViewModelDeleteOps.planDeleteOps` in `src/Shared/ViewModelDeleteOps.fs` calls `buildHardDeleteOps` for a hard delete in trash. `buildHardDeleteOps` emits `Op.Replace` removals.
[ ] `ViewModelDeleteOps.buildTrashOp` appends the node under `Graph.trashId`. That edge keeps the node inside `reachableFrom`.
[ ] `DocumentColdParse.planOpsFromGraphs` in `src/Shared/documents/DocumentColdParse.fs` emits `Op.Replace` from `replaceOps` when a parent child list changes.
[ ] `DocumentColdParse.planOpsFromGraphs` also calls `ViewModelDeleteOps.planDeleteDroppedOwnedMany` for unmatched owned children.
[ ] A child that loses its last `node_children` edge keeps its `nodes` row. The next `liveStartupSweep` deletes that row.

#### Commit order

[ ] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` calls `persist` before `store`.
[ ] `persist` calls `applyEvent`. That path is `DbAgent.processPostEvents` through `finishAppliedPostChange` and `commitPostChange` to `persistGraphProjection`.
[ ] `store` calls `appendNew`, which calls `appendEvent`. `DbAgent.appendPersistedEvent` calls `Database.appendEvent`.
[ ] `persistGraphProjection` commits its own connection. `Database.appendEvent` opens a second connection. The two writes share no transaction.

#### File rebuild

[ ] `DatabaseSetup.validateAmbNetworkAgainstDb` in `src/Server/DatabaseSetup.fs` calls `Database.rebuildFromDocumentFiles` when `compareDocuments` reports a mismatch.
[ ] `DatabaseSetup.logOutlineMismatch` then calls `ErrorLog.appendOutlineMismatch`. The kind is `OUTLINE-MISMATCH`.
[ ] `DatabaseSetup.bootstrapFromFileIfEmpty` calls `Database.rebuildFromDocumentFiles` when `Database.isEmpty` is true.
[ ] `Database.rebuildFromDocumentFiles` in `src/Server/Database.fs` truncates `nodes` and `node_children`, then `replaceGraphProjectionWithTx` inserts `GraphProjection.nodeRowsFromGraph` and `GraphProjection.childRowsFromGraph`.
[ ] `GraphBuild.addDetachedNode` in `src/Shared/GraphBuild.fs` adds a node with an empty child list and no parent edge. `Graph.addDetachedNode` calls it. That node becomes a `nodes` row with no `node_children` path.

#### Startup replay

[ ] `DbAgentHistory.decodeRows` in `src/Server/Core/DbAgentHistory.fs` drops a payload `EventLogFile.decodeEvent` cannot decode. `DbAgentStartupLog.writeDecodeDrops` logs `EVENT-DECODE-DROP`.
[ ] `EventLog.recoverOnInvalid` in `src/Shared/EventLog.fs` advances the in-memory graph past `ApplyResult.Invalid`.
[ ] `DbAgentHistory.reconcileStartup` loads the event suffix after the projection checkpoint and replays it through `DbAgentStartupLog.recoverLogging`.
[ ] `DbAgentHistory.clearWhenRecoverEmpties` can `DELETE FROM events`. That path writes no `nodes` row.
[ ] The sweep reads SQL `nodes` after that replay. The replay writes no `nodes` row, so the delete set stays the SQL orphan set.

#### Second writer

[ ] `DatabaseProjection.executeMaintenance` reads `nodes`, disposes that reader, then reads `node_children`, in one transaction from `BeginTransaction` with no isolation argument.
[ ] PostgreSQL's default for that transaction is read committed. A second committed writer can change `node_children` between those two reads.

#### Tests already present

[ ] `unreachable non-protected nodes are garbage collected` in `tests/Shared.Tests/ProjectionOwnershipRepairTests.fs` checks `deleteNodeIds` for an unreachable id.
[ ] `startup sweep patch protects canonical node ids` in `tests/Server.Tests/DatabaseProjectionTests.fs` checks the four protected ids.
[ ] `commands expose deterministic SQL and bind values` in `tests/Server.Tests/DatabaseProjectionTests.fs` checks `INSERT INTO nodes`, `DELETE FROM node_children`, `INSERT INTO node_children`, and `INSERT INTO graph`.
[ ] `startup sweep deletes unreachable rows without rewriting reachable projection` in `tests/Server.Tests/DatabaseProjectionContractTests.fs` checks `executeMaintenance` removes an orphan `nodes` row.
[ ] `DbAgent startup sweeps and trims unreachable persisted nodes before ready` in `tests/Server.Tests/DbAgentTests.fs` checks a detached SQL node is gone after `DbAgent` starts.
[ ] `Ev.inverseOps inverts EventBody ops and drops NewNode` in `tests/Shared.Tests/OpListApplyTests.fs` checks `Op.invertAll` drops `Op.NewNode`.
[ ] `planDeleteOps single item hard-delete from TRASH: item removed permanently` in `tests/Shared.Tests/DeleteOpsTests.fs` checks a hard delete is an `Op.Replace` removal.
[ ] `planDeleteOps single node MoveToTrash still works` in `tests/Shared.Tests/DeleteOpsTests.fs` checks the trash append.

#### Copy-from

[ ] `ProjectionOwnershipRepair.reachableFrom` is the walk that decides which `nodes` ids stay.
[ ] `DatabaseProjection.executeMaintenance` is the executor that applies `deleteNodeIds`.

### Evidence

[ ] Alan's production `<dataDir>/SYSTEM/errors.log` is from the build that was current last week.
[ ] Since 2026-12-01, about one start in four logs `PROJECTION-REPAIR` with `deleted=N` and `N` from 1 to 3.
[ ] Every other start logs `deleted=0`.
[ ] The node ids differ each time. One id is `ff1791e3-a6db-4b99-80cd-7057a9155956` on 2026-12-06.
[ ] Every start logs `EVENT-DECODE-DROP count=3286 firstEventId=21595 lastEventId=24880`. Alan says those legacy `change` bodies have no value.

### Causes

1. Unlink residue collected at the next start. An undo, a hard delete in trash, or a parse `Op.Replace` drops the last `node_children` edge and leaves the `nodes` row. The next `liveStartupSweep` deletes that row. This fits the evidence.
2. The projection was committed but the event append failed. `persistGraphProjection` commits, then `Database.appendEvent` writes on a second connection.
3. A file rebuild inserted detached nodes. `validateAmbNetworkAgainstDb` calls `Database.rebuildFromDocumentFiles` when the file outline and the database outline differ, then logs `OUTLINE-MISMATCH`. `bootstrapFromFileIfEmpty` calls that rebuild when the database is empty.
4. Legacy decode drops, `ApplyResult.Invalid` skips in `EventLog.recoverOnInvalid`, and the checkpoint suffix in `DbAgentHistory.reconcileStartup`. These paths replay in memory. A changing delete set comes from a `nodes` write.
5. A second writer committed between the `nodes` read and the `node_children` read inside `executeMaintenance`.

### Reference

[ ] Code trace for this ticket: [14 — Startup sweep deletes unlinked node rows, write-ticket scope](../../reports/14-startup-sweep-deletes-unlinked-node-rows-scope.md).

## Do not load

[ ] Files under `src/` stay as they are. This ticket confirms a cause.
[ ] Files under `tests/` stay as they are.
[ ] [Unlimited event history](../../spec.md) stays as it is.

## Query

Alan runs this query himself. It is a `SELECT` inside `BEGIN TRANSACTION READ ONLY`. The rows are the `nodes` the next start deletes.

```sql
WITH RECURSIVE reach AS (
  SELECT root_id AS id FROM graph WHERE singleton = 1
  UNION
  SELECT c.child_id FROM node_children c JOIN reach r ON c.parent_id = r.id
)
SELECT n.id, n.kind, n.name, left(n.text, 80), n.update_time
FROM nodes n
WHERE n.id NOT IN (SELECT id FROM reach);
```

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. When a scope report for the ticket already exists, apply this step only to the lines that Existing scope report in Cursor scope names.
2. [ ] Alan runs the query above and pastes the rows into a new file under `plan/fix-children-wipe/evidence/results/`.
3. [ ] For each id, Alan searches `events.payload` for that id and reads the last decodable hit.
4. [ ] The last decodable hit names cause 1, Unlink residue collected at the next start, when that hit is one of these:
   - an inverse `Op.Replace`
   - a hard-delete `Op.Replace`
   - a parse `Op.Replace`
5. [ ] An id in no payload, together with an `OUTLINE-MISMATCH` line in the production `errors.log` before that start, names cause 3, A file rebuild inserted detached nodes.
6. [ ] An id in no payload, or `graph.revision` with no matching `events.event_id`, and no `OUTLINE-MISMATCH` line before that start, names cause 2, The projection was committed but the event append failed.
7. [ ] A last decodable hit that still links the id under a reachable parent names cause 5, A second writer committed between the sweep's two reads.
8. [ ] Cause 4, Legacy drops, Invalid skips, or the checkpoint, stays unused. Those paths write no `nodes` row.
9. [ ] Alan writes the cause name in the results file from step 2.

## Outputs

[ ] The results file from Process step 2 holds the query rows, the payload findings, and the named cause.

## Stop when

[ ] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the next step edits a file under `src/` or `tests/`.
[ ] Stop when the statement is outside a `SELECT` in a read-only transaction.
[ ] Stop when the rows match none of the five causes. Name the rows and ask.

## Check

[ ] The results file names one cause from Causes.
[ ] This ticket names no test. `scripts/agent-test.sh` stays unused.
[ ] Rewrite `14-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
