# 14 — Carry each Node's child list on search replies and boot cache truncation

Ticket: [14 — Carry each Node's child list on search replies and boot cache truncation](14-carry-child-list-on-search-and-boot-cache-ticket.md)

Spec: [Browser residency spec](../../spec.md)

Arch: [Browser residency architecture](../../arch.md)

Review: [14 — Review](14-review.md)

Check: pass

## 1. Shared reply fields

[x] Extracted `let private replyFields (reply: Reply)` in [SearchPicture](../../../../src/Shared/SearchPicture.fs) (lines 165–168, 4 lines) containing `"ids"` and `encodeMatch reply.matchKey`.
[x] `encodeReplyWithWantAnswer` (lines 170–175, 6 lines) and `encodeReply` (lines 177–178, 2 lines) reuse `replyFields` with no behavior change.
[x] No other introduced duplication or `Hard` findings appeared in the diff.

## 2. Tests

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~SearchPictureTests|FullyQualifiedName~BootCachePollTests" shared`: 30 passed, 0 failed (204 ms).
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~SearchActorTests|FullyQualifiedName~SearchDialogTests" server`: 24 passed, 0 failed (2 s).

## 3. Scan

[x] `python3 scripts/standards-scan.py` reported zero source findings; `BARE_ID` on `14-review.md:7` was fixed to use the full ticket name.
[x] `SearchPicture.fs` stays at 231 lines with `replyFields` (4 lines), `encodeReplyWithWantAnswer` (6 lines), `emptyCarriedWant` (4 lines), and `decodeCarriedWant` (13 lines).

## 4. Overview

[x] Status advances to `doc`.
[x] [Projects overview](../../../index.md) keeps `14 — Carry each Node's child list on search replies and boot cache truncation` as the next ticket on [Browser residency](../../project.md).
