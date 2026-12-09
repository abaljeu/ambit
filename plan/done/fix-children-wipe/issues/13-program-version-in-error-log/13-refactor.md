# 13 — Program version in the error log

Ticket: [13 — Program version in the error log](13-program-version-in-error-log-ticket.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [13 — Program version in the error log](13-review.md)

Check: pass

## 1. Change

[x] `seedPriorRunLine` in `tests/Server.Tests/ErrorLogTests.fs` writes the prior-run line `2026-01-01T00:00:00.0000000Z PRIOR-RUN before restart`.
[x] ``append never truncates content written before this process started`` calls `seedPriorRunLine`.
[x] ``appendProcessStart keeps a prior errors.log line`` calls `seedPriorRunLine`.
[x] Each of those tests asserts `PRIOR-RUN before restart` from its own expected text.
[x] `ErrorLog.appendProcessStart` stays `append dataDir "START" version`.
[x] `Main.configureApplication` calls that function in the `Ok dataDir` arm, before `HttpResponseLog.register`.

## 2. Hard finding

[x] [Writing markdown](../../../../../.agents/rules/writing-markdown.md) allows one link to a target inside a file. [Fix children wipe](../../project.md) links 13 — Program version in the error log once, in Decision **Program version in the error log**.
[x] [Fix children wipe — slices](../../slices.md) links 13 — Program version in the error log once, in the ticket table.

## 3. Suite

[x] `scripts/agent-test.sh --full` printed `3416` and `/tmp/ambit-full-suite-20261207-173639.log`.
[x] `scripts/check-test.sh 3416` printed `Permission denied`. The log ends `full suite finished`.
[x] Server passed 810, failed 0, skipped 1, total 811.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1952, failed 0, skipped 4, total 1956.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] The diff adds no source binding, so the measure block is empty.
[x] `seedPriorRunLine` is 6 lines.
