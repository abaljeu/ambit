# 21 — Warm markdown reload times out

Ticket: [21 — Warm markdown reload times out](21-warm-markdown-reload-times-out-ticket.md)

Spec: [Parse thread spec](../../spec.md)

Arch: [Parse thread architecture](../../arch.md)

Review: [21 — Warm markdown reload times out](21-review.md)

Check: pass

## 1. Structural parent edges

[x] `addParentEdgesFrom` in [Graph build](../../../../src/Shared/GraphBuild.fs) records every structural parent of each child, and that parent's first index of the child.
[x] `buildParentMaps` calls `addParentEdgesFrom` with start index 0 while folding `childMap`.
[x] `appendChildren` still calls `addParentEdgesFrom` with the first appended index.
[x] `replaceChildren` still drops the edited parent's old edges, then calls `addParentEdgesFrom` with start index 0.
[x] `addAllStructuralEdges` is gone. Structural parent-edge recording lives in `addParentEdgesFrom`.
[x] `addParentEdgesFrom` is lines 80–97 (18 lines).

## 2. Owner maps

[x] `OwnerMaps` holds `ownerParentByChild` and `ownerParentsByChild`.
[x] `updateChildOwners` takes `parentId`, `childId`, `newKids`, and `OwnerMaps`. That is four arguments.
[x] `writeOwnerMaps` reads and writes `OwnerMaps`.
[x] `replaceOwnerMaps` folds `updateChildOwners` over `OwnerMaps`, then returns the two Graph fields.
[x] `updateChildOwners` is lines 530–547 (18 lines).
[x] `writeOwnerMaps` is lines 515–529 (15 lines).
[x] `replaceOwnerMaps` is lines 579–593 (15 lines).

## 3. Tests

[x] ``Graph.replace matches fromNodes for non-append child-list edits`` passed.
[x] ``warm nested parse Replace Change stays responsive`` passed.
[x] ``nested parse tail with many Replace ops stays responsive`` passed.
[x] ``ownerParentsByChild records an add, a second Owner, and a missing Owner`` passed.
[x] ``Graph parent indexes match linear scans`` passed.
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~Graph.replace matches fromNodes|FullyQualifiedName~warm nested parse Replace|FullyQualifiedName~LargeChangeApply|FullyQualifiedName~ownerParentsByChild|FullyQualifiedName~Graph parent indexes" shared` passed 10, failed 0.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
[x] `appendChildren` is lines 450–480 (31 lines).
[x] `replaceChildren` is lines 599–631 (33 lines).
[x] `GraphBuild.fs` is 651 lines.

## 5. Overview

[x] Status is `doc`.
[x] [Projects overview](../../../index.md) lists [Parse thread](../../project.md) first.
[x] The next ticket stays [08 — Re-enable recursive update: enqueue on MarkUnparsed](../08-re-enable-recursive-update-enqueue-on-markunparsed.md).
