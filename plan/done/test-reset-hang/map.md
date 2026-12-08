# Test reset hang

## 1. Problem

The Server test suite sometimes hangs in the reset between tests. In one full-suite run, the test ``production events door replies unknown actor`` in `tests/Server.Tests/TestActorCommandErrorTests.fs` stopped inside `ServerTestReset.resetBetweenTests`, and `AgentRunnerFake.waitFakeStream` was on the stack. Two other full runs of the same code passed that test, so the hang is intermittent.

## 2. Solution

Find the real cause of the hang. Change the code so that the reset between tests cannot wait forever. When a wait does not end, the run fails loudly and names the wait. Add a test that would have caught the hang.

## 3. Scope

The reset between tests, the Server background work that the reset stops and joins, and the fake agent-runner stream. Product behavior outside tests stays unchanged.
