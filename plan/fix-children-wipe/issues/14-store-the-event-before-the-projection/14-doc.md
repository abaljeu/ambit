Check: pass

# 14 — Store the event before the projection

## 1. Current

[[../../../../doc/current/persistence-model.md]]

[x] `Database.appendStampedEvent` commits the `events` row on its own connection.
[x] `DbAgentPost.publishStoredChange` assigns the live graph after that append returns Ok.
[x] A store Error leaves the live graph and the committed projection at the pre-post values.
[x] A failed projection write keeps that `PendingProjection`. The next edit writes it first.
[x] `append-event.sql` stores the time `Database.stampPosted` chose. The event readers select `recorded_at`.
[x] Database apply and `Database.stampReplayed` stamp `updateTime` from that time. File mode keeps the current time.
[x] The projection transaction advances `revision` in that transaction.

[[../../../../doc/current/db-agents.md]]

[x] `DbAgentPost.processPostEvents` applies the event, `appendPersistedEvent` stores it, and `publishStoredChange` queues the projection.

[[../../../../doc/current/mailbox.md]]

[x] `CoreMailboxLoop.replyPosted` replies `Ok` with the stored event id after the event store.
[x] A later turn runs `CoreEventDispatch.runFileStep`, then `DbAgentPost.writeQueuedProjection`.
[x] A file-step Error and a projection Error stay off that reply.

[[../../../../doc/current/error-log.md]]

[x] `FILE-STEP` records the file-step Error.
[x] `PROJECTION-WRITE` records the projection Error string when the data directory is known.

## 2. User

`doc/user` keeps its operating pages.

## 3. Found elsewhere

[[../../../../src/Server/Core/DbAgentPost.fs]]

[x] `persistGraphProjection` tests emptiness with `Map.toList`. [14 — Store the event before the projection](14-review.md) leaves that line.

[[../../slices.md]]

[x] Status of [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md) is `coded`.
