# Test reset hang

Stage: build
Summary: The Server test suite sometimes hangs in the reset between tests, with `AgentRunnerFake.waitFakeStream` on the stack. Find the cause, make the reset unable to wait forever, and add a test that would have caught it.
Updated: 2026-12-08

## Notes

- 2026-12-08 — Opened with [01 — The reset between Server tests can hang](issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md), Status `build`.

## Tickets

- [01 — The reset between Server tests can hang](issues/01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md) Status `build`.
