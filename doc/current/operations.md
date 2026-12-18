# Operations

Category: Capability

See Also:

[Op](op.md)
[Browser](browser.md)
[Persistence model](persistence-model.md)
[Workspace graph](graph.md)
[Gambol.Shared](gambol-shared.md)

A small set of operations transforms a graph of nodes.

## Job

[x] Graph: pure, directed, and potentially cyclic. File: [Model.fs](../../src/Shared/Model.fs).
[x] Cases and apply: [Op](op.md).
[o] Undo and redo use inverted Ops. The client submits inverses. The server stores the forward log. File: [History](../../src/Shared/History.fs).
[ ] Undo and redo: the client places `Order.Undo` or `Order.Redo` of the target `EventId` and an Op list. An empty Op list is filled from the inverse ops of the target. The logged order carries the target and the filled Op list. File: [History](../../src/Shared/History.fs). [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 1 Logged as placed.

## Change

[o] Change: an Action. Event body carries the Op list. `submissionId`: Guid for deduplication. File: [History](../../src/Shared/History.fs).
[ ] Change: the placed `Order.Change` is `ops: Op list * origin: ChangeOrigin`. The logged Change holds the op list. `orderId`: Guid for deduplication. File: [Mailbox log](../../src/Shared/MailboxLog.fs). [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 18 ChangeOrigin and decision 16 Order carries its envelope fields.

## Model building

[x] Paste and import of text become ops. Files: [Paste.fs](../../src/Shared/Paste.fs), [ImportText.fs](../../src/Shared/ImportText.fs).
[ ] Bulk create-from-outline helpers exist beyond paste and import.

## High-level ops

[x] Browser derives structural delete. That delete promotes children and uses trash. File: [ViewModelDeleteOps.fs](../../src/Shared/ViewModelDeleteOps.fs).
[x] Delete of a Node with `Filename.Ok`, when an Owned TRASH Node has that name ignoring case, deletes that older Node's file, unlinks that older Node and the Nodes it owns, and startup garbage collection deletes that Node.
[x] Delete of a normal Node whose owned subtree contains named Files or Directories follows the same rule: any colliding older TRASH Node (ignoring case) has its file deleted and its link removed from TRASH, and the incoming named descendants keep their names.
[x] A colliding older TRASH Directory leaves disk with its contents. A colliding older TRASH file whose name differs only in case leaves disk.
[x] `applyPosted` also amends a TRASH Replace whose posted Children are a stale prefix, a different order, or omit the older Node.
[x] `claimTrashNodeName` plans that unlink when the older Node's Header is loaded.
[x] `applyPosted` adds that unlink when a Replace under TRASH fails with `name conflict`, then accepts the append. File: [ChangeAmendment.fs](../../src/Shared/ChangeAmendment.fs).
[x] The incoming Node stays under TRASH with its name.
[x] Several named Nodes in one Delete share that name: the first Node keeps the name.
[x] Each later Node in that Delete takes the next unused name.
[x] A name conflict whose parent is outside TRASH stays Invalid.
[x] Browser derives paste, move, and search-driven navigation.
[x] Browser handles a wikilink and a `[[filepath]]`, with desktop hints and import.
