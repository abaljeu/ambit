Check: pass

# 03 — Delete succeeds when trash has a same-named file

## 1. Current

[[../../../../doc/current/operations.md]]

[x] Delete of a Node with `Filename.Ok` removes the older TRASH Node of that name and the Nodes it owns.
[x] `claimTrashNodeName` plans that removal when the Header is loaded.
[x] `applyPosted` adds that removal when a Replace under TRASH fails with `name conflict`.
[x] The incoming Node keeps its name under TRASH.
[x] A name conflict outside TRASH stays Invalid.

[[../../../../doc/current/parse-persist.md]]

[x] A File the pre Graph owned under TRASH, and that the post Graph omits, loses its disk File.
[x] The incoming File takes that disk path.
[x] Those File lines stay.

## 2. User

[[../../../../doc/user/reference/commands/editing.md]]

[x] Delete of a node that has a name removes the earlier Trash node of that name.
[x] Delete removes that earlier Trash node when the node is not on screen.
[x] The earlier folder leaves Trash with the nodes it contains.
[x] The node you delete keeps its name.
[x] The Trash path holds the file you just deleted.

## 3. Found elsewhere

[x] [03 — Review](03-review.md) lists no Found elsewhere Fix. None was written.

## 4. Stage

[x] Status is `try`.
[x] [Delete Ref](../../project.md) Stage is `try`.
[x] [Projects overview](../../../index.md) keeps this ticket as the next ticket.
