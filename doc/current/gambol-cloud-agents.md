# Gambol.CloudAgents

Category: Building block

See Also:

[Actors](actors.md)
[Gambol.Server](gambol-server.md)
[Gambol.CloudAgents.Console](gambol-cloud-agents-console.md)
[Gambol.CloudAgents.Tests](gambol-cloud-agents-tests.md)

This library talks to an external Agent.

## Role

[x] An Agent is not an Ambit Actor. Detail: [Actors](actors.md).
[x] [Gambol.Server](gambol-server.md) and [Gambol.CloudAgents.Console](gambol-cloud-agents-console.md) reference this project.

## Interface

[x] [Gambol.CloudAgents.fsproj](src/CloudAgents/Gambol.CloudAgents.fsproj): class library
[x] `AgentRunner` starts, polls, streams, and cancels a Cursor Agent.
[x] `GrokBotRunner` wakes, streams, and cancels a Grok bot.

## Parts

[x] Each runner has a fake for tests.
[x] `AgentRunnerFake` ends its stream when the fake changes.
[x] `AgentRunnerFake` ends its stream at 30000 ms when `MaxWaitMs` is absent.
[x] A successful `GrokBotRunner.setFake` or `GrokBotRunner.setFakeStream` raises the Grok Bot fake seam generation.
[x] `GrokBotFake` ends `waitUntil` and `streamFake` with the cancelled result when that generation differs.
[x] `GrokBotFake` ends those loops with `Error AgentError.Timeout` at 2000 ms when `MaxWaitMs` is absent.
[x] A passed `MaxWaitMs` on `AgentRunnerFake` or `GrokBotFake` stays the limit.
[x] `StreamArgs.CancelToken` in [Public types](src/CloudAgents/PublicTypes.fs) holds the run cancellation token.
[x] `CursorHttp.streamRun` calls `StreamArgs.ServiceBaseUrl` when that field is `Some`.
[x] `CursorHttp.streamRun` calls `https://api.cursor.com/v1` when `StreamArgs.ServiceBaseUrl` is `None`.
[x] `CursorHttp.cancelAndDeadlineSource` in [Cursor HTTP](src/CloudAgents/Internal/CursorHttp.fs) links `StreamArgs.CancelToken` and calls `CancelAfter` when `MaxWaitMs` is present.
[x] `CursorHttp.streamRun` passes that linked token to the request and the reads.
[x] `CursorHttp.streamRun` checks `StreamArgs.CancelToken` before the deadline.
[x] `CursorHttp.streamRun` returns `Error "cancelled"` when that run token is cancelled.
[x] `CursorHttp.streamRun` returns `Error "timeout"` when the deadline fired and the run token stays open.
[x] These Cursor HTTP calls use `https://api.cursor.com/v1`:
    - `CursorHttp.listModels`
    - `CursorHttp.createAgent`
    - `CursorHttp.getRunStatus`
    - `CursorHttp.cancelRun`
[x] `RunAgentActor.complete` in [Run Agent Actor](src/Server/RunAgentActor.fs) stores `Async.CancellationToken` on `StreamArgs.CancelToken`.
[x] `RunAgentActor.complete` sets `StreamArgs.ServiceBaseUrl` to `None`.
[x] `streamForResult` in [Cloud Agents console](src/CloudAgents.Console/Program.fs) sets `StreamArgs.CancelToken` to `CancellationToken.None`.
[x] `streamForResult` sets `StreamArgs.ServiceBaseUrl` to `None`.
