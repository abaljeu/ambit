# Scope report — [11 — Unlimited history on demand](../issues/11-unlimited-history-on-demand.md)

### Signatures

[ ] `Database.EventRow` in `src/Server/Database.fs` is `{ event_id: int; payload: string }`.
[ ] `Database.getEventsAfter : string -> int -> Task<EventRow list>` selects `event_id, payload` with `WHERE event_id > @after ORDER BY event_id ASC`.
[ ] `Database.getNewestEvents : string -> int -> Task<EventRow list>` selects the newest `count` rows with `ORDER BY event_id DESC LIMIT @limit` and sorts ascending by `event_id`.
[ ] `Database.getMaxEventId` is not defined in `src/Server/Database.fs` today.
[ ] `Database.loadPersistedStateFor : string -> string option -> Task<GraphAtEvent>` loads the projection via `tryLoadGraphFromProjection` and returns `{ graph; eventId }` with `EventId.zero` on projection load failure.
[ ] `DbAgent.startupEventWindow` in `src/Server/Core/DbAgent.fs` is the literal `WindowSize` value.
[ ] `DbAgent.private advancePastRowIds : Database.EventRow list -> EventLog -> EventLog` maps row ids with `EventId.fromJson` and calls `EventLog.advancePast`.
[ ] `DbAgent.private decodeRows : string option -> Database.EventRow list -> Ev list` folds rows with `EventLogFile.decodeEvent`, `overlayRowId`, and logs `EVENT-DECODE-DROP` spans.
[ ] `DbAgent.private floorOfRows : Database.EventRow list -> int option` returns `None` when `List.length rows < startupEventWindow`, else `Some` of the minimum `event_id` in `rows`.
[ ] `DbAgent.private olderThanWindow : int option -> GraphAtEvent -> bool` is `false` when `floor` is `None`, else `EventId.value state.eventId < floorId`.
[ ] `DbAgent.private loadReconciled : LoadedPersist -> unit` has no parameters beyond `loaded`.
[ ] `DbAgent.private eventsSince : LoadedPersist -> EventId -> Ev list` is `EventLog.since after loaded.eventLog.Value |> fun log -> log.events`.
[ ] `LoadedPersist.windowFloor` in `src/Server/Core/DbAgent.fs` is `int option ref`.
[ ] `CoreMailboxAccess.getEventsSince` in `src/Server/Core/CoreMsg.fs` has type `EventId -> Result<Ev list, string>`.
[ ] `CoreDoor.getEventsSince : CoreChangesDoor -> EventId -> Async<Ev list>` in `src/Server/Core/CoreDoor.fs` forwards to `CoreMailboxApi.getEventsSince door.host after`.
[ ] `CoreMailboxApi.getEventsSince : MailboxHost -> EventId -> Async<Ev list>` in `src/Server/Core/CoreMailboxApi.fs` asks `Query.EventsSince (after, channel)` and returns `log.events`.
[ ] `CoreMailboxApi.eventsSince : MailboxHost -> EventId -> Async<EventLog>` asks the same query and returns the full `EventLog`.
[ ] `Query.EventsSince` in `src/Server/Core/CoreMsg.fs` carries `after: EventId * AsyncReplyChannel<Result<EventLog, string>>`.
[ ] `Api.private eventsThroughSnapshot : CoreChangesDoor -> EventId -> EventId -> Async<Ev list>` in `src/Server/Api.fs` returns `[]` when `snapshotId <= after`, else filters `CoreDoor.getEventsSince handle after` to `event.id <= snapshotId`.
[ ] `EventLog.recoverOnInvalid : (EventId -> string -> unit) -> GraphAtEvent -> EventLog -> GraphAtEvent * EventLog` in `src/Shared/EventLog.fs` replays events with id above the graph checkpoint.
[ ] `EventLog.afterCheckpoint : EventId -> EventLog` in `src/Shared/EventLog.fs` sets `nextId` to `EventId.next eventId` with an empty `events` list.
[ ] `EventLog.advancePast : EventId -> EventLog -> EventLog` sets `nextId` to `EventId.max log.nextId (EventId.next eventId)`.

### Match sites

