# 26 — Submit a pending edit when a Poll returns to Idle

Check: pass

Ticket: [26 — Submit a pending edit when a Poll returns to Idle](26-submit-pending-when-poll-returns-to-idle-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

## Stage

[x] Stage is refactor in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. Standards

[x] Alan passed the review on 2026-12-12.
[x] The ticket records that pass.
[x] `python3 scripts/standards-scan.py` printed `appendStartedSubmit` at 7 lines.
[x] `pollDone` is 21 lines, under the 40-line limit.
[x] `submitPendingAfterNotices` is 19 lines, under the 40-line limit.

## 2. One submit call

[x] `appendStartedSubmit` in `src/Client/Update.fs` calls `SyncPlanner.tryStartSubmit`.
[x] An empty effect list returns the same model.
[x] An empty effect list returns the same effect list.
[x] A started submit replaces `syncInfo` and appends that batch.
[x] `pollDone` calls `appendStartedSubmit` after `attachPersistFailure`.
[x] `submitPendingAfterNotices` calls `appendStartedSubmit` on the applied model.

## 3. Polling model

[x] `pollingRootModel` in `tests/Server.Tests/BrowserResidencyClientTests.fs` builds the site map from the server Graph.
[x] `pollingRootModel` returns the Polling model from `modelFor`.
[x] `twoChangePoll` calls `pollingRootModel`.
[x] ``an edit queued while Polling is submitted when PollDone returns to Idle`` calls `pollingRootModel`.
[x] That fact still expects sync state `Sending 1`.
[x] That fact still expects event id zero.
[x] That fact still expects one `SubmitPendingBatch` of the queued edit.

## 4. Overview

[x] [Projects overview](../../index.md) stays on [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).

## 5. Tests

[x] `scripts/agent-test.sh --filter FullyQualifiedName~BrowserResidencyClientTests server` passed 8, failed 0.
