# 11 — Unlimited history on demand build

Ticket: [11 — Unlimited history on demand](../11-unlimited-history-on-demand.md)

Check: pass

## Submission lookup

`CoreMailboxEvents.findExisting` answers whether a submission exists and returns that event.

- `CoreEventDispatch.tryStored` calls `findSubmissionEvent`.
- `DbAgent.coreMailboxAccess` passes the hot-window events and `DbAgentHistory.findSubmissionEvent`.
- `FileAgent.coreMailboxAccess` passes the in-memory events and a store that returns `Ok None`.

``findExisting reads the store only when memory has no submission`` calls `findExisting` with a store that returns `Error "store"`. A known submission returns the in-memory event. A missing submission returns that store error.

## Poll expectation

``Db checkpoint past the log returns both stored events`` replaces ``Db Graph greater than Log drops persist EventLog``.

A Poll at zero returns event 2, then event 1. `nextId` is 6. The graph event id stays 5.

## Startup read

``startup reads only events after the checkpoint`` reads `getEventLog` before any older Poll.

The oldest in-memory id is the checkpoint plus one. `nextId` is past the undecodable tip row.

A newest-1024 read of this fixture keeps id 1001, so the oldest-id assert fails.

## Kept

`DbAgentHistory.rememberFetched` still merges on-demand rows into the hot window.

## Tests

`scripts/agent-test.sh --filter` for these classes passed 76 and failed 0:

- `DbAgentTests`
- `StateEndpointTests`
- `MailboxHistoryDurabilityTests`

The ticket names `DbAgentTests` and `StateEndpointTests`. This build also changed these tests in `MailboxHistoryDurabilityTests`:

- ``Db checkpoint past the log returns both stored events``
- ``findExisting reads the store only when memory has no submission``
