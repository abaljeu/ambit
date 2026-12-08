# Unlimited event history architecture

Spec: [[spec.md]]

Marks: [x] exists today. [ ] required. [o] obsolescent.

## 1. Bounds

- The `events` table holds every Event. `Database.clearEvents` runs when recover turns a non-empty suffix into an empty EventLog. [x]
- The in-memory `EventLog` starts as the Events after the projection checkpoint. Later appends and on-demand reads stay in that log. The log is not a copy of the table. [x]
- Any request for events older than the hot window reads the database. History length is unlimited. [x]

## 2. Types

- `Database.EventRow` — `event_id`, `payload`. [x]
- `EventId` — the poll cursor. [x]

## 3. Interfaces

- `Database.getEventsAfter : connectionString -> int -> Task<EventRow list>` — every row with `event_id` greater than the argument, ascending. [x]
- `Database.getMaxEventId : connectionString -> Task<int option>` — the tip id, so `nextId` sits past it without loading rows. [x]
- `CoreMailboxAccess.getEventsSince : EventId -> Result<Ev list, _>` — every event after the cursor. Served from the hot window when the cursor is at or after the window's oldest event; otherwise read from the database, decoded, and returned in id order. Undecodable rows are dropped and summarized as today. [x] 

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
