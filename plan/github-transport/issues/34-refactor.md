Check: pass

# 34 — Pace the daily save walk and AI extract pack write

Ticket: [34 — Pace the daily save walk and AI extract pack write](34-pace-daily-save-and-ai-extract-pack.md)

Spec: [github-transport spec](../spec.md)

Arch: [github-transport architecture](../arch.md)

## 1. Structure

[x] `DailyGitSave.walk` and `DailyGitSave.tryRun` delegate to `walkWithPace` and `tryRunWithPace` with `ServerRunRegistry.afterSlice`, keeping no duplicated walk logic.
[x] `AiExtractPack.write` and `AiExtractPack.packExtract` delegate to `writeWithPace` and `packExtractWithPace` with `ServerRunRegistry.afterSlice`; `writeWithPace` reuses `writeWith` and `graphWalk`.
[x] No `mutable`, no `ref`, no tabs, and no exceptions were introduced across the touched source and test files.
[x] Existing `[<Fact>]` tests in `AiExtractPackTests.fs` stayed untouched; total added or changed tests stay within the size limit (two new tests, one updated test).

## 2. Scan

[x] `python3 scripts/standards-scan.py` exited 0 with no findings.
[x] `src/Server/DailyGitSave.fs` is 130 lines (`walkWithPace` lines 78–95, 18 lines).
[x] `src/Server/AiExtractPack.fs` is 121 lines (`graphWalk` lines 46–52, 7 lines; `writeWith` lines 82–90, 9 lines; `packExtract` lines 112–121, 10 lines).
