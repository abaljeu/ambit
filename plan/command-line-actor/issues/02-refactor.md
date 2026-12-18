Check: pass

# 02 — The actor runs the command in the node directory

Ticket: [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md)

Spec: [Command-line actor](../spec.md)

Arch: [Command-line actor architecture](../arch.md)

Review: [02 — Review](02-review.md)

## 1. Queue dispatch

[x] Extracted `queueAdmittedCommand` (lines 193-207, 15 lines) in `src/Server/Core/CoreMailboxActors.fs` beside `queueAdmittedTest`, `queueAdmittedQuery`, and `queueAdmittedAi`, reducing `admittedQueue` to 22 lines (lines 219-240).

## 2. Command preparation

[x] Factored `isInaccessible` inside `prepareRun` (lines 130-151, 22 lines) in `src/Server/CommandActor.fs` instead of repeating the inaccessible-document call across `focusId` and `runDefinitionId`.

## 3. Tests

[x] `scripts/agent-test.sh` passed 11/11 in `CommandActorTests|GrokBotSettingsTests` (`tests/Server.Tests`).

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] Every added or modified binding stays at 30 lines or fewer (`functionActorAt` 30 lines, `admittedQueue` 22 lines, `prepareRun` 22 lines, `resolveWorkingDirectory` 20 lines, `postErrorClass` 19 lines, `productionRunner` 17 lines, `queueAdmittedCommand` 15 lines).

## 5. Next

[x] The ticket Status is `review`.
