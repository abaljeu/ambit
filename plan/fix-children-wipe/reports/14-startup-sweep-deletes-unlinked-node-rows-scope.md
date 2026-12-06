# [14 — Startup sweep deletes unlinked node rows](../issues/14-startup-sweep-deletes-unlinked-node-rows/14-startup-sweep-deletes-unlinked-node-rows-ticket.md) — write-ticket scope

### Signatures

[ ] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` has type `string option -> string -> Graph -> Result<DatabaseProjection.ProjectionMaintenanceResult, string>` and ignores the `Graph` argument.
[ ] `DatabaseProjection.startupSweepPatch` in `src/Server/DatabaseProjection.fs` has type `ProjectionMaintenancePatch` and sets `protectedNodeIds` from `canonicalNodeIds`.
[ ] `DatabaseProjection.maintenanceCommand` in `src/Server/DatabaseProjection.fs` has type `ProjectionMaintenancePatch -> ProjectionMaintenanceCommand` and always returns `SweepUnreachable`.
[ ] `DatabaseProjection.executeMaintenance` in `src/Server/DatabaseProjection.fs` has type `string -> ProjectionMaintenanceCommand -> Task<Result<ProjectionMaintenanceResult, string>>`.
[ ] `DatabaseProjection.commands` in `src/Server/DatabaseProjection.fs` has type `ProjectionPatch -> ProjectionCommand list`.
[ ] `DatabaseProjection.plan` in `src/Server/DatabaseProjection.fs` has type `Graph -> EventId -> Ev list -> ProjectionPatch`.
[ ] `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` has type `LoadedPersist -> GraphAtEvent -> Ev list -> Result<unit, string>`.
[ ] `ProjectionOwnershipRepair.plan` in `src/Shared/ProjectionOwnershipRepair.fs` has type `Guid -> Guid list -> NodeRow list -> ChildRow list -> Result<Plan, string>`.
[ ] `ProjectionOwnershipRepair.reachableFrom` in `src/Shared/ProjectionOwnershipRepair.fs` has type `Guid -> ChildRow list -> Set<Guid>` and returns the BFS reachability set.
[ ] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` has type `Context -> Caller -> Ev -> Result<Ev * CoreChangesAccepted option, string>`.
[ ] `Database.appendEvent` in `src/Server/Database.fs` has type `string -> int -> Guid -> string -> Task`.
[ ] `Database.rebuildFromDocumentFiles` in `src/Server/Database.fs` has type `string -> GraphAtEvent -> Task`.
[ ] `DatabaseSetup.validateAmbNetworkAgainstDb` in `src/Server/DatabaseSetup.fs` has type `string -> string -> DbStatus`.
[ ] `EventLog.recoverOnInvalid` in `src/Shared/EventLog.fs` has type `(EventId -> string -> unit) -> GraphAtEvent -> EventLog -> GraphAtEvent * EventLog`.
[ ] `DbAgentHistory.reconcileStartup` in `src/Server/Core/DbAgentHistory.fs` has type `string -> string option -> GraphAtEvent -> GraphAtEvent * EventLog`.
[ ] `History.Op.invertAll` in `src/Shared/History.fs` has type `Op list -> Op list`.
[ ] `ViewModelDeleteOps.planDeleteOps` in `src/Shared/ViewModelDeleteOps.fs` has type `Graph -> SiteNodeRange -> ClassifiedDelete list -> Op list`.
[ ] `DocumentColdParse.planOpsFromGraphs` in `src/Shared/documents/DocumentColdParse.fs` plans cold-parse `Op.Replace` and delete ops from before and after graphs.

### Match sites

