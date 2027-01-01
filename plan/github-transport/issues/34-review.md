# 34 — Pace the daily save walk and AI extract pack write

Ticket: [[34-pace-daily-save-and-ai-extract-pack.md]]
Spec: [[../spec.md]]
Arch: [[../arch.md]]

The range is branch `ticket-34-pace-daily-save-and-extract-pack` against `origin/staging` (`9112067`), commit `e6b509b`. `DailyGitSave.walk` in [Daily git save](../../../src/Server/DailyGitSave.fs) sleeps with `ServerRunRegistry.afterSlice` after each committed repository root, and `AiExtractPack` `writePresent` in [AI extract pack](../../../src/Server/AiExtractPack.fs) sleeps with `ServerRunRegistry.afterSlice` after each child.

## 1. Standards

- `python3 scripts/standards-scan.py --diff origin/staging` exited 0 with no findings.
- `src/Server/DailyGitSave.fs` is 130 lines (`walkWithPace` lines 78–95, 18 lines).
- `src/Server/AiExtractPack.fs` is 121 lines (`graphWalk` lines 46–52, 7 lines; `writeWith` lines 82–90, 9 lines; `packExtract` lines 112–121, 10 lines).
- No `mutable`, no `ref`, no tabs, and no exceptions were introduced across touched source and test files.

## 2. Spec

- No findings.
- Daily save yield holds: `DailyGitSave.walkWithPace` calls `afterSlice ()` after each `commitRoot` succeeds and before recursing to the next root; `walk` and `tryRun` delegate with `ServerRunRegistry.afterSlice`.
- Extract pack yield holds: `AiExtractPack` `writePresent` calls `walk.afterSlice ()` after each child; `write` and `packExtract` delegate with `ServerRunRegistry.afterSlice`.
- Output unchanged holds: ``writePresent sleeps between two children`` asserts equality with `writeWithPace ignore`, and both `DailyGitSaveTests` multi-root tests assert both commits carry `DailyGitSave.commitMessage`.
- Azure CPU pacing matches the pattern established in [25 — Pace server functions](25-pace-server-functions.md).

## 3. Arch

- No findings.
- Pacing stays inside `src/Server/DailyGitSave.fs` and `src/Server/AiExtractPack.fs` using `ServerRunRegistry.afterSlice`, preserving existing seams and keeping `src/Server/ServerRunRegistry.fs` unchanged.

## 4. Tests

- ``walk sleeps between two roots`` in `tests/Server.Tests/DailyGitSaveTests.fs` asserts `afterSlice` observed `(true, false)` after committing `DataDir` and before committing `home`, then `(true, true)` after committing `home`, and both commit subjects match `DailyGitSave.commitMessage`.
- ``walk commitAll DataDir then immediate child`` in `tests/Server.Tests/DailyGitSaveTests.fs` injects `ignore` via `DailyGitSave.tryRunWithPace`.
- ``writePresent sleeps between two children`` in `tests/Server.Tests/AiExtractPackTests.fs` asserts `["visit:zoom"; "visit:first"; "pace"; "visit:second"; "pace"]` and output parity with `AiExtractPack.writeWithPace ignore`.
- `packedExtract` in `tests/Server.Tests/AgentGrokBotStreamTests.fs` injects `ignore` via `AiExtractPack.packExtractWithPace`.
- Mapped run `scripts/agent-test.sh` passed 34, failed 0, skipped 0 (6 s).
- Full suite `scripts/agent-test.sh --full` (`scripts/check-test.sh 82536`) printed `DONE` and `/tmp/ambit-full-suite-20270101-213433.log`, ending `full suite finished`.
- `tests/Server.Tests` passed 868, skipped 1, failed 0, total 869 (1 m 59 s). The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 2006, skipped 4, failed 0, total 2010 (37 s). The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``listForPush without git still returns walk``, and ``recover silently drops a stale Replace and freezes the parent's children empty``.

## 5. Miss

- No findings.

## 6. Found elsewhere
"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.
