Check: pass

# 11 — Unlimited history on demand

## 1. Current

[[../../../../../doc/current/persistence-model.md]]

[x] The `events` table keeps each stored Event. `Database.getEventsAfter` returns every later row.
[x] A loaded projection uses `graph.revision` as its event id. `DbAgentHistory.reconcileStartup` reads rows after that id. `Database.getMaxEventId` supplies `nextId`.
[x] `Database.clearEvents` runs when `DbAgentHistory.reconcileStartup` recovers a non-empty suffix into an empty EventLog.
[x] `Database.initSchema` creates `events`. It drops legacy `changes`.

[[../../../../../doc/current/mailbox.md]]

[x] `CoreMailboxLoop.replyEventsSince` returns `EventLog.since` when `EventLog.coversCursor` holds.
[x] An older cursor calls `CoreMailboxAccess.getEventsSince`.
[x] `DbAgentHistory.eventsSince` returns `EventLog.since` when `EventLog.coversCursor` holds on the agent EventLog, and reads `Database.getEventsAfter` for every other cursor. `rememberFetched` keeps those Events.
[x] Event id 0 returns every decoded stored Event.

[[../../../../../doc/current/sync-mvp.md]]

[x] Poll `c` is every Event after the client event id. An id from before this process returns those Events.
[x] The durable sequence is the `events` table.
[x] Startup applies Events after the stored revision checkpoint.

[[../../../../../doc/current/server.md]]

[x] The Server job list leaves the Event sequence to the sync page. `ChangeLog.fs` is absent.

## 2. User

[[../../../../../doc/user/guide/multi-client-sync.md]]

[x] A browser shows every server edit made since its last visit.

## 3. Found elsewhere

[[../../arch.md]]

[x] The Poll flow text stays as written.
[x] The in-memory EventLog starts as the Events after the projection checkpoint. An older cursor reads the database.
[x] `Database.getMaxEventId` and `CoreMailboxAccess.getEventsSince` are marked [x].
[x] `startupEventWindow`, `floorOfRows`, and `olderThanWindow` are absent from source.

[[../../../../../src/Server/Database.fs]]

[x] `Database.getNewestEvents` is absent. This step leaves that absence.

[[11-review.md]]

[x] The Core API text stays. A Poll at event id 0 returns every decoded stored Event.
