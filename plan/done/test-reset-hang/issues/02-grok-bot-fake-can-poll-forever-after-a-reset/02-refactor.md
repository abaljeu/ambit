Check: pass

# 02 — The Grok Bot fake can poll forever after a reset

Ticket: [02 — The Grok Bot fake can poll forever after a reset](02-grok-bot-fake-can-poll-forever-after-a-reset-ticket.md)

Spec: the ticket is the spec.

Arch: [Test reset hang map](../../map.md)

Review: [02 — The Grok Bot fake can poll forever after a reset](02-review.md)

## 1. Change

- `GrokBotFake.waitUntil` calls `loopStop` once on each pass.
- That call passes `streamGeneration`, the generation `streamFake` captured and `finishFromStatus` forwards.
- `loopStop` returns `cancelledRun ()` when that generation differs or the session is cancelled.
- `loopStop` returns `Error AgentError.Timeout` when the cap passes.
- `streamFake` reads the generation at its start and passes that value into `finishFromStatus`.

## 2. Hard finding

- The review Hard finding was [Refer by name](../../../../../.agents/rules/refer-by-name.md).
- The ticket named Ticket 01 — The reset between Server tests can hang by number alone on lines 26, 31, 44, and 54.
- Each of those lines now carries the title Ticket 01 — The reset between Server tests can hang.

## 3. Judgement

- The review Overcomplication finding was two `loopStop` calls in one `waitUntil` pass.
- `seamGeneration` only increases. `streamGeneration` is the earlier read, so a bump fails that single call.
- The review Mysterious Name finding was the parameter `fromStream`.
- The parameter name is `streamGeneration`.

## 4. Tests

- `dotnet test` on [CloudAgents tests](../../../../../tests/CloudAgents.Tests/Gambol.CloudAgents.Tests.fsproj) with filter `FullyQualifiedName~GrokBotOneshotTests` passed 14, failed 0, skipped 0. Duration 317 ms.
- That run includes ``cleared fake stream with no result ends cancelled``.
- That run includes ``empty Done keeps listening for a later inbound chunk`` and ``live cancel mid inbound is cancelled not Finish``.

## 5. Scan

- `python3 scripts/standards-scan.py` exited 0.
- `waitUntil` is 23 lines. `loopStop` is 13 lines.
