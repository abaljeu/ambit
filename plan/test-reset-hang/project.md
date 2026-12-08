# Test reset hang

Stage: doc
Summary: The Server test suite sometimes hangs in the reset between tests, with `AgentRunnerFake.waitFakeStream` on the stack. Find the cause, make the reset unable to wait forever, and add a test that would have caught it.
Updated: 2026-12-08

## Notes

- 2026-12-08 — Opened with [01 — The reset between Server tests can hang](issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md), Status `build`.
- 2026-12-08 — 01 — The reset between Server tests can hang, Status `review`. The build recorded the cause. The full suite item stays open.
- 2026-12-08 — 01 — The reset between Server tests can hang, Status `doc`. Alan decided the timeout message names the wait. The reset returns that failure as a Result.
- 2026-12-08 — Added [03 — Our cancel stops the live Cursor stream](issues/03-our-cancel-stops-the-live-cursor-stream/03-our-cancel-stops-the-live-cursor-stream-ticket.md), Status `build`. Our cancel does not stop the local read of the live Cursor stream. The fix links the run's cancellation token into that read.

## Tickets

- [01 — The reset between Server tests can hang](issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md) Status `doc`.
- [03 — Our cancel stops the live Cursor stream](issues/03-our-cancel-stops-the-live-cursor-stream/03-our-cancel-stops-the-live-cursor-stream-ticket.md) Status `build`.