[ ] `DbAgent.createLoaded` in `src/Server/Core/DbAgent.fs` calls `loadReconciled` then binds `until = Some (startupPrelude loaded runStartupSweep)`.
[ ] `DbAgent.startupPrelude` in `src/Server/Core/DbAgent.fs` calls `runStartupSweep loaded.state.Value.graph`.
[ ] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` pipes `DatabaseProjection.startupSweepPatch` through `DatabaseProjection.maintenanceCommand` into `DatabaseProjection.executeMaintenance connectionString`.
[ ] `DatabaseProjection.executeMaintenance` in `src/Server/DatabaseProjection.fs` reads `root_id` from `graph`, reads all `nodes` rows, reads all `node_children` rows, then calls `ProjectionOwnershipRepair.plan rootId protectedIds nodes children`.
[ ] `DatabaseProjection.executeMaintenance` in `src/Server/DatabaseProjection.fs` applies a non–no-op plan through private `applyPlan`, which calls private `applyDeletes` for `plan.deleteNodeIds`.
[ ] `DbAgent.applyMaintenance` in `src/Server/Core/DbAgent.fs` reloads the SQL projection when `ProjectionMaintenanceResult.requiresReload` is true after the sweep.
[ ] `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` calls `DatabaseProjection.plan`, then `DatabaseProjection.persistWithTx`, which calls `DatabaseProjection.executeWithTx` over `DatabaseProjection.commands`.
[ ] `DbAgent.commitPostChange` in `src/Server/Core/DbAgent.fs` calls `persistGraphProjection` before updating `loaded.state`.
[ ] `DbAgent.coreMailboxAccess` in `src/Server/Core/DbAgent.fs` binds `applyEvent` to `processPostEvents`, which ends in `commitPostChange` for new event ids.
[ ] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` calls private `persist` then private `store` on success.
[ ] `CoreEventDispatch.persist` in `src/Server/Core/CoreEventDispatch.fs` calls `context.persist.applyEvent completed skipFile`.
[ ] `CoreEventDispatch.store` in `src/Server/Core/CoreEventDispatch.fs` calls private `commit`, which calls private `appendNew`, which calls `context.persist.appendEvent`.
[ ] `DbAgent.appendPersistedEvent` in `src/Server/Core/DbAgent.fs` calls `Database.appendEvent` on a fresh connection without sharing the projection transaction.
[ ] `DatabaseSetup.validateAmbNetworkAgainstDb` in `src/Server/DatabaseSetup.fs` calls `Database.rebuildFromDocumentFiles` when `compareDocuments` does not match before rebuild.
[ ] `DatabaseSetup.bootstrapFromFileIfEmpty` in `src/Server/DatabaseSetup.fs` calls `Database.rebuildFromDocumentFiles` when `Database.isEmpty` is true.
[ ] `DatabaseSetup.logOutlineMismatch` in `src/Server/DatabaseSetup.fs` calls `ErrorLog.appendOutlineMismatch`, which logs kind `OUTLINE-MISMATCH`.
[ ] `DbAgent.loadReconciled` in `src/Server/Core/DbAgent.fs` calls `DbAgentHistory.reconcileStartup`.
[ ] `DbAgentHistory.reconcileStartup` in `src/Server/Core/DbAgentHistory.fs` builds a suffix log in private `suffixLog`, then calls `DbAgentStartupLog.recoverLogging`.
[ ] `DbAgentHistory.decodeRows` in `src/Server/Core/DbAgentHistory.fs` skips decode errors via `DbAgentStartupLog.noteStartupDrop` and `DbAgentStartupLog.writeDecodeDrops` with kind `EVENT-DECODE-DROP`.
[ ] `DbAgentStartupLog.recoverLogging` in `src/Server/Core/DbAgentStartupLog.fs` calls `EventLog.recoverOnInvalid` and may log kind `RECOVER-INVALID`.
[ ] `History.Ev.inverseOps` in `src/Shared/History.fs` maps `Ev.ops` through `Op.invertAll` for Undo and Redo fill.
[ ] `ViewModelDeleteOps.planDeleteOps` in `src/Shared/ViewModelDeleteOps.fs` calls private `buildTrashOp` for `MoveToTrash` and private `buildHardDeleteOps` for `HardDeleteSubtreeInTrash`.
[ ] `DocumentColdParse.planOpsFromGraphs` in `src/Shared/documents/DocumentColdParse.fs` calls private `replaceOps` and `ViewModelDeleteOps.planDeleteDroppedOwnedMany` for dropped owned children.

