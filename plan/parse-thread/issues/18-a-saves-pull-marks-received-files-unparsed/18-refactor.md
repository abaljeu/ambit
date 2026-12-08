# 18 — A Save's pull marks received files Unparsed

Ticket: [18 — A Save's pull marks received files Unparsed](18-a-saves-pull-marks-received-files-unparsed-ticket.md)

Spec: [Parse thread spec](../../spec.md)

Arch: [Parse thread architecture](../../arch.md)

Review: [18 — A Save's pull marks received files Unparsed](18-review.md)

Check: pass

## 1. Argument Count

[x] `runSaveUntilPush` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` takes `SavePullRun`, `pull`, and `check`.
[x] `SavePullRun` holds `dataDir`, `host`, `changes`, and `focusId`.
[x] `savePullRun` builds that record. It takes those four values.
[x] The git root stays at each test. That test builds `pull` from the root.
[x] `runSaveUntilPush` still calls `GithubTransportActor.runSave`, then asserts the push list `[ "push" ]`.
[x] The four Save pull tests pass the same pull and the same check as before.

## 2. Suite

[x] `scripts/agent-test.sh --filter FullyQualifiedName~GithubTransportLoadPullTests server` passed 16, failed 0, skipped 0.
[x] `scripts/agent-test.sh --full` wrote `/tmp/ambit-full-suite-20261208-181520.log`. The log ends `full suite finished`.
[x] `scripts/check-test.sh` on that run printed `Permission denied`.
[x] Server passed 817, failed 0, skipped 1, total 818.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1953, failed 0, skipped 4, total 1957.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``

## 3. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0 and printed no lines.
