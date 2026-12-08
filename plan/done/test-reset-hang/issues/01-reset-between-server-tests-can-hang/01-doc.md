Check: pass

# 01 — The reset between Server tests can hang

## 1. Current

[[../../../../../doc/current/gambol-server-tests.md]]

[x] `resetBetweenTests` returns `Result<unit, string list>`.
[x] A wait that reaches 8000 ms names that wait.
[x] An error result skips the cache clear and the database clear.

[[../../../../../doc/current/gambol-cloud-agents.md]]

[x] `AgentRunnerFake` ends its stream when the fake changes, or at 30000 ms when `MaxWaitMs` is absent.

## 2. User

`doc/user` keeps its operating pages.

## 3. Found elsewhere
