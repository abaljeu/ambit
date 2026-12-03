# 34 — Pace the daily save walk and AI extract pack write

**Status:** `defined`
**Type:** coding
**Blocked by:** nothing

**Binding arch:** [github-transport architecture](../arch.md).

## Context

[25 — Pace server functions](25-pace-server-functions.md) paces the parse loop, the persist loop, the post-pull pass, and three other walks. Two server walks still run in one turn. Azure App Service Free plan is the budget: at most 60% CPU over a short window, and at most 5% CPU as a daily average.

## Current state

1. **Daily save walk** — [DailyGitSave.fs](../../../src/Server/DailyGitSave.fs) `walk` visits every root in one turn, with no sleep between roots.
2. **AI extract pack write** — [AiExtractPack.fs](../../../src/Server/AiExtractPack.fs) `writePresent` visits every child in one turn, with no sleep between children.
3. **Slice sleep** — [ServerRunRegistry.fs](../../../src/Server/ServerRunRegistry.fs) `afterSlice` sleeps `sliceMilliseconds`, which is 100.

## What to build

1. [ ] Daily save yield — `walk` calls `afterSlice` after each root.
2. [ ] Extract pack yield — `writePresent` calls `afterSlice` after each child.
3. [ ] Output unchanged — Each walk produces the same result as before.
4. [ ] Test — Each walk with two items sleeps between them. Tests inject a no-op sleep elsewhere.
