Check: pass

# 28 — Undo succeeds inside an unparsed document

## 1. Current

[[../../../../doc/current/op.md]]

[x] Invariants: `Op.undo` calls `undoAllowed` for Unparsed and for PullingFile.
[x] Invariants: an Undo body and a Redo body pass `guardUnparsed` false.
[x] Invariants: undo of each `Op` kind leaves `parseState`, `pullingFile`, and the document-state enum of every remaining Node unchanged.

## 2. User

[[../../../../doc/user/reference/commands/editing.md]]

[x] Undo and Redo work inside an Unparsed document.
[x] An ordinary edit inside an Unparsed document stays refused.
[x] Apply paths, `guardUnparsed`, and parse-state axes stay in section 1.

## 3. Found elsewhere

[x] [28 — Review](28-review.md) lists no Found elsewhere Fix. None was written.

## 4. Stage

[x] Stage is doc in [CONTEXT.md](CONTEXT.md).
[x] Status stays `doc` until Alan tries the program.
[x] [Projects overview](../../../index.md) stays on [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).
