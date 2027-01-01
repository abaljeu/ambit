# 24 — Linear large Replace index and validation
**Status**: try
One job: The Server and Shared Graph apply a single non-append `Op.Replace` on a parent with thousands of Children in `O(k log k)` time instead of `O(k^2)`, so wide sibling edits and large chunked File Parses stay well under the 8,000 ms bound even near the 50,000 UTF-16 code-unit cap. Story path 17 **Emit Changes** in [Parse thread architecture](plan/parse-thread/arch.md), [Parse thread spec](plan/parse-thread/spec.md) item 11 **Graph indexes**, and the Found elsewhere item from [22 — Pace File Parse posts in ownership-complete chunks](../22-pace-file-parse-posts-in-ownership-complete-chunks/22-pace-file-parse-posts-in-ownership-complete-chunks-ticket.md) are the reason.

Type: coding
Blockers: none

## Inputs

### Working

[x] **Owner count inner scan** — `ownerEdgesTo` (lines 484–492), `updateChildOwners` (lines 530–546), and `replaceOwnerMaps` (lines 579–592) in `src/Shared/GraphBuild.fs`: `replaceOwnerMaps` folds over `affected` (`k` ids) and calls `ownerEdgesTo childId updatedChildren` (`O(k)` scan) on each, making `GraphBuild.replaceChildren` `O(k^2)`. Precomputing `Map<NodeId, int>` of `Ownership.Owner` counts from `updatedChildren` once reduces this to `O(k log k)`.
[x] **Introduced children scan in GraphQuery** — `GraphQuery.introducedReplaceChildren` in `src/Shared/GraphQuery.fs` (lines 335–351) filters `newChildren` using `oldChildren |> List.exists (...)`, which is `O(k^2)` when `fullList` is true. Converting `oldChildren` to a `Set<ChildNode>` reduces this to `O(k log k)`.
[x] **Duplicated scan in ChangeValidation** — `introducedChildren` (lines 211–216) and unused `removedChildren` (lines 218–223) in `src/Shared/ChangeValidation.fs` run `O(k^2)` `List.exists` scans and duplicate `GraphQuery.introducedReplaceChildren`.
[x] **Duplicated scan in DocumentOpImpact** — `introducedChildren` (lines 14–19) and `removedChildren` (lines 21–26) in `src/Shared/DocumentOpImpact.fs` run the same `O(k^2)` `List.exists` scans on `oldChildren` and `newChildren`.
[x] **Existing Replace index tests** — ``Graph.replace matches fromNodes for non-append child-list edits`` and ``warm nested parse Replace Change stays responsive`` in `tests/Shared.Tests/GraphReplaceIndexTests.fs` verify `GraphBuild.replaceChildren` parity with `Graph.fromNodes` (including duplicate Owner edges, Ref/Owner flips, removals, and responsiveness).

### Reference

[ ] [F# source](.agents/rules/fsharp-source.md) batch-cost rule ("cost it for a batch of 10,000, not for one call")
[ ] [Size limit](plan/context/size-limit.md)
[ ] `GLOSSARY.md` terms Graph, Children, Owned, Ref, Op, Parse

## Do not load

[ ] `GraphOnlyChangeChunks.splitOwnershipComplete` or `ParseThread` pacing.
[ ] `GraphBuild.appendChildren` order or `GraphBuild.fromNodes`.
[ ] `DocumentParseLimits` caps.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Change `replaceOwnerMaps` and `updateChildOwners` in `src/Shared/GraphBuild.fs` to precompute a single `Map<NodeId, int>` of Owner counts over `updatedChildren` in `O(k log k)` instead of calling `ownerEdgesTo` per affected child, preserving exact parity with `GraphBuild.fromNodes` (including duplicate Owner edges).
3. [x] Change `GraphQuery.introducedReplaceChildren` in `src/Shared/GraphQuery.fs` to use `Set.ofList oldChildren` for `O(k log k)` membership lookup, and share a set-based helper (or `Set.ofList`) in `src/Shared/ChangeValidation.fs` (removing dead `removedChildren`) and `src/Shared/DocumentOpImpact.fs` so none of those paths scan `O(k^2)`.
4. [x] Add a test in `tests/Shared.Tests/GraphReplaceIndexTests.fs` verifying that a non-append `Graph.replace` and `ChangeAmendment.applyForGraphOnly` on a parent with 3,000+ Children matches `Graph.fromNodes` and stays responsive. Write `24-build.md`.

## Outputs

[x] `src/Shared/GraphBuild.fs` — `O(k log k)` `replaceOwnerMaps` using precomputed Owner counts.
[x] `src/Shared/GraphQuery.fs` — `Set`-based `introducedReplaceChildren`.
[x] `src/Shared/ChangeValidation.fs` — `Set`-based `introducedChildren` (dead `removedChildren` removed).
[x] `src/Shared/DocumentOpImpact.fs` — `Set`-based `introducedChildren` / `removedChildren`.
[x] `tests/Shared.Tests/GraphReplaceIndexTests.fs` — ``large single-parent non-append Replace matches fromNodes and stays responsive`` (`shared`): calls `Graph.replace`, `ChangeAmendment.applyForGraphOnly`, and `DocumentOpImpact.documentRootsAffectedByOps` on a File Node parent with 5,000 Owned Children, verifying parity with `Graph.fromNodes`, impacted document roots, and combined elapsed time under 1,500 ms.
[x] `24-build.md` with Size limit source file count (4) and test count (1).

## Stop when

[x] Rewrite `24-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `shared`: ``large single-parent non-append Replace matches fromNodes and stays responsive``
  - `shared`: ``Graph.replace matches fromNodes for non-append child-list edits``
[x] All executed tests pass.
[x] Rewrite `24-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