### Existing tests

[ ] `unreachable non-protected nodes are garbage collected` in `tests/Shared.Tests/ProjectionOwnershipRepairTests.fs` asserts `ProjectionOwnershipRepair.plan` puts unreachable non-canonical ids in `deleteNodeIds`.
[ ] `startup sweep patch protects canonical node ids` in `tests/Server.Tests/DatabaseProjectionTests.fs` asserts `DatabaseProjection.startupSweepPatch.protectedNodeIds` equals root, trash, workspaces, and system ids.
[ ] `commands expose deterministic SQL and bind values` in `tests/Server.Tests/DatabaseProjectionTests.fs` asserts `DatabaseProjection.commands` emits `INSERT INTO nodes`, `DELETE FROM node_children`, `INSERT INTO node_children`, and `INSERT INTO graph`, with no `DELETE FROM nodes`.
[ ] `startup sweep deletes unreachable rows without rewriting reachable projection` in `tests/Server.Tests/DatabaseProjectionContractTests.fs` calls `DatabaseProjection.executeMaintenance` and asserts orphan `nodes` rows disappear while reachable row `xmin` stays unchanged.
[ ] `DbAgent startup sweeps and trims unreachable persisted nodes before ready` in `tests/Server.Tests/DbAgentTests.fs` seeds a detached node in SQL, starts `DbAgent`, and asserts the orphan id is gone from graph and `nodes`.
[ ] `Ev.inverseOps inverts EventBody ops and drops NewNode` in `tests/Shared.Tests/OpListApplyTests.fs` asserts `Op.invertAll` removes `Op.NewNode` from inverse ops.
[ ] `planDeleteOps single item hard-delete from TRASH: item removed permanently` in `tests/Shared.Tests/DeleteOpsTests.fs` asserts hard delete plans `Op.Replace` removals without a node-delete op.
[ ] `planDeleteOps single node MoveToTrash still works` in `tests/Shared.Tests/DeleteOpsTests.fs` asserts move-to-trash plans a TRASH append so the node stays owned under trash.
[ ] No test in `tests/` asserts `CoreEventDispatch.persistNew` commits SQL projection before `Database.appendEvent` on separate connections.
[ ] No test in `tests/` asserts a parse `DocumentColdParse.planOpsFromGraphs` path leaves an orphan `nodes` row until startup sweep.
[ ] No test in `tests/` names `Database.rebuildFromDocumentFiles` together with startup sweep delete sets.

### Copy-from

[ ] `ProjectionOwnershipRepair.reachableFrom` in `src/Shared/ProjectionOwnershipRepair.fs` is the reachability walk the sweep planner uses to decide live ids from `node_children`.
[ ] `DatabaseProjection.executeMaintenance` in `src/Server/DatabaseProjection.fs` is the maintenance executor that runs `ProjectionOwnershipRepair.plan` and applies `DELETE FROM nodes` through private `applyDeletes`.

### write-ticket

