# 03 — Our cancel stops the live Cursor stream

**Status:** done
**Type:** bug-fixing
**Blocked by:** None — can start immediately

## Context

[01 — The reset between Server tests can hang](../01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md) made the fake agent-runner stream end when the fake is replaced or cleared. 02 — The Grok Bot fake can poll forever after a reset does the same for the Grok Bot fake, on a ticket branch that has not landed on staging yet. Alan asked whether the live runners can block the same way. They cannot block the Server or the reset between tests, but a check of the live Cursor stream found a weakness of its own: our cancel does not stop the local read of the live Cursor stream. This ticket fixes that weakness in a simple way that Alan agreed on 2026-12-08.

## Confirmed mechanism

These points are confirmed by reading the code on staging.

- **Only the deadline can interrupt the read.** `streamRun` in [Cursor HTTP](../../../../../src/CloudAgents/Internal/CursorHttp.fs) (line 614) builds `deadlineSource args.MaxWaitMs` (line 619). It passes only `deadline.Token` into `client.GetAsync` with `ResponseHeadersRead` (lines 625 to 628), into `ReadAsStreamAsync` (line 599), and into each `ReadLineAsync` through `nextSseReader` (lines 543 to 547). `deadlineSource` (line 607) calls `CancelAfter` only when `MaxWaitMs` is `Some`, so with `MaxWaitMs = None` the token never fires.
- **The product passes no deadline.** [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) `complete` builds its stream arguments with `MaxWaitMs = None` (line 317). The console tool [Cloud Agents console](../../../../../src/CloudAgents.Console/Program.fs) `streamForResult` does the same (line 191). `createClient` (line 15) sets no `HttpClient.Timeout` of its own.
- **Our cancel is only a request to Cursor.** `runStream` in [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) registers `Async.OnCancel onCancel` (line 265). For a Cursor run, `onCancel` is `requestCancel` (line 76), which calls `AgentRunner.cancel` and so `CursorHttp.cancelRun`, a POST to the Cursor cancel door. The local stream ends only if Cursor then sends a `CANCELLED` event or closes the stream.
- **A failed or refused cancel is not acted on.** `logCancel` (line 68) writes a failed cancel to standard error and does not retry. A 409 answer becomes `run_not_cancellable` in `CursorHttp.cancelRun` (lines 642 and 661) and `Ok NotCancellable` in `CursorAdapter.cancelRun` (line 115), and `logCancel` ignores `NotCancellable`.
- **The run already has a cancellation token.** The Actor pool starts each Actor body with `row.cancel.Token` in [Core Actor pool](../../../../../src/Server/Core/CoreActorPool.fs) (lines 304 to 306). `runDrop` (line 107) and `clearLive` cancel that token. `runStream` reads it with `let! ct = Async.CancellationToken` (line 266). The stream arguments are built in `complete`, which runs inside the same Actor body.
- **The cancelled result already exists.** When `CursorHttp.streamRun` returns `Error "cancelled"`, `endedCancelled` in [Cursor adapter](../../../../../src/CloudAgents/Internal/CursorAdapter.fs) (line 126) treats it as cancelled without asking Cursor, and `streamStopped` emits `RunCancelled` and returns `ApiError("cancelled", ...)`. [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) `failedFromStream` maps that to `CompleteCancelled`.

Not confirmed:

- That a silent connection has left a live stream blocked. The case is suspected from reading the code, and no run has reproduced it.
- Whether `HttpClient`'s default 100-second timeout covers reading the body after `ResponseHeadersRead`. If it does, a blocked read would end after 100 seconds with a failure, not hang forever. Either way, our cancel does not stop the read today.
- How the test will reach a local server. `baseUrl` in [Cursor HTTP](../../../../../src/CloudAgents/Internal/CursorHttp.fs) (line 13) is a private constant, `https://api.cursor.com/v1`.

## Rules

- **Our cancel stops the read** — When the run's cancellation token is cancelled, a blocked live Cursor stream read ends promptly, and the stream returns the cancelled result.
- **Cancelled before timeout** — When the read throws, the result is `Error "cancelled"` if the run's token was cancelled, and `Error "timeout"` if the deadline fired. Check the run's token first.
- **Deadline unchanged** — A `MaxWaitMs` value still ends the stream as a timeout, as it does today.
- **Simple change** — Link the run's token with the deadline token. Do not add a new wait, a new loop, or a new thread.
- **No idle-read limit** — An idle-read limit is out of scope. Once our cancel stops the read, a silent connection lasts only until someone cancels.
- **Cancel POST unchanged** — Retrying a failed cancel POST and acting on a 409 answer are out of scope.
- **Targeted tests only** — The build runs targeted tests only. It does not run the full test suite.
- **Size** — This ticket changes at most about 10 distinct source files. Planning files do not count. The expected count is 8, or 9 if the test needs a project file line.

## Where the code is

