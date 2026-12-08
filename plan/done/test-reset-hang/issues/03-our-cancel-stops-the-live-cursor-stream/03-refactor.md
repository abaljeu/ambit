Check: pass

# 03 — Our cancel stops the live Cursor stream

Ticket: [03 — Our cancel stops the live Cursor stream](03-our-cancel-stops-the-live-cursor-stream-ticket.md)

Spec: the ticket is the spec.

Arch: [Test reset hang map](../../map.md)

Review: [03 — Our cancel stops the live Cursor stream](03-review.md)

## 1. Change

- `StreamArgs.ServiceBaseUrl` in [Public types](../../../../../src/CloudAgents/PublicTypes.fs) holds the service address.
- `None` selects `https://api.cursor.com/v1`.
- `CursorHttp.streamRun` reads that field.
- `CursorHttp.listModels`, `CursorHttp.createAgent`, `CursorHttp.getRunStatus`, and `CursorHttp.cancelRun` use `productionBaseUrl`.
- ``cancelled run token ends a silent cursor stream`` sets `ServiceBaseUrl` to the local listener.
- The other `StreamArgs` builders set `ServiceBaseUrl` to `None`.

## 2. Hard finding

- The review Hard finding was the mutable `CursorHttp.serviceBaseUrl` cell and `CursorHttp.setServiceBaseUrl`.
- [F# source](../../../../../.agents/rules/fsharp-source.md) says "Use pure functional F#. Don't use mutable."
- The service address is now the immutable field `StreamArgs.ServiceBaseUrl`.
- Optional arguments belong on type members, so the address stays on `StreamArgs`.
- `CursorHttp` keeps `listModels`, `createAgent`, `getRunStatus`, `streamRun`, and `cancelRun`.

## 3. Judgement

- The review Mysterious Name finding was `CursorHttp.deadlineSource` and the `deadline` binding in `CursorHttp.streamRun`.
- [Smell baseline](../../../../../plan/context/SMELLS.md).
- The function name is `cancelAndDeadlineSource`.
- The binding name is `cancelAndDeadline`.
- That source links the run token and calls `CancelAfter` for `MaxWaitMs`.

## 4. Tests

- `dotnet test` on [Cloud Agents tests](../../../../../tests/CloudAgents.Tests/Gambol.CloudAgents.Tests.fsproj) with filter `DisplayName~cancelled run token` passed 1, failed 0. Duration 35 ms.
- That run is ``cancelled run token ends a silent cursor stream``.
- `dotnet test` on that project with filter `FullyQualifiedName~Gambol.CloudAgents.Tests` passed 64, failed 0. Duration 1 s.
- `dotnet test` on [Server tests](../../../../../tests/Server.Tests/Gambol.Server.Tests.fsproj) with filter `FullyQualifiedName~ResetBetweenTestsHangTests` passed 2, failed 0. Duration 8 s.

## 5. Scan

- `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
- `cancelAndDeadlineSource` is 9 lines. `streamRun` is 37 lines. `productionBaseUrl` is 2 lines.
