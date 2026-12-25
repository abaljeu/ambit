# 21 — Warm markdown reload times out
**Status**: refactor
One job: A user Loads a File Node whose markdown already has outline children, and Parse finishes with the Nodes built instead of the message "change processing timed out".

Alan hit that message on 2026-12-25 while Loading a markdown File of about 30 KB on Azure. Cold Parse of a File of that size applies in about 170–180 ms. Warm reparse of a File that already has outline children emits non-append Replace ops, and each of those ops rebuilds the whole Graph.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[x] **Field report** — On 2026-12-25 Alan Loaded a markdown File of about 30 KB on Azure. The error is "change processing timed out".
[x] **Timeout source** — `CoreMailboxEvents.runBounded` in `src/Server/Core/CoreMailboxEvents.fs` returns `Error "change processing timed out"` when its Task does not finish within `ChangeProcessingTimeoutMs`, which is 8000.
[x] **Parse post** — `postParseOps` in `src/Server/ParseThread.fs` mints one Change with every op of the File and posts it with `CoreDoor.postGraphOnly`. On Error it posts `Notice.ParseFailed` with that text.
[x] **Warm Replace plan** — `replaceOps` in `src/Shared/documents/DocumentColdParse.fs` emits `Op.Replace(nodeId, remainingOld, newChildren)` when the remaining old child list differs from the new list. A File that already has outline children keeps those children in `remainingOld`.
[x] **Apply at index 0** — `applyReplace` in `src/Shared/History.fs` calls `GraphMutate.replace` with index 0. `Graph.replace` in `src/Shared/GraphOps.fs` forwards to that function.
[x] **Append gate** — `GraphMutate.replace` in `src/Shared/GraphMutate.fs` sets `isAppend` when `oldCount = 0 && index = childCount`. An append calls `GraphBuild.appendChildren`. Any other Replace called `GraphBuild.fromNodes` on the entire Graph.
[x] **Cold path** — Cold Parse of a File of about 30 KB builds about 1,100 Nodes and about 1,700 ops. Those Replace ops append onto empty child lists, so they take `appendChildren`. Apply stays about 170–180 ms even on a 300,000-node Graph.
[x] **Warm rebuild cost** — A warm rewrite of that File measured 41 rebuild Replace ops. Apply took 63.2 s on a 100,000-node Graph and 240 s on a 300,000-node Graph.
[x] **Graph indexes** — `Graph` in `src/Shared/Model.fs` holds `nodes`, `childMap`, `parentByChild`, `parentsByChild`, `ownerParentByChild`, `ownerParentsByChild`, and `focus`. `parentByChild` keeps the lowest parent id, and the first index on that parent. `parentsByChild` maps each child to every structural parent and that parent's first index. `ownerParentByChild` keeps the highest Owner parent id. `ownerParentsByChild` lists every Owner parent, and a repeated parent stays listed.
[x] **Replace focus** — `replaceChildren` in `src/Shared/GraphBuild.fs` keeps `graph.focus`. Live edits keep focus. `fromNodes` sets `focus = None`.
[x] **fromNodes maps** — `buildParentMaps` in `src/Shared/GraphBuild.fs` folds `childMap` in parent-id order. `addStructuralEdges` keeps the first parent and the first index. `addOwnerEdges` writes the last Owner parent and prepends each Owner parent onto `ownerParentsByChild`. `applyOwnerField` sets `node.owner` from `ownerParentByChild`, and keeps the prior `node.owner` when that child has no Owner edge. Root owner stays root.
[x] **Append helper** — `appendChildren` updates those same indexes for children appended at the end. Nothing is removed and no sibling index shifts.
[x] **Existing tests** — ``nested parse tail with many Replace ops stays responsive`` in `tests/Shared.Tests/LargeChangeApplyTests.fs` applies append Replace ops. ``ownerParentsByChild records an add, a second Owner, and a missing Owner`` in `tests/Shared.Tests/HistoryTests.fs` drops an Owner edge through a non-append Replace. ``Graph parent indexes match linear scans`` and ``Graph fromNodes is idempotent on shared-node graph`` in `tests/Shared.Tests/ModelTests.fs` check the rebuilt indexes.
[x] **Prior ticket** — [20 — Load of a mid-size markdown File times out](plan/parse-thread/issues/20-load-of-a-mid-size-markdown-file-times-out/20-load-of-a-mid-size-markdown-file-times-out-ticket.md) is Status `try`. That ticket scoped the ownership check. Cold Parse then called `fromNodes` 0 times. Warm non-append Replace still called `fromNodes`.

### Reference

[ ] [Bug-fix sequence](plan/context/bug-fix-sequence.md)
[ ] [20 — Timing](plan/parse-thread/issues/20-load-of-a-mid-size-markdown-file-times-out/20-timing.md) — one Owner-edge removal rebuild of `fromNodes` is 151 ms, 1,444 ms, and 22,060 ms at 10,000, 100,000, and 1,000,000 nodes.
[ ] `GLOSSARY.md` terms Load, Parse, File Node, Graph, Ref

## Do not load

[ ] `DocumentFormat.mergeReadResult`.
[ ] `ChangeProcessingTimeoutMs`.
[ ] File Parse chunking.
[ ] The ownership check that 20 — Load of a mid-size markdown File times out already scoped.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Build replaces the `GraphBuild.fromNodes` call in `GraphMutate.replace` with an incremental update of every derived index on `Graph`. The result matches `GraphBuild.fromNodes` on `nodes`, `childMap`, `parentByChild`, `parentsByChild`, `ownerParentByChild`, and `ownerParentsByChild`. `replaceChildren` keeps `focus`. `fromNodes` sets `focus = None`. Share helpers with `appendChildren` in `GraphBuild.fs` when that keeps the two paths on the same index rules. Write `21-build.md`.

Targeted tests. Run these.

- The new shared tests this build adds. They compare incremental `Graph.replace` with `GraphBuild.fromNodes` across removals, reorders, mid-list inserts, Owner/Ref transitions, multiple Owner parents, and removing the last Owner edge, and they apply a warm multi-Replace Change on a large nested Graph.
- `scripts/agent-test.sh --filter FullyQualifiedName~LargeChangeApply shared`
- `scripts/agent-test.sh --filter FullyQualifiedName~ownerParentsByChild shared`
- `scripts/agent-test.sh --filter FullyQualifiedName~Graph parent indexes shared`

## Outputs

[x] `src/Shared/GraphMutate.fs` — non-append `replace` updates the Graph indexes in place.
[x] `src/Shared/GraphBuild.fs` — the incremental Replace helper, if the shared index rules live with `appendChildren`.
[x] `tests/Shared.Tests/` — the new tests named in Process.
[x] ``Graph.replace matches fromNodes for non-append child-list edits`` observes `Graph.replace` through removals, reorders, mid-list inserts, Owner and Ref transitions, multiple Owner parents, and removing the last Owner edge; asserts `parentByChild`, `parentsByChild`, `ownerParentByChild`, and `ownerParentsByChild` match `Graph.fromNodes` on the same `nodes` and `childMap`.
[x] ``warm nested parse Replace Change stays responsive`` observes `Change.apply` on a Change whose `Op.Replace` ops carry non-empty `oldChildren`, on a large nested Graph; asserts elapsed time stays bounded and those indexes match `Graph.fromNodes`.
[x] `21-build.md` with the targeted test counts.

## Stop when

[x] Rewrite `21-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh --filter` for each test the ticket names.
[x] All executed tests pass.
[x] Rewrite `21-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
