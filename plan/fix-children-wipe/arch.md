# Unlimited event history architecture

Spec: [[spec.md]]

Marks: [x] exists today. [ ] required. [o] obsolescent.

## 1. Bounds

- The `events` table holds every event. Nothing truncates it. [x]
- The server's in-memory `EventLog` is a hot window: the events appended since start, plus any it has read on demand. It is not a copy of the table. [ ]
- Any request for events older than the hot window reads the database. History length is unlimited. [ ]
- The fixed startup window `DbAgent.startupEventWindow` (`WindowSize`, project Decision 9) and its floor (`floorOfRows`, `olderThanWindow`) are obsolescent. [o]
- Stale (`SyncState.DataOutdated`) no longer means "behind the window". A client is never Stale for being far behind. [o]

## 2. Types

- `Database.EventRow` — `event_id`, `payload`. [x]
- `EventId` — the poll cursor. [x]

## 3. Interfaces

- `Database.getEventsAfter : connectionString -> int -> Task<EventRow list>` — every row with `event_id` greater than the argument, ascending. [x]
- `Database.getMaxEventId : connectionString -> Task<int option>` — the tip id, so `nextId` sits past it without loading rows. [ ]
- `CoreMailboxAccess.getEventsSince : EventId -> Result<Ev list, _>` — every event after the cursor. Served from the hot window when the cursor is at or after the window's oldest event; otherwise read from the database, decoded, and returned in id order. Undecodable rows are dropped and summarized as today. [ ] (today: hot window only) 

## 4. Flow paths

Startup:

```
DbAgent.loadReconciled
  Database.loadPersistedStateFor          // projection and checkpoint
  Database.getMaxEventId                  // nextId past the tip
  Database.getEventsAfter checkpoint      // only the suffix recover needs
  EventLog.recoverOnInvalid
```

Poll or Load from an old cursor N:

```
Api.postPoll / Api.postLoad
  Api.eventsThroughSnapshot N snapshot
    CoreDoor.getEventsSince N
      DbAgent.eventsSince N
        hot window covers N -> EventLog.since N
        else                -> Database.getEventsAfter N, decodeRows
```
