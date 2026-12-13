Check: pass

# 03 — Delete succeeds when trash has a same-named file

## 1. Current

[[../../../../doc/current/operations.md]]

[x] Delete of a Node with `Filename.Ok` deletes the older TRASH Node's file, unlinks that Node and the Nodes it owns, and startup garbage collection deletes that Node.
[x] `claimTrashNodeName` plans that unlink when the Header is loaded.
[x] `applyPosted` adds that unlink when a Replace under TRASH fails with `name conflict`.
[x] The incoming Node keeps its name under TRASH.
[x] A name conflict outside TRASH stays Invalid.

[[../../../../doc/current/parse-persist.md]]

[x] A File the pre Graph owned under TRASH, and that the post Graph omits, loses its disk File.
[x] The incoming File takes that disk path.
[x] Those File lines stay.

## 2. User

[[../../../../doc/user/reference/commands/editing.md]]

[x] Delete of a node that has a name deletes the earlier Trash file of that name.
[x] Delete deletes that earlier Trash file when the node is not on screen.
[x] Delete deletes the files in that earlier Trash folder.
[x] The node you delete keeps its name.
[x] The Trash path holds the file you just deleted.

## 3. Found elsewhere

[x] [03 — Review](03-review.md) lists no Found elsewhere Fix. None was written.

## 4. Stage

[x] Status is `try`.
[x] [Delete Ref](../../project.md) Stage is `try`.
[x] [Projects overview](../../../index.md) keeps this ticket as the next ticket.

## 5. Correction

[x] Alan 2026-12-12: Delete deletes the older same-named TRASH file, unlinks that Node and the Nodes it owns, and startup garbage collection deletes that Node.
[x] The Current lines and the User lines above record that correction. The user lines say the earlier Trash file is deleted.