[ ] `DbAgent.loadReconciled` calls `Database.getNewestEvents connectionString startupEventWindow` when `connectionString` is non-empty in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.loadReconciled` calls `decodeRows dataDir rows` on those startup rows in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.loadReconciled` calls `advancePastRowIds rows (EventLog.restorePersisted decoded)` in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.loadReconciled` calls `floorOfRows rows` and assigns `loaded.windowFloor.Value <- floor` in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.loadReconciled` matches `if olderThanWindow floor state` to skip `recoverLogging` and keep `{ state, log }` in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.loadReconciled` otherwise calls `recoverLogging dataDir state log` (`EventLog.recoverOnInvalid`) in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.reloadRecovered` matches `if olderThanWindow loaded.windowFloor.Value baseState` to skip recover in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.createLoaded` calls `loadReconciled loaded` before `PersistThread.start` in `src/Server/Core/DbAgent.fs`.
[ ] `DbAgent.coreMailboxAccess` binds `getEventsSince = fun after -> Ok (eventsSince loaded after)` in `src/Server/Core/DbAgent.fs`.
[ ] `CoreMailboxLoop.runQuery` matches `Query.EventsSince (after, reply)` and replies with `Ok (EventLog.since after context.eventLog.Value)` in `src/Server/Core/CoreMailboxLoop.fs`.
[ ] `CoreMailboxLoop.runQuery` does not call `context.persist.getEventsSince` on `Query.EventsSince` in `src/Server/Core/CoreMailboxLoop.fs`.
[ ] `CoreMailboxLoop.seedEventLog` calls `persist.getEventsSince EventId.zero` before `persist.getEventLog ()` in `src/Server/Core/CoreMailboxLoop.fs`.
[ ] `Api.postPoll` calls `eventsThroughSnapshot handle request.eventId answer.state.eventId` in `src/Server/Api.fs`.
[ ] `Api.postLoad` calls `eventsThroughSnapshot handle request.eventId answer.state.eventId` in `src/Server/Api.fs`.
[ ] `Api.postChange` (success path around line 265) calls `eventsThroughSnapshot` in `src/Server/Api.fs`.
[ ] `CoreDoor.getEventsSince` is the poll/load event door used by `Api.eventsThroughSnapshot` in `src/Server/Api.fs`.
[ ] `GithubTransportActor` calls `changes.eventsSince after` where `changes` is `CoreDoor.actorChanges` in `src/Server/GithubTransportActor.fs`.
[ ] `FileAgent.coreMailboxAccess` binds `getEventsSince` to `EventLog.since after loaded.persistedEventLog.Value |> fun log -> log.events` in `src/Server/Core/FileAgent.fs`.
[ ] No `src/Server/Api.fs` branch returns a Stale or window-specific signal; Stale for far-behind clients is not implemented in Server HTTP today.

### Existing tests

[ ] `startup load keeps the newest WindowSize events newest-first` in `tests/Server.Tests/DbAgentTests.fs` fills more than `WindowSize` rows, starts `DbAgent`, and asserts `CoreMailboxApi.getEventsSince mailbox EventId.zero` returns exactly `startupWindow` (`WindowSize`) ids from `keptTipId` down through `keptFloorId`.
[ ] `startup load leaves event rows older than the window in the table` in `tests/Server.Tests/DbAgentTests.fs` asserts `Database.getEvents` still lists `olderEventIds` plus the kept range after agent start.
[ ] `startup recover applies a kept event after a checkpoint inside the window` in `tests/Server.Tests/DbAgentTests.fs` sets projection checkpoint `1500` inside the kept range and asserts graph state reflects the tip `NewNode` after recover.
[ ] `startup leaves a projection older than the window as loaded` in `tests/Server.Tests/DbAgentTests.fs` sets checkpoint `5` below `keptFloorId` and asserts `keptNodeText` is absent, `state.eventId` stays at checkpoint `5`, and `getEventsSince EventId.zero` still returns `startupWindow` events.
[ ] `startup leaves a LOAD-FALLBACK graph and still logs the fallback` in `tests/Server.Tests/DbAgentTests.fs` corrupts projection, fills the window, and asserts `EventId.zero` graph, `LOAD-FALLBACK` in the error log, and `startupWindow` events via `getEventsSince`.
[ ] `EventsSince Ask reads the seeded mailbox EventLog` in `tests/Server.Tests/MailboxAskTests.fs` documents that `Query.EventsSince` serves the mailbox `eventLog` ref, not `persist.getEventsSince`, after an intentional `getEventsSince` stub error.
[ ] `DB is present in db mode` in `tests/Server.Tests/StateEndpointTests.fs` uses `Database.getEventsAfter connStr 0` after HTTP post, not the `WindowSize` startup window.
[ ] `DB rows persist after agent cache reset` in `tests/Server.Tests/StateEndpointTests.fs` uses `Database.getEventsAfter connStr 0` after cache reset.
[ ] `DB rows survive second server startup without DB reset` in `tests/Server.Tests/StateEndpointTests.fs` compares `Database.getEventsAfter connStr 0` before and after a second HTTP client.
[ ] `DB restart replays log when projection is cleared` in `tests/Server.Tests/StateEndpointTests.fs` uses `Database.getEventsAfter connStr 0` and HTTP `readState` after truncating projection tables.
[ ] No test in `tests/Server.Tests/StateEndpointTests.fs` asserts Poll from event id `1` returns every later event when more than `WindowSize` events exist.
[ ] No test in `tests/Server.Tests/DbAgentTests.fs` or `StateEndpointTests.fs` asserts `Database.getMaxEventId` or checkpoint-only startup SQL reads.

### Copy-from

[ ] `Database.getEventsAfter` in `src/Server/Database.fs` is the existing ascending read for all rows after a cursor; [11 — Unlimited history on demand](../issues/11-unlimited-history-on-demand.md) reuses it for on-demand history and startup suffix after checkpoint.
[ ] `DbAgent.decodeRows` in `src/Server/Core/DbAgent.fs` is the existing decode-and-drop path for `Database.EventRow` payloads.
[ ] `DbAgent.advancePastRowIds` in `src/Server/Core/DbAgent.fs` is the existing `nextId` advance past loaded row ids.
[ ] `DbAgent.recoverLogging` wrapping `EventLog.recoverOnInvalid` in `src/Server/Core/DbAgent.fs` is the existing startup replay after loaded rows.
[ ] `EventLog.afterCheckpoint` in `src/Shared/EventLog.fs` is the pattern for an empty in-memory log with `nextId` past a graph checkpoint when no row bodies load at startup.
[ ] `EventLog.recoverOnInvalid` in `src/Shared/EventLog.fs` is the recover contract named in the ticket Process step for the checkpoint suffix only.
[ ] No existing function named `getMaxEventId`; the nearest copy-from for tip id without loading rows would follow the same Dapper `QueryAsync` style as `getNewestEvents` with `SELECT MAX(event_id) FROM events` or equivalent.

### implement

[ ] [11 — Unlimited history on demand](../issues/11-unlimited-history-on-demand.md) Process step 2 claims `Database.getMaxEventId`; the symbol is absent from `src/Server/Database.fs`.
[ ] The ticket claims `loadReconciled` loads no history at startup; today it calls `Database.getNewestEvents` with `startupEventWindow` (`WindowSize`) and `EventLog.restorePersisted` on those rows in `src/Server/Core/DbAgent.fs`.
[ ] The ticket claims startup reads only `Database.getEventsAfter checkpoint` for recover; today checkpoint comes from `loadInitialState` → `loadPersistedStateFor` and startup rows come from `getNewestEvents`, not `getEventsAfter` of the projection revision.
[ ] The ticket claims `eventsSince` reads `Database.getEventsAfter N` when `N` is older than the hot window; today `DbAgent.eventsSince` only calls `EventLog.since` on `loaded.eventLog.Value` in `src/Server/Core/DbAgent.fs`.
[ ] The ticket claims `Api.eventsThroughSnapshot` needs no change; Poll and Load still reach events only through `CoreMailboxApi.getEventsSince` → `Query.EventsSince`, which reads `context.eventLog` in `CoreMailboxLoop.runQuery`, not `DbAgent.eventsSince`, so on-demand DB reads in `DbAgent` alone do not satisfy the Poll seam until `Query.EventsSince` or the mailbox log is updated too.
[ ] The ticket Process step 5 claims removal of `startupEventWindow`, `floorOfRows`, `olderThanWindow`, and Stale-past-window paths; all three DbAgent helpers and `windowFloor` refs remain, and `olderThanWindow` still gates `loadReconciled` and `reloadRecovered`.
[ ] [arch.md](../arch.md) marks `Database.getNewestEvents` obsolescent for this project; it remains the only startup bulk read in `loadReconciled`.
[ ] [arch.md](../arch.md) marks Stale for behind-the-window obsolescent; the server never added an HTTP Stale signal—`olderThanWindow` only skips server-side recover while still returning up to `WindowSize` in-memory events to Poll.
[ ] The ticket Check names a new test that inserts more than `WindowSize` events, starts `DbAgent`, and asserts Poll from event 1 returns every later event; no such test exists; the natural public seam is `Api.postPoll` via `StateEndpointTests` `postPoll` / `readPoll` helpers, which call `eventsThroughSnapshot` and therefore `CoreDoor.getEventsSince`.
[ ] The ticket Check names a new test that startup reads only rows after the checkpoint and `nextId` is past the true tip; no such test exists; the natural seams are `CoreMailboxApi.eventHistory` (`history.nextId`) and optionally direct `Database.getEventsAfter` with checkpoint `event_id`, replacing assertions in `startup load keeps the newest WindowSize events newest-first` and `startup leaves a projection older than the window as loaded` that encode the `WindowSize` window.
[ ] `startup load keeps the newest WindowSize events newest-first` would fail after unlimited on-demand behavior because it expects `getEventsSince EventId.zero` length `WindowSize` and ids only in the kept floor range.
[ ] `startup leaves a projection older than the window as loaded` would fail because it expects skipped recover and exactly `startupWindow` events when checkpoint `5` is below the floor; unlimited history expects recover or on-demand reads from id `5` and a full event list for old cursors.
[ ] `startup leaves a LOAD-FALLBACK graph and still logs the fallback` would fail its `Assert.Equal(startupWindow, events.Length)` after startup no longer loads `WindowSize` rows into memory.