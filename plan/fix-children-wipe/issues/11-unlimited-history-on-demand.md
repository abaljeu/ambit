# 11 — Unlimited history on demand
**Status**: defined
One job: the Server keeps no event history in memory at startup and serves any request for older events, such as a Browser polling "pull from N", by reading every event since N from the database. This replaces the fixed 1024 window of ticket 10 per project Decision 10 and [spec](../spec.md) stories 1–4.

Type: coding
Blockers: none. Supersedes the Stale-past-window part of [10 — Last 1024 events at startup](10-last-1024-events-at-startup.md).

## Inputs

### Working

- `src/Server/Database.fs` — `getEventsAfter` (exists), `getNewestEvents` (obsolescent), new `getMaxEventId`.
- `src/Server/Core/DbAgent.fs` — `loadReconciled`, `eventsSince`, `startupEventWindow`, `floorOfRows`, `olderThanWindow`, `decodeRows`, `advancePastRowIds`.
- `src/Server/Api.fs` — `eventsThroughSnapshot` (caller; should need no change).
- `tests/Server.Tests/DbAgentTests.fs`, `tests/Server.Tests/StateEndpointTests.fs`.

### Reference

- [arch](../arch.md), [spec](../spec.md), project.md Decision 10.

## Do not load

- `FileAgent`, `EventLogFile.readAllEvents`, `EventJson.decodeBody`, client undo/redo, `Want.compose`.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input.
2. [ ] Expand `Database` with `getMaxEventId`.
3. [ ] Change `DbAgent.loadReconciled` to load no history: set `nextId` past `getMaxEventId`, read only `getEventsAfter checkpoint` for `recoverOnInvalid`, and keep that suffix as the hot window.
4. [ ] Change `DbAgent.eventsSince` to read `getEventsAfter N` from the database when N is older than the hot window.
5. [ ] Contract: remove `startupEventWindow`, `floorOfRows`, `olderThanWindow` and any Stale-past-window path.

## Outputs

- A Poll from any old cursor returns every event since it, in order.
- Startup reads no rows before the projection checkpoint.

## Stop when

[ ] Stop before truncating the `events` table, changing event decoding, or adding a Stale signal for far-behind clients.

## Check

[ ] Run `scripts/agent-test.sh --filter` for the named tests only:
  - `Server.Tests`: `DbAgentTests`, `StateEndpointTests`
[ ] A test inserts more than 1024 events, starts `DbAgent`, and asserts a Poll from event 1 returns every later event.
[ ] A test asserts startup reads only the rows after the checkpoint and that the next id is past the true tip.
[ ] A reader who reads only the One job line can say what the ticket builds.
