Check: pass

# 02 — The Grok Bot fake can poll forever after a reset

## 1. Current

[[../../../../../doc/current/gambol-cloud-agents.md]]

[x] A successful `GrokBotRunner.setFake` or `GrokBotRunner.setFakeStream` raises the Grok Bot fake seam generation.
[x] `GrokBotFake` ends `waitUntil` and `streamFake` with the cancelled result when that generation differs.
[x] `GrokBotFake` ends those loops with `Error AgentError.Timeout` at 2000 ms when `MaxWaitMs` is absent.
[x] A passed `MaxWaitMs` on `GrokBotFake` stays the limit.

## 2. User

`doc/user` keeps its operating pages.

## 3. Found elsewhere

Found elsewhere files stay as they are.
