Check: pass

# 02 — The Grok Bot fake can poll forever after a reset

Ticket: [[02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is this branch against `origin/staging`, after a merge of `origin/staging`. The tests ran on that tree.

The change as it stands:

- `GrokBotFake.trySet` and `GrokBotFake.trySetStream` raise `seamGeneration` on success.
- `GrokBotFake.waitUntil` and `GrokBotFake.streamFake` read the generation at the start of the loop.
- `GrokBotFake.loopStop` returns `cancelledRun ()` when the generation differs.
- `GrokBotFake.loopStop` returns `Error AgentError.Timeout` when the cap passes.
- `GrokBotFake.pastDeadline` uses `fakeStreamCapMs` of 2000 when `MaxWaitMs` is `None`. A passed `Some` value stays that limit.
- `GrokBotRunner.fakeStreamPollCount` exposes `pollCount`.
- ``cleared fake stream with no result ends cancelled`` clears the fake while that stream is polling.

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. The printed hits are the Hard item. The measure list is bindings of 40 lines or under. The scan printed no long line and no file-size break.
- **Hard.** [Refer by name](../../../../../.agents/rules/refer-by-name.md) says to include a name with every number. `02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md` names [01 — The reset between Server tests can hang](../01-reset-between-server-tests-can-hang/01-reset-between-server-tests-can-hang-ticket.md) by number alone on lines 26, 31, 44, and 54.
- **Judgement.** Overcomplication. [Smell baseline](../../../../../plan/context/SMELLS.md). `GrokBotFake.waitUntil` calls `loopStop` twice in one pass. The first call passes `fromStream`. The second call passes the generation `waitUntil` just read. `seamGeneration` only increases, and `fromStream` is the earlier read, so a bump fails the first call. The second call returns the same stop.
- **Judgement.** Mysterious Name. Smell baseline. `fromStream` in `GrokBotFake.waitUntil` holds the generation `streamFake` captured. The name reads as a stream value.
- **Core API.** The diff leaves EventId and the Core event serial.

## 2. Spec

- **Spec file.** `plan/test-reset-hang/spec.md` is absent. The ticket is the spec.
- **Replaced or reset fake ends the loops.** `GrokBotFake.trySet` and `GrokBotFake.trySetStream` raise `seamGeneration`. `GrokBotFake.streamFake` and `GrokBotFake.waitUntil` pass a remembered generation to `GrokBotFake.loopStop`. A difference returns `cancelledRun ()`.
- **Hard cap.** `GrokBotFake.fakeStreamCapMs` is 2000. `GrokBotFake.pastDeadline` uses that cap when `MaxWaitMs` is `None`, and uses the passed `Some` value when the caller sets one. `GrokBotFake.loopStop` returns `Error AgentError.Timeout` when that deadline passes.
- **Test catches a clear.** ``cleared fake stream with no result ends cancelled`` starts `GrokBotRunner.streamUntilComplete` with `MaxWaitMs = None` and no stored result, waits until `GrokBotRunner.fakeStreamPollCount` moves, calls `GrokBotRunner.setFake None`, and requires the cancelled result from `Join 500`.
- **Product unchanged.** `GrokBotRunner.streamUntilComplete` still calls `GrokBotFake.streamFake` when a fake handler is set, and `Internal.GrokBotAdapter.streamRun` on the live path. The cap lives in `GrokBotFake.pastDeadline`.
- **Size.** Source files: `src/CloudAgents/GrokBotFake.fs` and `src/CloudAgents/GrokBotRunner.fs`. Test file: `tests/CloudAgents.Tests/GrokBotOneshotTests.fs`.
- No findings.

## 3. Arch

- **Arch file.** `plan/test-reset-hang/arch.md` is absent. [Test reset hang map](../../map.md) section 3 names the reset, the Server background work, and the fake agent-runner stream.
- **Paths.** The diff edits `GrokBotFake`, `GrokBotRunner`, and `GrokBotOneshotTests`. Those are the files the ticket names.
- No Blocker.

## 4. Tests

- **Suite.** `scripts/check-test.sh 3174` prints `DONE` and `/tmp/ambit-full-suite-20261208-202003.log`. The log ends with `full suite finished`.
- **Server.** `tests/Server.Tests` passed 825, failed 0, skipped 1. The skip is ``Change.upload structure persistence preserves existing file mtime``. Duration 3 m 37 s.
- **Shared.** `tests/Shared.Tests` passed 1953, failed 0, skipped 4. The skips are ``listForPush without git still returns walk``, ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, and ``planServerFilePresentOps transitions only matching absent files``. Duration 31 s.
- **Targeted.** `dotnet test` on [CloudAgents tests](../../../../../tests/CloudAgents.Tests/Gambol.CloudAgents.Tests.fsproj) with filter `FullyQualifiedName~GrokBotOneshotTests` passed 14, failed 0. Duration 0.76 s.
- **Cap neighbors.** ``empty Done keeps listening for a later inbound chunk`` passed in 14 ms. ``live cancel mid inbound is cancelled not Finish`` passed in 11 ms. Both call `GrokBotRunner.setFake None` and then stream with `MaxWaitMs = None`. The cap stays 2000.
- **Outputs.** ``cleared fake stream with no result ends cancelled`` passed in 22 ms. `waitUntilPolled` waits until `fakeStreamPollCount` moves. The test then calls `GrokBotRunner.setFake None`, requires `Join 500`, and requires `recordCancelOutcome` to store `cancelled`. `recordCancelOutcome` stores `cancelled` only for `ApiError("cancelled", _)`.
- **Build red run.** `02-build.md` records the same test failing before the generation counter and the cap. Message: `fake stream still polling after the fake was cleared`. Duration 534 ms.
- **Helper.** `streamArgs`, `sampleResult`, `recordCancelOutcome`, and `waitUntilPolled` live in `tests/CloudAgents.Tests/GrokBotOneshotTests.fs`.
- **Helper.** `GrokBotRunner.setFake`, `GrokBotRunner.fakeStreamPollCount`, and `GrokBotRunner.streamUntilComplete` live in `src/CloudAgents/GrokBotRunner.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** [Agent test script](../../../../../scripts/agent-test.sh) `--filter` runs Server tests and Shared tests. A Grok Bot filter in CloudAgents tests has no case there.
- **Fix.** Accept a CloudAgents target in that filter case.
- **Accepted.** The script's `--filter` case names `server`, `shared`, and `both`. This ticket leaves the script. The targeted run used `dotnet test` on the CloudAgents test project.
