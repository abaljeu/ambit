# Gambol.Server.Tests

Category: Building block

See Also:

[Testing](testing.md): test method
[Gambol.Client](gambol-client.md)
[Gambol.Server](gambol-server.md)
[Gambol.CloudAgents](gambol-cloud-agents.md)
[Gambol.Shared](gambol-shared.md)
[Gambol.Shared.DotNet](gambol-shared-dotnet.md)
[Gambol.Shared.Documents](gambol-shared-documents.md)

xUnit tests for [Gambol.Server](gambol-server.md).

## Interface

[x] [Gambol.Server.Tests.fsproj](tests/Server.Tests/Gambol.Server.Tests.fsproj): xUnit
[x] [Server test reset](../../src/Server/ServerTestReset.fs) `resetBetweenTests` returns `Result<unit, string list>`.
[x] A wait that reaches 8000 ms returns `reset between tests timed out while waiting for` plus the wait name.
[x] An error result skips the agent-cache clear and the stored-table clear.
[x] `failOnResetBound` in [Test backend](../../tests/Server.Tests/TestBackend.fs) fails the test with those messages.

## Depends on

[x] References [Gambol.Client](gambol-client.md), [Gambol.Server](gambol-server.md), [Gambol.CloudAgents](gambol-cloud-agents.md), [Gambol.Shared](gambol-shared.md), [Gambol.Shared.DotNet](gambol-shared-dotnet.md), and [Gambol.Shared.Documents](gambol-shared-documents.md).
[x] Compiles helper files from [tests/Shared.Tests](tests/Shared.Tests) by link.
[x] Does not reference [Gambol.Shared.Tests](gambol-shared-tests.md).
