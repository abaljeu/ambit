Check: pass

# 26 — Submit a pending edit when a Poll returns to Idle

## 1. Current

[[../../../../doc/current/sync-mvp.md]]

[x] Protocol: `pollDone` in `src/Client/Update.fs` calls `appendStartedSubmit` after the Poll settles. `SyncPlanner.tryStartSubmit` posts `pending` when the resulting `syncState` is `Idle` and that queue is not empty.

[[../../../../doc/current/http-contract.md]]

[x] Client flow Poll names that same post for the Idle queue.

## 2. User

[x] No user doc change. Alan said on 2026-12-12 that the Checking… detail is not relevant to users, so the line added to the multi-client sync guide was removed.

## 3. Found elsewhere

[x] No review lists a Found elsewhere Fix. None was written.

## 4. Stage

[x] Stage is doc in [CONTEXT.md](CONTEXT.md).
[x] Status stays `doc` until Alan tries the program.
