# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]
Review: [[03-review.md]]

Check: pass

## 1. Change

[x] `TrashReplacePlan` in `src/Shared/ChangeAmendment.fs` bundles `current`, `intentRemoves`, `intentAdds`, and `occupants` so `trashReleaseAndAppend` takes three arguments (`graph`, `plan`, `message`).
[x] `prependItems` in `src/Shared/ViewModelDeleteOps.fs` accumulates items with `::` via `List.fold` instead of `@` inside the folds in `claimDescendantArtifacts` and `buildTrashNamePlan`.
[x] `GraphQuery.nodeNameLower` and `GraphQuery.ownedLowerNamesOf` in `src/Shared/GraphQuery.fs` centralize lowercase `Filename.Ok` extraction for `ownedNameLowers`, `introducedOwnedArtifacts`, `tryArtifactNameConflict`, `trySiblingOwnedNameConflict`, and `ViewModelDeleteOps.trashNodesWithName`.
[x] `GraphQuery.tryArtifactNameConflict` checks `introducedOwnedArtifacts` before walking `enclosingContainer`, skipping the ancestor walk when a `Replace` introduces no artifacts.

## 2. Hard finding

[x] Fixed `trashReleaseAndAppend` argument count in `src/Shared/ChangeAmendment.fs`.
[x] Fixed `@` list concatenation inside `List.fold` in `src/Shared/ViewModelDeleteOps.fs`.

## 3. Suite

[x] `scripts/agent-test.sh` passed 30 in `tests/Server.Tests` and 48 in `tests/Shared.Tests` with 0 failures.
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~DocumentPersistenceTests" server` passed 59, skipped 1, failed 0.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0 with every measured binding at 26 lines or under and every new source line at 100 characters or under.
