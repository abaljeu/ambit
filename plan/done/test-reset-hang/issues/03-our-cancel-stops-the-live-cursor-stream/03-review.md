Check: pass

# 03 — Our cancel stops the live Cursor stream

Ticket: [[03-our-cancel-stops-the-live-cursor-stream-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is this branch against `origin/staging` at `324e02a0`, after the merge `7f71f5b2`. The ticket commit is `c6fbd444`. The tests ran on that merged tree.

The change as it stands:

- `StreamArgs.CancelToken` in `src/CloudAgents/PublicTypes.fs` holds the run cancellation token.
- `CursorHttp.deadlineSource` links that token and still calls `CancelAfter` for `MaxWaitMs`.
- `CursorHttp.streamRun` passes the linked token to the request and the reads.
- The `with` block returns `Error "cancelled"` when the run token is cancelled, and `Error "timeout"` when the deadline fired.
- `CursorHttp.setServiceBaseUrl` aims those requests at a test address. `None` restores `https://api.cursor.com/v1`.
- `RunAgentActor.complete` passes `Async.CancellationToken`.
- `streamForResult` in `src/CloudAgents.Console/Program.fs` passes `CancellationToken.None`.
- The three existing test builders pass `CancellationToken.None`.
- ``cancelled run token ends a silent cursor stream`` lives on `CursorStreamCancelTests` in `tests/CloudAgents.Tests/CursorHttpJsonTests.fs`.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure list is `CursorHttp.productionBaseUrl` (2 lines), `CursorHttp.serviceBaseUrl` (2 lines), `CursorHttp.setServiceBaseUrl` (7 lines), and `CursorHttp.deadlineSource` (9 lines). Each listed binding is 40 lines or under. The scan printed no long line, no file-size break, no PHRASE line, and no bare id.
- **Hard.** `CursorHttp.serviceBaseUrl` and `CursorHttp.setServiceBaseUrl` in `src/CloudAgents/Internal/CursorHttp.fs`. [F# source](../../../../../.agents/rules/fsharp-source.md) says "Use pure functional F#. Don't use mutable." `serviceBaseUrl` is a `ref` cell. `setServiceBaseUrl` assigns that cell. The stored address starts as `https://api.cursor.com/v1`.
- **Judgement.** Mysterious Name. [Smell baseline](../../../../../plan/context/SMELLS.md). `CursorHttp.deadlineSource` links the run token and the wait in one source: `let source = CancellationTokenSource.CreateLinkedTokenSource cancel`. `CursorHttp.streamRun` names that source `deadline`.
- **Core API.** The diff leaves EventId and the Core event serial.

## 2. Spec

- **Spec file.** `plan/test-reset-hang/spec.md` is absent. The ticket is the spec.
- **Our cancel stops the read.** `RunAgentActor.complete` reads `Async.CancellationToken` and stores it on `StreamArgs.CancelToken`. `CoreActorPool.runSchedule` starts that async with `row.cancel.Token`. `CursorHttp.streamRun` passes the linked token into `GetAsync`, `readSuccessBody`, and `nextSseReader`. ``cancelled run token ends a silent cursor stream`` blocks after the headers with `MaxWaitMs = None`, cancels the run token, and requires `Error "cancelled"`.
- **Cancelled before timeout.** `CursorHttp.streamRun` checks `args.CancelToken.IsCancellationRequested` and then `deadline.IsCancellationRequested`. A cancelled run token returns `Error "cancelled"`. A fired deadline returns `Error "timeout"`.
- **Deadline unchanged.** `CursorHttp.deadlineSource` calls `CancelAfter` when `MaxWaitMs` is `Some`. That source is the token the request and the reads use.
- **Simple change.** `CursorHttp.deadlineSource` builds one linked source. `CursorHttp.streamRun` adds no wait, no loop, and no thread.
- **No idle-read limit.** `CursorHttp.deadlineSource` arms `CancelAfter` only from `MaxWaitMs`.
- **Cancel POST unchanged.** `CursorHttp.cancelRun` still posts once and still returns `Error "run_not_cancellable"` on 409. `RunAgentActor.logCancel` still ignores `Ok NotCancellable`. The host of that POST now comes from `serviceBaseUrl`, whose production value is `https://api.cursor.com/v1`.
- **Size.** Eight source files: `src/CloudAgents/PublicTypes.fs`, `src/CloudAgents/Internal/CursorHttp.fs`, `src/Server/RunAgentActor.fs`, `src/CloudAgents.Console/Program.fs`, `tests/CloudAgents.Tests/AgentRunnerTests.fs`, `tests/CloudAgents.Tests/AgentRunnerFakeTests.fs`, `tests/CloudAgents.Tests/CursorHttpJsonTests.fs`, and `tests/Server.Tests/ResetBetweenTestsHangTests.fs`.
- No findings.

## 3. Arch

- **Arch file.** `plan/test-reset-hang/arch.md` is absent. [Test reset hang map](../../map.md) section 3 names the reset, the Server background work, and the fake agent-runner stream.
- **Paths.** The ticket names `CursorHttp.streamRun`, `CursorHttp.deadlineSource`, `CursorHttp.readSuccessBody`, `CursorHttp.nextSseReader`, `StreamArgs`, `RunAgentActor.complete`, and the `StreamArgs` builders. The diff edits those files.
- No Blocker.

## 4. Tests

- **Suite.** `scripts/check-test.sh 3554` printed `DONE` and `/tmp/ambit-full-suite-20261208-220428.log`. The log ends with `full suite finished`.
- **Server.** `tests/Server.Tests` passed 825, failed 0, skipped 1. The skip is ``Change.upload structure persistence preserves existing file mtime``. Duration 3 m 51 s.
- **Shared.** `tests/Shared.Tests` passed 1953, failed 0, skipped 4. The skips are ``listForPush without git still returns walk``, ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, and ``planServerFilePresentOps transitions only matching absent files``. Duration 30 s.
- **Cloud Agents.** `dotnet test tests/CloudAgents.Tests --filter FullyQualifiedName~Gambol.CloudAgents.Tests` passed 64, failed 0. Duration 1 s. The full suite command covers Server and Shared.
- **Outputs.** ``cancelled run token ends a silent cursor stream`` passed in 36 ms. `serveSilentBody` writes the headers and then waits. The test waits until `headersSent` is set, cancels the run token, requires `worker.Join(500)`, and requires `Error "cancelled"`.
- **Build red run.** `03-build.md` records that same test failing before the linked token. Message: `silent stream still reading after cancel`. Duration 537 ms.
- **Helper.** `readRequestHeaders`, `writeSilentHeaders`, and `serveSilentBody` live in `tests/CloudAgents.Tests/CursorHttpJsonTests.fs` on `CursorStreamCancelTests`.
- **Helper.** `CursorHttp.setServiceBaseUrl` and `CursorHttp.streamRun` live in `src/CloudAgents/Internal/CursorHttp.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.
