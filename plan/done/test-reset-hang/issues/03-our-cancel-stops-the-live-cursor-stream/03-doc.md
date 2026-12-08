Check: pass

# 03 — Our cancel stops the live Cursor stream

## 1. Current

[[../../../../../doc/current/gambol-cloud-agents.md]]

[x] `StreamArgs.CancelToken` holds the run cancellation token.
[x] `CursorHttp.streamRun` calls `StreamArgs.ServiceBaseUrl` when that field is `Some`.
[x] `CursorHttp.streamRun` calls `https://api.cursor.com/v1` when `StreamArgs.ServiceBaseUrl` is `None`.
[x] `CursorHttp.cancelAndDeadlineSource` links that token and calls `CancelAfter` when `MaxWaitMs` is present.
[x] `CursorHttp.streamRun` passes that linked token to the request and the reads.
[x] `CursorHttp.streamRun` checks `StreamArgs.CancelToken` before the deadline.
[x] `CursorHttp.streamRun` returns `Error "cancelled"` when that run token is cancelled.
[x] `CursorHttp.streamRun` returns `Error "timeout"` when the deadline fired and the run token stays open.
[x] These Cursor HTTP calls use `https://api.cursor.com/v1`:
    - `CursorHttp.listModels`
    - `CursorHttp.createAgent`
    - `CursorHttp.getRunStatus`
    - `CursorHttp.cancelRun`
[x] `RunAgentActor.complete` stores `Async.CancellationToken` on `StreamArgs.CancelToken`.
[x] `RunAgentActor.complete` sets `StreamArgs.ServiceBaseUrl` to `None`.
[x] `streamForResult` sets `StreamArgs.CancelToken` to `CancellationToken.None`.
[x] `streamForResult` sets `StreamArgs.ServiceBaseUrl` to `None`.

## 2. User

`doc/user` keeps its operating pages.

## 3. Found elsewhere

Found elsewhere files stay as they are.
