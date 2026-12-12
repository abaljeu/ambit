# 27 — Name the unparsed owning Directory Node when a delete is refused

Check: pass

Ticket: [27 — Name the unparsed owning Directory Node when a delete is refused](27-delete-in-unparsed-directory-message-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

Review: [27 — Review](27-review.md)

## Stage

[x] Stage is refactor in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. Owned-child filter

[x] Alan on 2026-12-12: `Op.blockedDocumentRootIds` shares the owned-child filter with `Op.involvedNodeIds`.
[x] `ownedChildIds` in `src/Shared/History.fs` returns the owned child ids of one child list.
[x] `Op.involvedNodeIds` calls `ownedChildIds` for `Op.Replace`.
[x] `Op.containingDocumentRootIdsForOp` calls `ownedChildIds` for `Op.Replace`.

## 2. Root id name

[x] Alan on 2026-12-12: the function name says it returns every containing document root.
[x] `Op.containingDocumentRootIdsForOp` in `src/Shared/History.fs` returns every containing document root for the op sites.
[x] `DocumentPartition.containingDocumentRootIds` keeps that name for one Node id.
[x] `Op.unparsedBlockMessage` calls `Op.containingDocumentRootIdsForOp`.
[x] `Op.owningDocumentMessage` keeps an inaccessible Directory Node or Workspace Node.

## 3. Same messages

[x] A refused Delete of a File Node under unparsed Directory Node `docs` still uses `the owning directory docs is unparsed; parse it first`.
[x] `Op.undo` still returns `unparsedDocumentError`.
[x] `LazyLoadReconciliation.planTrashNode` in `src/Shared/dotnet/LazyLoadReconciliation.fs` stays as `27 — Review` left it.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` counts `ownedChildIds` at 8 lines (227–234).
[x] The same scan counts `containingDocumentRootIdsForOp` at 10 lines (430–439).
[x] `src/Shared/History.fs` is 653 lines.
[x] The scan exits 1 on `27-review.md` line 21, bare id `item 8`.
[x] The scan exits 1 on `tests/Shared.Tests/HistoryTests.fs` line 978 at 121 characters.
[x] The scan exits 1 on `tests/Shared.Tests/HistoryTests.fs` line 995 at 102 characters.
[x] `27 — Review` recorded those two test lines. Tests sit outside the 100-character limit.

## 5. Tests

[x] `scripts/agent-test.sh --filter` for the History tests this ticket touches passed 7, failed 0.
[x] The filter covers these tests:
    - `delete of a File Node`
    - `unparsed invariant also applies to directory and workspace documents`
    - `edit or rename of unparsed file`
    - `edit of no-server-file document`
    - `nested file parse still allowed when enclosing directory is unparsed`
[x] The full suite stayed unrun.

## 6. Overview

[x] [Projects overview](../../../index.md) stays on [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).
