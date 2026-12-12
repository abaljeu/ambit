# 26 — Submit a pending edit when a Poll returns to Idle
**Status**: doc
One job: An edit made while a Poll is in flight is sent to the Server as soon as that Poll ends, instead of waiting for the next edit.

Type: bug-fixing
Blockers: none

This ticket was written after the fix landed, to record the work under the bug-fix sequence. The investigation and the build happened on 2026-12-11 and landed as [Submit a pending edit when a Poll returns to Idle (#716)](https://github.com/abaljeu/ambit/pull/716), commit `c2b6391b`. Alan reviewed the ticket and the code on 2026-12-12, and both pass. Refactor ran on 2026-12-12. Doc ran on 2026-12-12. Status stays `doc` until Alan tries the program.

## Incident

[x] On 2026-12-11 Alan saw edits made in the browser client never reach the Server. The status bar showed "Checking…" (sync state `Polling`), and after a refresh the unedited version came back. One edit produced no POST, and a second edit sent both.

## Investigation

[x] Cause: `SyncPlanner.tryStartSubmit` returns no `SubmitPendingBatch` while `syncState` is `Polling`, so an edit queued during a Poll is held. When the Poll ends, `pollDone` in `src/Client/Update.fs` sets `Idle` but never starts the send, so the queued edit waits for the next edit.
[x] Related, not fixed here: `runPollServer` in `src/Client/App.fs` (lines 213–243) has no timeout, while the edit post has `SyncRetry.postTimeoutMs` of 60 seconds. A Poll that never returns leaves the status at "Checking…".
[x] The decision note is the 2026-12-11 Poll-queue bullet in the Notes of [Client never fails on server data](plan/client-never-fails/project.md).

## Inputs

### Working

[x] `pollDone` in `src/Client/Update.fs` (lines 593–600).
[x] `SyncPlanner.tryStartSubmit`.
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs`.

## Process

1. [x] At the end of `pollDone`, when the resulting `syncInfo` is `Idle` and `pending` is not empty, call `SyncPlanner.tryStartSubmit` with the resulting event id and append its effects. `DataOutdated` and other blocked states stay unsent. A send already started by `submitPendingAfterNotices` is `Sending`, so the second call does nothing.
2. [x] Add the test "an edit queued while Polling is submitted when PollDone returns to Idle".

## Outputs

[x] Targeted tests passed: Server 3 of 3, Shared 69 of 69, BrowserResidency 8 of 8. No CI checks ran.
