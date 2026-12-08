# 11 — Unlimited history on demand
**Status**: cancelled
2026-12-08 — Alan: obsolete; struck from the index.
One job: the Server keeps no event history in memory at startup and serves any request for older events, such as a Browser polling "pull from N", by reading every event since N from the database. This replaces the fixed `WindowSize` window of ticket 10 per project Decision 10 and [spec](../spec.md) stories 1–4.

Type: coding
Blockers: none. Supersedes the Stale-past-window part of [10 — Fixed history window at startup](10-fixed-history-window-at-startup.md).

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

1. [x] If an input is missing or does not match this ticket, stop and name that input.
2. [x] Expand `Database` with `getMaxEventId`.
3. [x] Change `DbAgent.loadReconciled` to load no history: set `nextId` past `getMaxEventId`, read only `getEventsAfter checkpoint` for `recoverOnInvalid`, and keep that suffix as the hot window.
4. [x] Change `DbAgent.eventsSince` to read `getEventsAfter N` from the database when N is older than the hot window.
5. [x] Contract: remove `startupEventWindow`, `floorOfRows`, `olderThanWindow` and any Stale-past-window path.

## Outputs

- A Poll from any old cursor returns every event since it, in order.
- Startup reads no rows before the projection checkpoint.

## Stop when

[x] Stop before truncating the `events` table, changing event decoding, or adding a Stale signal for far-behind clients.

## Check

[x] Run `scripts/agent-test.sh --filter` for the named tests only:
  - `Server.Tests`: `DbAgentTests`, `StateEndpointTests`
[x] A test inserts more than `WindowSize` events, starts `DbAgent`, and asserts a Poll from event 1 returns every later event.
[x] A test asserts startup reads only the rows after the checkpoint and that the next id is past the true tip.
[x] A reader who reads only the One job line can say what the ticket builds.

## Review decisions (Alan, 2026-11-30)

These answer the review in [11-review.md](11-unlimited-history-on-demand/11-review.md) and go to the next build.

1. **Wrong test expectation.** `Db Graph greater than Log drops persist EventLog` expects an empty history from a Poll at zero. Under Decision 10 that expectation is wrong. The Poll returns both stored events, so change the test, not the code.
2. **Startup test must discriminate.** `startup reads only events after the checkpoint` must fail under a newest-`WindowSize` read. Assert that no row before the checkpoint is read.
3. **Fetched events stay in memory.** Keeping on-demand rows in the hot window (`DbAgentHistory.rememberFetched`) is accepted.
4. **Submission existence is one clean abstraction.** Production code asks only whether a submission exists, and gets the existing event if it does. Whether the answer comes from memory or the database lies behind that abstraction, and no caller can ask, choose or tell which. Remove any production path that exposes the difference (`CoreEventDispatch.tryStored` and `commit` must not look at the in-memory log and then fall back). A unit test may check where the answer came from only through a test-only seam. `FileAgent` gets the in-memory answer through the same abstraction.
