# 34 — Pace the daily save walk and AI extract pack write

**Status:** `review`
**Type:** coding
**Blocked by:** nothing

**Binding arch:** [github-transport architecture](../arch.md).

## Context

[25 — Pace server functions](25-pace-server-functions.md) paces the parse loop, the persist loop, the post-pull pass, and three other walks. Two server walks still run in one turn. Azure App Service Free plan is the budget: at most 60% CPU over a short window, and at most 5% CPU as a daily average.

## Current state

1. **Daily save walk** — [DailyGitSave.fs](../../../src/Server/DailyGitSave.fs) `walk` calls `walkWithPace ServerRunRegistry.afterSlice`, sleeping after each committed root.
2. **AI extract pack write** — [AiExtractPack.fs](../../../src/Server/AiExtractPack.fs) `writePresent` calls `walk.afterSlice ()` after each child, with `write` and `packExtract` supplying `ServerRunRegistry.afterSlice`.
3. **Slice sleep** — [ServerRunRegistry.fs](../../../src/Server/ServerRunRegistry.fs) `afterSlice` sleeps `sliceMilliseconds`, which is 100.

## What to build

1. [x] Daily save yield — `walk` calls `afterSlice` after each root.
2. [x] Extract pack yield — `writePresent` calls `afterSlice` after each child.
3. [x] Output unchanged — Each walk produces the same result as before.
4. [x] Test — Each walk with two items sleeps between them. Tests inject a no-op sleep elsewhere.
