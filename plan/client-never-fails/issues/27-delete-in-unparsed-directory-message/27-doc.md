# 27 — Name the unparsed owning Directory Node when a delete is refused

## 1. Current

[[../../../../doc/current/op.md]]

[x] Invariants: `Op.unparsedBlockMessage` names an inaccessible Directory Node or Workspace Node.
[x] Invariants: `Op.undo` of a blocked Op uses `operation cannot modify an unparsed document; parse it first`.

## 2. User

[[../../../../doc/user/reference/commands/editing.md]]

[x] Delete: a refused Delete of a file in an Unparsed folder names that folder. Load that folder, then delete the file.
[x] No page under `doc/user/guide` changed. The line the user reads is on the Delete command page. Apply, undo, and the File Node sentence stay in section 1.

## 3. Found elsewhere

[x] [27 — Review](27-review.md) accepts a later ticket for `LazyLoadReconciliation.planTrashNode` in `src/Shared/dotnet/LazyLoadReconciliation.fs`. That path still returns `operation cannot modify an unparsed document; parse it first`. This step leaves that file as it is.

## 4. Stage

[x] Stage is doc in [CONTEXT.md](CONTEXT.md).
[x] Status stays `doc` until Alan tries the program.
[x] [Projects overview](../../../index.md) stays on [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).
