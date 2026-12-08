# 03 — Our cancel stops the live Cursor stream build

Ticket: [03 — Our cancel stops the live Cursor stream](03-our-cancel-stops-the-live-cursor-stream-ticket.md)

## Change

[ ] `StreamArgs` in [Public types](../../../../../src/CloudAgents/PublicTypes.fs) gains `CancelToken`.
[ ] [Cursor HTTP](../../../../../src/CloudAgents/Internal/CursorHttp.fs) `deadlineSource` links that token and still calls `CancelAfter` for `MaxWaitMs`.
[ ] `streamRun` passes the linked token to the request and the reads.
[ ] The `with` block returns `Error "cancelled"` when the run token is cancelled, and `Error "timeout"` when the deadline fired.
[ ] `setServiceBaseUrl` aims those requests at a test address. `None` restores `https://api.cursor.com/v1`.
[ ] [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) `complete` passes `Async.CancellationToken`.
[ ] [Cloud Agents console](../../../../../src/CloudAgents.Console/Program.fs) passes `CancellationToken.None`.
[ ] [Agent runner tests](../../../../../tests/CloudAgents.Tests/AgentRunnerTests.fs), [Agent runner fake tests](../../../../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs), and [Reset between tests hang tests](../../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs) pass `CancellationToken.None`.
[ ] [Cursor HTTP JSON tests](../../../../../tests/CloudAgents.Tests/CursorHttpJsonTests.fs) adds ``cancelled run token ends a silent cursor stream``.
[ ] Source files changed: 8. The test stays in the existing test file, so the project file is unchanged.

## Tests

[ ] Red run of ``cancelled run token ends a silent cursor stream``, before the linked token: Failed 1. Message: `silent stream still reading after cancel`. Duration 537 ms.
[ ] Green run of that test: Passed 1, Failed 0. Duration 50 ms.
[ ] Cloud Agents tests, filter `FullyQualifiedName~Gambol.CloudAgents.Tests`: Passed 64, Failed 0. Duration 1 s.
[ ] Reset between tests hang tests, filter `FullyQualifiedName~ResetBetweenTestsHangTests`: Passed 2, Failed 0. Duration 8 s.

## Overview

[ ] [Projects overview](../../../../index.md) stays as it is.
[ ] Stage stays `refactor`.
[ ] The project stays open.
[ ] The next ticket stays [02 — The Grok Bot fake can poll forever after a reset](../02-grok-bot-fake-can-poll-forever-after-a-reset/02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md).

## Check

Check: pass
