# 25 — Pace server functions

**Status:** `coded`
**Type:** coding
**Blocked by:** nothing
**Trial step:** 6. Next: [27 — Field test the Load trial sequence](27-field-test-the-load-trial-sequence.md).

**Binding arch:** [github-transport architecture](../arch.md), [core-refinement architecture](../../core-refinement/arch.md), [parse-thread architecture](../../parse-thread/arch.md).

## Context

Trial step 6. Server functions yield. The parse stack, the persist stack, and git Load's post-pull changed-list pass are in that set. Azure App Service Free plan is the budget: at most 60% CPU over a short window, and at most 5% CPU as a daily average. The daily average today is about 1%.

The life Workspace git Load spent 3.61 CPU minutes against a 3 CPU minute quota. One node per slice, then a yield, keeps a workspace walk inside the short window. A large pull, such as a stale HEAD across a restructure of hundreds of paths, or a first sync where every path counts as added, stays inside that short window.

`requeueOnUnparsed` stays false. Turning it back on is the re-enable ticket on [parse-thread](../../parse-thread/project.md). This ticket does not write that ticket and does not flip the flag.

## Current state

1. **Parse loop** — [ParseThread.fs](../../../src/Server/ParseThread.fs) `loop` sleeps after each `parseOne`. The next id runs after that sleep.
2. **Persist loop** — [PersistThread.fs](../../../src/Server/Core/PersistThread.fs) `loop` sleeps after each `runRequest`. The next job runs after that sleep.
3. **Post-pull pass** — [GithubTransportActor.fs](../../../src/Server/GithubTransportActor.fs) `lockMergeAndMark` calls [LazyLoadReconciliationServer.fs](../../../src/Server/LazyLoadReconciliationServer.fs) `reconcileFromChanges`. The pass sleeps after each Change order and after each notice.
4. **Flag** — `requeueOnUnparsed` is false in ParseThread.fs. Unparsed is still set. Those ids are not pushed by the child requeue.
5. **Slice sleep** — [ServerRunRegistry.fs](../../../src/Server/ServerRunRegistry.fs) `afterSlice` sleeps `sliceMilliseconds`, which is 100. A slice of up to 150 ms of CPU stays at the 60% line of a 5-minute window.
6. **Other paced walks** — `readDirInfoArtifacts` sleeps after each directory-file read. [WorkspaceGit.fs](../../../src/Server/WorkspaceGit.fs) `resolveUnmergedPaths` sleeps after each unmerged path. [WorkspaceWebDav.fs](../../../src/Server/WorkspaceWebDav.fs) `pacedEntries` sleeps after each listed entry.

## What to build

Each server walk works one small slice, then yields. The two loops and the post-pull pass are the call sites. A slice is one node for the loops, and one Change order or one notice for the post-pull pass. The yield is a sleep long enough that a burst of work stays under 60% CPU for the short window.

1. [x] Parse yield — `loop` sleeps after each `parseOne`. The next id runs after that sleep.
2. [x] Persist yield — `loop` sleeps after each `runOne`. The next job runs after that sleep.
3. [x] Post-pull yield — After the pull, `lockMergeAndMark` then `reconcileFromChanges` sleeps after each Change order and after each notice.
4. [x] Changed-list behavior — The pass creates File and missing Directory stubs at any depth, and moves and trashes nodes for deleted or renamed paths.
5. [x] Other hot loops — `readDirInfoArtifacts`, `resolveUnmergedPaths`, and `pacedEntries` take the same slice and sleep. The daily save walk and the AI extract pack write are [34 — Pace the daily save walk and AI extract pack write](34-pace-daily-save-and-ai-extract-pack.md).
6. [x] Budgets — The short window stays under 60% CPU. The daily average stays under 5% CPU.
7. [x] Flag stays off — Do not set `requeueOnUnparsed` to true.
8. [x] Test — A parse stack with two ids sleeps between them. A persist stack with two jobs sleeps between them. A post-pull pass with two Change orders sleeps between them. `requeueOnUnparsed` is still false.
