# 24 — Linear large Replace index and validation

Ticket: [24 — Linear large Replace index and validation](24-linear-large-replace-index-and-validation-ticket.md)

Spec: [Parse thread spec](../../spec.md)

Arch: [Parse thread architecture](../../arch.md)

Review: [24 — Linear large Replace index and validation](24-review.md)

Check: pass

## 1. Deduplicated helpers

[x] `incrementCount` and `ownerEdgeCounts` in `src/Shared/GraphBuild.fs` share the map counter increment with `countsOfOwners`, eliminating the repeated `Map.tryFind` / `Option.defaultValue 0` / `Map.add` logic and removing `ownerEdgesTo`.
[x] `GraphQuery.excludeExistingChildren` in `src/Shared/GraphQuery.fs` centralizes the `Set.ofList`-based `(id, ref)` exclusion with an empty-list fast path.
[x] `GraphQuery.introducedReplaceChildren`, `ChangeValidation.introducedChildren` (dead `removedChildren` removed), and `DocumentOpImpact.introducedChildren` / `removedChildren` all delegate to `GraphQuery.excludeExistingChildren`.

## 2. Function spans

[x] `src/Shared/GraphBuild.fs::incrementCount`: lines 484–490 (7 lines).
[x] `src/Shared/GraphBuild.fs::ownerEdgeCounts`: lines 491–499 (9 lines).
[x] `src/Shared/GraphBuild.fs::countsOfOwners`: lines 500–503 (4 lines).
[x] `src/Shared/GraphBuild.fs::updateChildOwners`: lines 532–549 (18 lines).
[x] `src/Shared/GraphBuild.fs::replaceOwnerMaps`: lines 581–596 (16 lines).
[x] `src/Shared/GraphQuery.fs::excludeExistingChildren`: lines 332–343 (12 lines).
[x] `src/Shared/GraphQuery.fs::introducedReplaceChildren`: lines 348–360 (13 lines).
[x] `src/Shared/ChangeValidation.fs::introducedChildren`: lines 211–216 (6 lines).
[x] `src/Shared/DocumentOpImpact.fs::introducedChildren`: lines 14–19 (6 lines).
[x] `src/Shared/DocumentOpImpact.fs::removedChildren`: lines 20–25 (6 lines).

## 3. Diff inspection

[x] Thin delegating wrappers `ChangeValidation.introducedChildren` and `DocumentOpImpact.introducedChildren` / `removedChildren` match existing module conventions (adjacent to `ChangeValidation.invalidOwnedFileDirectoryPlacement`) and keep call sites readable; no further edits are needed.
[x] No behavior change, no extra duplication, and no Hard standards findings remain in the open diff.

## 4. Verification

[x] `scripts/agent-test.sh` passed 19, failed 0.
[x] Full suite (`scripts/check-test.sh 23955`) printed `DONE`: `tests/Server.Tests` passed 866, skipped 1, failed 0; `tests/Shared.Tests` passed 2007, skipped 4, failed 0.
[x] `python3 scripts/standards-scan.py` exited 0 with zero findings.
