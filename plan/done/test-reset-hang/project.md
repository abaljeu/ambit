# Test reset hang

Stage: doc
Summary: The Server test suite sometimes hangs in the reset between tests, with `AgentRunnerFake.waitFakeStream` on the stack. Find the cause, make the reset unable to wait forever, and add a test that would have caught it.
Updated: 2026-12-08

## Notes

- 2026-12-08 — Opened with [01 — The reset between Server tests can hang](issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md), Status `build`.
- 2026-12-08 — 01 — The reset between Server tests can hang, Status `review`. The build recorded the cause. The full suite item stays open.
- 2026-12-08 — 01 — The reset between Server tests can hang, Status `doc`. Alan decided the timeout message names the wait. The reset returns that failure as a Result.
- 2026-12-08 — 01 — The reset between Server tests can hang, Status `done`. The document step records the bounded reset and the fake stream end. Alan has not tried the program. The full suite item stays open.
- 2026-12-08 — Added [02 — The Grok Bot fake can poll forever after a reset](issues/02-grok-bot-fake-can-poll-forever-after-a-reset/02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md), Status `build`. The Grok Bot fake has the same cleared-fake polling flaw that 01 fixed in the agent runner fake.
- 2026-12-08 — 02 — The Grok Bot fake can poll forever after a reset, Status `review`. A replace or clear ends both fake loops with the cancelled result. A missing `MaxWaitMs` ends at 2 seconds.
- 2026-12-08 — 02 — The Grok Bot fake can poll forever after a reset, Status `refactor`. The review found no spec miss. The cap stays 2000.
- 2026-12-08 — 02 — The Grok Bot fake can poll forever after a reset, Status `doc`. `waitUntil` checks the stream generation once. The ticket names Ticket 01 — The reset between Server tests can hang.
- 2026-12-08 — 02 — The Grok Bot fake can poll forever after a reset, Status `done`. The document step records the seam generation, the cancelled end of `waitUntil` and `streamFake`, and the 2000 ms cap with `Error AgentError.Timeout`. Alan has not tried the program.
- 2026-12-08 — Added [03 — Our cancel stops the live Cursor stream](issues/03-our-cancel-stops-the-live-cursor-stream/03-our-cancel-stops-the-live-cursor-stream-ticket.md), Status `build`. Our cancel does not stop the local read of the live Cursor stream. The fix links the run's cancellation token into that read.
- 2026-12-08 — 03 — Our cancel stops the live Cursor stream, Status `review`. A cancelled run token ends a silent live Cursor stream with `Error "cancelled"`. The project stays open. Stage stays `refactor`.
- 2026-12-08 — 03 — Our cancel stops the live Cursor stream, Status `refactor`. The review found no spec miss. `CursorHttp.deadlineSource` links the run token with the deadline. The `serviceBaseUrl` ref stays for the refactor step.
- 2026-12-08 — 03 — Our cancel stops the live Cursor stream, Status `doc`. `StreamArgs.ServiceBaseUrl` holds the service address. `None` selects `https://api.cursor.com/v1`. The linked source is `cancelAndDeadlineSource`. The project stays open. Stage is `doc`.
- 2026-12-08 — 03 — Our cancel stops the live Cursor stream, Status `done`. The document step records `StreamArgs.CancelToken`, `StreamArgs.ServiceBaseUrl` (`None` selects `https://api.cursor.com/v1`), `CursorHttp.cancelAndDeadlineSource`, and `Error "cancelled"` before `Error "timeout"`. Alan has not tried the program.

## Tickets

- [01 — The reset between Server tests can hang](issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md) Status `done`.
- [02 — The Grok Bot fake can poll forever after a reset](issues/02-grok-bot-fake-can-poll-forever-after-a-reset/02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md) Status `done`.
- [03 — Our cancel stops the live Cursor stream](issues/03-our-cancel-stops-the-live-cursor-stream/03-our-cancel-stops-the-live-cursor-stream-ticket.md) Status `done`.
