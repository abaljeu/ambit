# 02 — The Grok Bot fake can poll forever after a reset build

Ticket: [02 — The Grok Bot fake can poll forever after a reset](02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md)

## Change

[ ] [Grok Bot fake](../../../../../src/CloudAgents/GrokBotFake.fs) gains `seamGeneration`, `fakeStreamCapMs`, and `pollCount`.
[ ] A successful `trySet` or `trySetStream` raises `seamGeneration`.
[ ] `trySet` also sets `pollCount` to 0.
[ ] `streamFake` reads the generation at its start.
[ ] `waitUntil` reads the generation at its start, and it also checks the generation `streamFake` passed in.
[ ] `loopStop` returns `cancelledRun ()` when either generation differs, or when the session is cancelled.
[ ] `pastDeadline` uses `fakeStreamCapMs` of 2000 when `MaxWaitMs` is `None`.
[ ] A passed `Some` value stays that limit.
[ ] When the cap passes, the loop returns `Error AgentError.Timeout`.
[ ] `pollSleep` counts one poll, then sleeps `PollIntervalMs`. Both loops call it on the wait path.
[ ] [Grok Bot runner](../../../../../src/CloudAgents/GrokBotRunner.fs) exposes `fakeStreamPollCount`.
[ ] [Grok Bot oneshot tests](../../../../../tests/CloudAgents.Tests/GrokBotOneshotTests.fs) adds ``cleared fake stream with no result ends cancelled``.
[ ] That test waits until `fakeStreamPollCount` moves, calls `GrokBotRunner.setFake None`, and requires `Join 500` plus the cancelled result.
[ ] Source files changed: 2. Test files changed: 1. The live adapter is unchanged.

## Tests

[ ] Red run of ``cleared fake stream with no result ends cancelled``, before the generation counter and the cap: Failed 1. Message: `fake stream still polling after the fake was cleared`. Duration 534 ms.
[ ] Green run of `GrokBotOneshotTests`: Passed 14, Failed 0. Duration 315 ms.
[ ] That run includes ``empty Done keeps listening for a later inbound chunk`` and ``live cancel mid inbound is cancelled not Finish``.
[ ] Those two tests passed. The cap stays 2000.
[ ] The filter was `FullyQualifiedName~GrokBotOneshotTests` on [CloudAgents tests](../../../../../tests/CloudAgents.Tests/Gambol.CloudAgents.Tests.fsproj).
[ ] [Agent test script](../../../../../scripts/agent-test.sh) `--filter` runs Server tests and Shared tests. This check used `dotnet test` on the CloudAgents test project.

## Overview

[ ] [Projects overview](../../../../index.md) stays as it is.
[ ] Stage stays `review`.
[ ] The next ticket stays [01 — The reset between Server tests can hang](../01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md).

## Check

Check: pass
