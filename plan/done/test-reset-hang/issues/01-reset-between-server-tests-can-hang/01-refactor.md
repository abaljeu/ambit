Check: pass

# 01 — The reset between Server tests can hang

Ticket: [01 — The reset between Server tests can hang](01-reset-between-server-tests-can-hang-ticket.md)

Spec: the ticket is the spec.

Arch: [Test reset hang map](../../map.md)

Review: [01 — The reset between Server tests can hang](01-review.md)

## 1. Change

- `ServerRunRegistry.boundMessage` builds `reset between tests timed out while waiting for` plus the wait label. A parse join reads `reset between tests timed out while waiting for parse join`.
- `ServerRunRegistry` no longer walks the stack. `resettingTestName`, `testsMethodName`, and `usableTestName` are gone.
- `ServerRunRegistry.stopAll` and `ServerRunRegistry.drainBackground` return `Result<unit, string list>`. `Ok` means every wait finished. `Error` carries every timeout message.
- `ServerTestReset.resetBetweenTests` returns that result. An `Error` stop skips the cache clear and the database clear.
- `failOnResetBound` in `tests/Server.Tests/TestBackend.fs` turns `Error` into a test failure that carries the messages.
- `resetTestDatabase` and `DrainWhenDisposedHandler.Dispose` call `failOnResetBound`.
- `withHost` in `tests/Server.Tests/TestActorHelloTests.fs` calls `failOnResetBound` on `ServerTestReset.resetBetweenTests`.
- ``reset between tests names the wait when a join hits its bound`` asserts the parse-join message on `Error`.
- `workerStopOrder` drives one `finishWorkers` pass. The order is actor pool stop, parse unblock, parse join, mailbox shutdown, persist unblock, persist join.
- The wait bound stays 8000 ms.
- A search for `stopAll`, `drainBackground`, and `resetBetweenTests` found those callers and no others.

## 2. Hard finding

- The review Hard finding was `ServerRunRegistry.raiseIfAny` raising `ResetBoundHit`.
- `resultOfHits` returns `Result<unit, string list>` in place of that raise.

## 3. Partial finding

- The review Partial finding was `ServerRunRegistry.resettingTestName` after the test method returns.
- Alan decided on 2026-12-08 that the message names the wait. The test runner already reports which test failed. The stack walk was fragile.
- The decision is under Loud failure in the ticket.

## 4. Tests

- `scripts/agent-test.sh --filter FullyQualifiedName~ResetBetweenTestsHangTests|FullyQualifiedName~TestActorHelloTests server` passed 11, failed 0, skipped 0. Duration 9 s.
- The filter covers `ResetBetweenTestsHangTests` and `TestActorHelloTests`.
- `tests/Server.Tests/TestBackend.fs` holds helpers. ``reset between tests ends when a fake stream never completes`` calls `resetTestDatabase`.

## 5. Scan

- `python3 scripts/standards-scan.py` exited 0.
- `workerStopOrder` is 22 lines. `finishWorkers` is 7 lines. `resetBetweenTests` is 11 lines.
