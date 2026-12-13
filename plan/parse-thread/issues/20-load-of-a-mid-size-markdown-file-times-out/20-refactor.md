# 20 — Load of a mid-size markdown File times out

Ticket: [20 — Load of a mid-size markdown File times out](20-load-of-a-mid-size-markdown-file-times-out-ticket.md)

Spec: [Parse thread spec](../../spec.md)

Arch: [Parse thread architecture](../../arch.md)

Review: [20 — Load of a mid-size markdown File times out](20-review.md)

Check: pass

## 1. Append indexes

[x] `appendChildren` in [Graph build](../../../../src/Shared/GraphBuild.fs) is lines 385–411 (27 lines).
[x] `appendStructuralParents` writes `parentByChild` for the appended children. It is lines 328–342 (15 lines).
[x] `appendHighestOwner` writes `ownerParentByChild` for the appended Owner edges. It is lines 344–359 (16 lines).
[x] `setAppendedOwners` writes each appended child's `owner` from `ownerParentByChild`. It is lines 360–377 (18 lines).
[x] `addAppendedOwnerParents` still writes `ownerParentsByChild` for every appended Owner parent. It is lines 89–101 (13 lines).
[x] The lowest parent id, the highest owner id, and the full owner list stay the same values `appendChildren` wrote before this split.

## 2. Shared assembly

[x] `graphWithParentMaps` builds the Graph from `buildParentMaps` and `applyOwnerField`. It is lines 271–285 (15 lines).
[x] `fromNodes` still runs the canonical-folder ensures, then calls `graphWithParentMaps`.
[x] `fromExtracted` calls `graphWithParentMaps` and still skips those ensures.

## 3. Tests

[x] ``ownerParentsByChild records an add, a second Owner, and a missing Owner`` in [History tests](../../../../tests/Shared.Tests/HistoryTests.fs) is line 983 (84 characters).
[x] That fact still reads `Graph.ownerParentsByChild` after an appended Owner edge, and still reads `ChangeValidation.validateOwnership` for a second Owner edge and a missing Owner.
[x] `scripts/agent-test.sh --filter` for `ownerParentsByChild`, `validateOwnership`, `childOwnership`, `distant`, `second Owner edge`, `dual-Owned`, `local shape op`, `Graph parent indexes`, `fromNodes is idempotent`, and `LargeChangeApply` on `shared` passed 22, failed 0.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
[x] `appendChildren` stays under the 40-line function limit.

## 5. Overview

[x] Status is `doc`.
[x] [Projects overview](../../../index.md) lists [Parse thread](../../project.md) first.
[x] The next ticket stays [08 — Re-enable recursive update: enqueue on MarkUnparsed](../08-re-enable-recursive-update-enqueue-on-markunparsed.md).