1. **The stream read** — [Cursor HTTP](../../../../../src/CloudAgents/Internal/CursorHttp.fs) `streamRun`, `deadlineSource`, `readSuccessBody`, and `nextSseReader`. The `with` block returns `Error "timeout"` when `deadline.IsCancellationRequested`, and otherwise `Error $"Request failed: {ex.Message}"`.
2. **The arguments type** — `StreamArgs` in [Cloud Agents public types](../../../../../src/CloudAgents/PublicTypes.fs) (line 64) has `Config`, `AgentId`, `RunId`, and `MaxWaitMs`.
3. **The result mapping** — [Cursor adapter](../../../../../src/CloudAgents/Internal/CursorAdapter.fs) `endedCancelled` and `streamStopped`. They need no change if the stream returns `Error "cancelled"`.
4. **The Actor** — [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) `complete`, `streamUntilDone`, and `runStream`. The pool token is available inside the `async` of the Actor body.
5. **Places that build `StreamArgs`** — Each of these must pass the new field:
   - [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs) `complete` (line 317): the run's token.
   - [Cloud Agents console](../../../../../src/CloudAgents.Console/Program.fs) `streamForResult` (line 191): `CancellationToken.None`.
   - [Agent runner tests](../../../../../tests/CloudAgents.Tests/AgentRunnerTests.fs) (line 40): `CancellationToken.None`.
   - [Agent runner fake tests](../../../../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs) (lines 57, 76, and 220): `CancellationToken.None`.
   - [Reset between tests hang tests](../../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs) (line 43): `CancellationToken.None`.
6. **The fake** — `streamFake` in [Agent runner fake](../../../../../src/CloudAgents/AgentRunnerFake.fs) receives `StreamArgs` but does not build one. It already ends on its own cancel and generation checks from 01 — The reset between Server tests can hang. It needs no change.

## What to build

Make our cancel stop the local read of the live Cursor stream.

1. [x] **Token in the arguments** — Add a `CancellationToken` field to `StreamArgs` in [Cloud Agents public types](../../../../../src/CloudAgents/PublicTypes.fs), for example `CancelToken`. It holds the run's cancellation token.
2. [x] **Linked token in the stream** — In `streamRun` in [Cursor HTTP](../../../../../src/CloudAgents/Internal/CursorHttp.fs), create the token source with `CancellationTokenSource.CreateLinkedTokenSource` from the run's token, and apply `CancelAfter` for `MaxWaitMs` as `deadlineSource` does now. Pass that source's token to the request and the reads. In the `with` block, return `Error "cancelled"` when the run's token was cancelled, and `Error "timeout"` when the deadline fired.
3. [x] **The Actor passes its token** — In `complete` in [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs), pass the Actor body's cancellation token, read with `Async.CancellationToken`, in the new field. Every other place in Where the code is passes `CancellationToken.None`.
4. [x] **Test** — Add a targeted test in which a local HTTP server answers the stream request with headers and then never writes, so the read is blocked with `MaxWaitMs = None`. The test cancels the run's token and requires the stream to end with the cancelled result promptly, for example within 500 milliseconds. The test itself has a short bound, so that before the fix it fails instead of waiting forever. Show that the test fails before the fix and passes after it. To aim the stream at the local server, the build may add the smallest test-only seam for `baseUrl` inside [Cursor HTTP](../../../../../src/CloudAgents/Internal/CursorHttp.fs). The production address stays `https://api.cursor.com/v1`. If a seam would need a file outside the expected list, the build stops and reports.
5. [x] **Existing tests** — Run the Cloud Agents tests and the reset-between-tests hang tests with targeted filters, and report the result.

## Expected source files

- [Cloud Agents public types](../../../../../src/CloudAgents/PublicTypes.fs): the new `StreamArgs` field.
- [Cursor HTTP](../../../../../src/CloudAgents/Internal/CursorHttp.fs): the linked token, the cancelled result, and any test-only seam for `baseUrl`.
- [Run Agent Actor](../../../../../src/Server/RunAgentActor.fs): pass the run's token.
- [Cloud Agents console](../../../../../src/CloudAgents.Console/Program.fs): pass `CancellationToken.None`.
- [Agent runner tests](../../../../../tests/CloudAgents.Tests/AgentRunnerTests.fs): pass `CancellationToken.None`.
- [Agent runner fake tests](../../../../../tests/CloudAgents.Tests/AgentRunnerFakeTests.fs): pass `CancellationToken.None`.
- [Reset between tests hang tests](../../../../../tests/Server.Tests/ResetBetweenTestsHangTests.fs): pass `CancellationToken.None`.
- A test file for the new test, for example [Cursor HTTP JSON tests](../../../../../tests/CloudAgents.Tests/CursorHttpJsonTests.fs) or a new test file. A new test file also adds one line to its project file, which makes 9.

## See also

- [01 — The reset between Server tests can hang](../01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md)
- 02 — The Grok Bot fake can poll forever after a reset
- [Test reset hang map](../../map.md)
- [Test reset hang project](../../project.md)
