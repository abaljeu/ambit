# 21 — Fill-only Want installs

Check: pass

Ticket: [21 — Fill-only Want installs](21-fill-only-want-installs-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

Review: [21 — Fill-only Want installs](21-review.md)

## Stage

[x] Stage is refactor in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. Held child list

[x] ``installWantAnswer returns Ok and keeps the held child list`` in `tests/Shared.Tests/WantTests.fs` calls `ResidentProjection.installWantAnswer`.
[x] The result is `Ok`.
[x] `Graph.children` for that parent stays the held list `[]`.
[x] The missing child id stays off `installed.nodes`.

## 2. Zoom fixture

[x] `zoomHelloSib` and `middleSplitOps` are in `tests/Shared.Tests/SplitOriginFixtures.fs`.
[x] `tests/Shared.Tests/Gambol.Shared.Tests.fsproj` compiles that file.
[x] `tests/Server.Tests/Gambol.Server.Tests.fsproj` compiles that file with Compile Include, the same link as `VmTestHelpers.fs`.
[x] ``PollDone keeps the Enter row selected when a Want answer is stale`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `zoomHelloSib` and `middleSplitOps`.
[x] `tests/Shared.Tests/SplitOriginTraceTests.fs` calls `zoomHelloSib` and `middleSplitOps`.
[x] The second edit `Op.SetText` on the suffix stays in the Server fact.

## 3. Doc step

[x] `doc/current/browser.md` stays for the doc step.

## 4. Overview

[x] [Projects overview](../../index.md) keeps [20 — Apply own persist notices during a Poll](../20-apply-own-persist-notices-during-a-poll/20-apply-own-persist-notices-during-a-poll-ticket.md) as the next ticket.

## 5. Tests

[x] `scripts/agent-test.sh --filter` on `tests/Shared.Tests` for `SplitOriginTraceTests` and ``installWantAnswer returns Ok and keeps the held child list`` passed 7, failed 0.
[x] `scripts/agent-test.sh --filter` on `tests/Server.Tests` for ``PollDone keeps the Enter row selected when a Want answer is stale`` passed 1, failed 0.