[ ] Source files this slice would change: none. This ticket confirms a cause. It changes no source.
[ ] Tests this slice would add or change: none.
[ ] Claim 1 is confirmed: `DbAgent.liveStartupSweep` runs `DatabaseProjection.startupSweepPatch` through `DatabaseProjection.executeMaintenance`.
[ ] Claim 2 is confirmed with nuance: `ProjectionOwnershipRepair.plan` deletes unreachable `nodes` ids using SQL snapshots only; protected ids are canonical root, trash, workspaces, and system; the planner also repairs ownership and ordinals in the same plan.
[ ] Claim 3 is confirmed with nuance: `DatabaseProjection.commands` never deletes `nodes` rows; undo drops `Op.NewNode` and `Op.NewSpecialNode` from `Op.invertAll`; hard delete and parse replace unlink via `Op.Replace`; move-to-trash keeps reachability under trash.
[ ] Claim 4 is confirmed: `CoreEventDispatch.persistNew` runs projection persist through `applyEvent` before `store` calls `appendEvent`, with separate database connections.
[ ] Claim 5 is confirmed: `DatabaseSetup.validateAmbNetworkAgainstDb` triggers `Database.rebuildFromDocumentFiles` on outline mismatch; rebuild truncates and reinserts projection rows from file graph state.
[ ] Claim 6 is confirmed: decode drops, Invalid recover skips, and checkpoint suffix replay do not write the `nodes` table during `DbAgentHistory.reconcileStartup`.
[ ] Ranked cause unlink residue at next start is consistent with code: incremental persist leaves orphan `nodes` rows until `liveStartupSweep` deletes unreachable ids.
[ ] Ranked cause projection committed but event append failed is consistent with code: `persistGraphProjection` commits in its own transaction before `Database.appendEvent`.
[ ] Ranked cause file rebuild inserts detached nodes is consistent with code: `Graph.addDetachedNode` nodes in file state become `nodes` rows without `node_children` links to reachable parents unless the file graph wires them.
[ ] Ranked cause legacy drops, Invalid skips, and checkpoint do not expand the sweep delete set directly: they adjust in-memory replay only at startup.
[ ] Ranked cause second writer between sweep reads is possible: `executeMaintenance` issues two SELECT statements in one transaction under default read-committed isolation.

### Trace check

[ ] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` evaluates `DatabaseProjection.startupSweepPatch |> DatabaseProjection.maintenanceCommand |> DatabaseProjection.executeMaintenance connectionString` inside `Async.RunSynchronously`.
[ ] `DbAgent.liveStartupSweep` in `src/Server/Core/DbAgent.fs` takes a `Graph` argument named `_` and never passes in-memory graph state into the planner.
[ ] `DatabaseProjection.startupSweepPatch` in `src/Server/DatabaseProjection.fs` sets `protectedNodeIds` to `[ Graph.rootId; Graph.trashId; Graph.workspacesId; Graph.systemId ]` mapped to `Guid` values through private `canonicalNodeIds`.
[ ] `DatabaseProjection.executeMaintenance` in `src/Server/DatabaseProjection.fs` loads `rootId` from `SELECT root_id FROM graph WHERE singleton = 1` before planning.
[ ] `ProjectionOwnershipRepair.reachableFrom` in `src/Shared/ProjectionOwnershipRepair.fs` BFS-walks adjacency built from all `node_children` rows starting at that `rootId`.
[ ] `ProjectionOwnershipRepair.plan` in `src/Shared/ProjectionOwnershipRepair.fs` sets `deleteIds` to node ids in the SQL `nodes` set that are neither in `reachableFrom rootId children` nor in `protectedNodeIds`.
[ ] `ProjectionOwnershipRepair.plan` in `src/Shared/ProjectionOwnershipRepair.fs` takes only `nodes` and `children` lists from SQL reads; it does not accept the replayed `GraphAtEvent` from `DbAgentHistory.reconcileStartup`.
[ ] `ProjectionOwnershipRepair.plan` in `src/Shared/ProjectionOwnershipRepair.fs` runs `repairSurvivors` on survivor rows derived from SQL data, which may insert canonical nodes and children even when deletes are empty.
[ ] `DatabaseProjection.commands` in `src/Server/DatabaseProjection.fs` may emit `UpsertNodes`, `DeleteChildren`, `InsertChildren`, and `UpsertGraph` only; `sqlText` has no branch for `DELETE FROM nodes`.
[ ] `DatabaseProjection.executeWithTx` in `src/Server/DatabaseProjection.fs` applies only `DatabaseProjection.commands` from incremental patches.
[ ] The only `DELETE FROM nodes` string in `src/` is private `applyDeletes` in `src/Server/DatabaseProjection.fs`, called from private `applyPlan` during `executeMaintenance`.
[ ] `Database.replaceGraphProjectionWithTx` in `src/Server/Database.fs` also removes all `nodes` rows with `TRUNCATE node_children, nodes` during full rebuild, separate from the startup sweep.
[ ] `History.Op.invertAll` in `src/Shared/History.fs` maps `Op.NewNode` and `Op.NewSpecialNode` to `None`, so inverse undo and redo op lists omit node creation rollback ops.
[ ] `ViewModelDeleteOps.buildHardDeleteOps` in `src/Shared/ViewModelDeleteOps.fs` emits only `ChildListWire.removeIndices` `Op.Replace` ops; it does not emit a node-row delete.
[ ] `ViewModelDeleteOps.buildTrashOp` in `src/Shared/ViewModelDeleteOps.fs` appends owner children under `Graph.trashId`, keeping deleted nodes reachable from root through trash.
[ ] `DocumentColdParse.replaceOps` in `src/Shared/documents/DocumentColdParse.fs` emits `Op.Replace` when cold parse shrinks a parent child list, optionally after `planDeleteDroppedOwnedMany` delete ops.
[ ] `DbAgent.persistGraphProjection` in `src/Server/Core/DbAgent.fs` opens a connection, begins a transaction, calls `DatabaseProjection.persistWithTx`, then commits before returning.
[ ] `CoreEventDispatch.persistNew` in `src/Server/Core/CoreEventDispatch.fs` calls private `persist` before private `store` in its `Result` bind chain.
[ ] `Database.appendEvent` in `src/Server/Database.fs` opens its own connection and does not join the projection transaction from `persistGraphProjection`.
[ ] `DatabaseSetup.validateAmbNetworkAgainstDb` in `src/Server/DatabaseSetup.fs` calls `Database.rebuildFromDocumentFiles` when `matchesBefore` is false after `compareDocuments`.
[ ] `Database.rebuildFromDocumentFiles` in `src/Server/Database.fs` truncates `nodes` and `node_children`, then calls `replaceGraphProjectionWithTx` with `fileState.graph`, inserting every node in that in-memory graph.
[ ] `GraphBuild.addDetachedNode` in `src/Shared/GraphBuild.fs` adds a node to `graph.nodes` without adding a `node_children` edge, so rebuild can insert SQL orphans when file load uses detached nodes.
[ ] `ErrorLog.appendOutlineMismatch` in `src/Server/ErrorLog.fs` writes log kind `OUTLINE-MISMATCH` for `validateAmbNetworkAgainstDb` mismatches.
[ ] `DbAgentHistory.decodeRows` in `src/Server/Core/DbAgentHistory.fs` drops undecodable event payloads and logs `EVENT-DECODE-DROP`; it does not execute SQL against `nodes`.
[ ] `EventLog.recoverOnInvalid` in `src/Shared/EventLog.fs` on `ApplyResult.Invalid` calls `onInvalid` and keeps advancing in-memory state; it does not write PostgreSQL `nodes` rows.
[ ] `DbAgentHistory.reconcileStartup` in `src/Server/Core/DbAgentHistory.fs` suffix path reads `events` table rows after the projection checkpoint and replays through `recoverLogging`; `clearWhenRecoverEmpties` may `DELETE FROM events` only.
[ ] Unlink residue collected at next start: any `Op.Replace` that removes the last `node_children` path to a non-protected id leaves the `nodes` row until `executeMaintenance` plans `deleteNodeIds` for that id.
[ ] Projection committed but event append failed: if `persistGraphProjection` commits and `Database.appendEvent` throws, SQL can hold child-list and node rows from the change while the event row is missing until a later repair.
[ ] File rebuild inserted detached nodes: after `rebuildFromDocumentFiles`, nodes present only in `nodes` without a path from `graph.root_id` through `node_children` match the sweep orphan pattern.
[ ] Legacy drops, Invalid skips, and checkpoint suffix: these paths change `GraphAtEvent` in memory during `reconcileStartup` but do not run `DatabaseProjection.executeWithTx` or `applyDeletes` before `liveStartupSweep` reads SQL.
[ ] Second writer between sweep reads: `executeMaintenance` disposes the node reader then queries `node_children` in the same transaction, so a concurrent committed writer can change `node_children` between those two SELECT statements under read-committed isolation.