Check: pass

# 34 — Pace the daily save walk and AI extract pack write

Ticket: [34 — Pace the daily save walk and AI extract pack write](34-pace-daily-save-and-ai-extract-pack.md)

## Changes

[x] `src/Server/DailyGitSave.fs`: added `internal walkWithPace` and `internal tryRunWithPace`; `walkWithPace` calls `afterSlice ()` after each committed repository root; `walk` and `tryRun` delegate with `ServerRunRegistry.afterSlice`.
[x] `src/Server/AiExtractPack.fs`: added `internal ExtractWalk`, `private graphWalk`, `internal writeWith`, `internal writeWithPace`, and `internal packExtractWithPace`; `writePresent` calls `walk.afterSlice ()` after each child; `write` and `packExtract` delegate with `ServerRunRegistry.afterSlice`.
[x] `tests/Server.Tests/DailyGitSaveTests.fs`: switched ``walk commitAll DataDir then immediate child`` to `DailyGitSave.tryRunWithPace ignore` and added ``walk sleeps between two roots``.
[x] `tests/Server.Tests/AiExtractPackTests.fs`: added ``writePresent sleeps between two children``, asserting pacing between `first` and `second`, after `second`, and output parity with `writeWithPace ignore`.
[x] `tests/Server.Tests/AgentGrokBotStreamTests.fs`: switched private `packedExtract` helper to `AiExtractPack.packExtractWithPace ignore`.

## Tests

[x] Red: `scripts/agent-test.sh --filter "FullyQualifiedName~walk sleeps between two roots" server` failed (`Expected: [Tuple (True, False), Tuple (True, True)]`, `Actual: []`).
[x] Green: `scripts/agent-test.sh --filter "FullyQualifiedName~DailyGitSaveTests|FullyQualifiedName~writePresent sleeps between two children" server` passed all 16 `DailyGitSaveTests` and failed Red on ``writePresent sleeps between two children`` (`Actual: ["visit:zoom", "visit:first", "visit:second"]`).
[x] Green: `scripts/agent-test.sh --filter "FullyQualifiedName~AiExtractPackTests|FullyQualifiedName~AgentAskTests|FullyQualifiedName~AgentGrokBotStreamTests" server` passed 24, failed 0, skipped 0, duration 8 s.
[x] Mapped: `scripts/agent-test.sh` (`AgentGrokBotStreamTests|AiExtractPackTests|DailyGitSaveTests`) passed 34, failed 0, skipped 0, duration 6 s.
