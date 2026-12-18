Check: pass

# 03 — Delete succeeds when trash has a same-named file

## 1. Current

[[../../../../doc/current/operations.md]]

[x] Delete of a Normal Node whose Owned subtree contains File Nodes or Directory Nodes releases any colliding older TRASH Node (ignoring case) and keeps incoming descendant names.
[x] `claimTrashNodeName` plans that unlink for every loaded colliding TRASH Node.
[x] `applyPosted` amends a Replace under TRASH on `name conflict` or `old span does not match` across equal, stale-prefix, reordered, omitted-occupant, and duplicate-occupant TRASH child lists.

[[../../../../doc/current/parse-persist.md]]

[x] A File Node or Directory Node that the pre Graph owned under TRASH and the post `ownerParentByChild` omits loses its disk file (regardless of case) or directory tree before path moves run, and its subtree is excluded from post-move writes.
[x] `validatePathMoves` accepts that vacated TRASH disk path for the incoming File Node or Directory Node.

## 2. User

[[../../../../doc/user/reference/commands/editing.md]]

[x] Delete of a normal node that contains named files or folders deletes any earlier Trash file or folder with a matching name (ignoring case), removes its link from Trash, and keeps the deleted node's file and folder names.

## 3. Found elsewhere

[x] [03 — Review](03-review.md) lists no Found elsewhere Fix. None was written.

## 4. Stage

[x] Status is `try`.
[x] [Delete Ref](../../project.md) Stage is `try`.
[x] [Projects overview](../../../index.md) keeps this ticket as the next ticket.
