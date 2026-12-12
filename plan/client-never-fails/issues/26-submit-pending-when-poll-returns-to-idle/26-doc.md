Check: pass

# 26 — Submit a pending edit when a Poll returns to Idle

## 1. Current

[[../../../../doc/current/sync-mvp.md]]

[x] Protocol: `pollDone` in `src/Client/Update.fs` calls `appendStartedSubmit` after the Poll settles. `SyncPlanner.tryStartSubmit` posts `pending` when the resulting `syncState` is `Idle` and that queue is not empty.

[[../../../../doc/current/http-contract.md]]

[x] Client flow Poll names that same post for the Idle queue.

## 2. User

[[../../../../doc/user/guide/multi-client-sync.md]]

[x] An edit made while the status bar shows Checking… is sent when that check ends.

## 3. Found elsewhere

[x] No review lists a Found elsewhere Fix. None was written.

## 4. Stage

[x] Stage is doc in [CONTEXT.md](CONTEXT.md).
[x] Status stays `doc` until Alan tries the program.
