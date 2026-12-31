# 15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want

Ticket: [15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want](15-walk-zoomroot-owners-and-four-levels-ticket.md)

Spec: [Browser residency spec](../../spec.md)

Arch: [Browser residency architecture](../../arch.md)

Review: [15 — Review](15-review.md)

Check: pass

## 1. Duplicate imports removed

[x] Removed the pre-existing duplicate `open Gambol.Shared` line in [UpdateHelpers](../../../../src/Client/UpdateHelpers.fs).
[x] Removed the pre-existing duplicate `open Gambol.Shared` line in [SerializationTests](../../../../tests/Shared.Tests/SerializationTests.fs).
[x] Verified no introduced duplication remained (`directChildrenNotIn`, `addChain`, `wireRoundTripNode`, and `pollAnswerFor` were already factored).

## 2. Tests

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~SerializationTests|FullyQualifiedName~WantTests|FullyQualifiedName~IncludedDescendantIdsTests" shared`: 79 passed, 0 failed (1 s).
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~BrowserResidencyClientTests" server`: 16 passed, 0 failed (606 ms).

## 3. Scan

[x] `python3 scripts/standards-scan.py` exited 0 with zero findings.

## 4. Overview

[x] Status advances to `doc`.
[x] [Projects overview](../../../index.md) keeps `14 — Carry each Node's child list on search replies and boot cache truncation` as the next ticket on [Browser residency](../../project.md).
