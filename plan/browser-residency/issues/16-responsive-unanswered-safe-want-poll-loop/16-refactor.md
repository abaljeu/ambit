# 16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy

Ticket: [16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy](16-responsive-unanswered-safe-want-poll-loop-ticket.md)

Spec: [Browser residency spec](../../spec.md)

Arch: [Browser residency architecture](../../arch.md)

Review: [16 — Review](16-review.md)

Check: pass

## 1. Standards and duplicate import cleanup

[x] Removed the pre-existing duplicate `open Gambol.Shared` line in [Update](../../../../src/Client/Update.fs) (keeping file size at 771 lines).
[x] Wrapped lines 910, 1020, and 1029 in [BrowserResidencyClientTests](../../../../tests/Server.Tests/BrowserResidencyClientTests.fs) to stay within 100 characters.
[x] Verified no introduced duplication remained (`SyncAnswer.fs` centralizes all Want-answer and auto-want helpers).

## 2. Tests

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~BrowserResidencyClientTests|FullyQualifiedName~LoadSaveCommandClientTests" server`: 38 passed, 0 failed (791 ms).
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~SyncPlannerTests|FullyQualifiedName~SyncLogicTests|FullyQualifiedName~WantTests" shared`: 115 passed, 0 failed (1 s).

## 3. Scan

[x] `python3 scripts/standards-scan.py` exited 0 with zero findings.

## 4. Overview

[x] Status advances to `doc`.
[x] [Projects overview](../../../index.md) keeps `14 — Carry each Node's child list on search replies and boot cache truncation` as the next ticket on [Browser residency](../../project.md).
