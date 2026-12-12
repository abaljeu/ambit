# Op

Category: Information

See Also:

- [Mailbox](mailbox.md)
- [Operations](operations.md)
- [Workspace graph](graph.md)
- [Parse and persist](parse-persist.md)

A single Graph modification, to a Node Header or to its Children.

## Sources

[History](../../src/Shared/History.fs)
[Graph mutate](../../src/Shared/GraphMutate.fs)

## Shape

[x] NewNode: node id, text. Apply adds a detached Node. Undo removes that Node.
[x] SetText: node id, old text, new text.
[x] SetClasses: node id, old classes, new classes.
[x] Replace: parent id, old Children, new Children. Apply calls `replace` at index 0.
[x] NewSpecialNode: node id, kind, name. Apply adds a detached Special Node with DocumentState Unparsed. Undo removes that Node.
[x] SetName: node id, old name, new name.
[o] SetDocumentState: node id, old DocumentState, new DocumentState.
[ ] `Notice.NodeUnpersisted` of `nodeId: NodeId` is the Unpersisted mark. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 12 NodeUnpersisted.
[x] SetUpdateTime: node id, old time, new time. Apply writes the new stamp. Undo writes the old stamp. Apply ignores an old-time mismatch.

## Invariants

[x] Apply result: Changed, Unchanged, or Invalid. Invalid returns the input state.
[x] NewNode: the canonical root id is refused.
[x] NewSpecialNode: a canonical id, kind Workspaces, a reserved system name, or an invalid filename is refused.
[x] NewNode and NewSpecialNode: an id the Graph already holds leaves that Node's Header and its child list. `Op.addDetachedWhenAbsent` in `src/Shared/History.fs`. `Node.Create` runs only when the id is absent, and that call stamps `updateTime`.
[o] SetDocumentState: the stored DocumentState must match the old value. `setDocumentState` writes DocumentState.
[ ] The Unpersisted mark is `Notice.NodeUnpersisted` of `nodeId: NodeId`. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 12 NodeUnpersisted.
[x] A content Op on a member of an Unparsed document is refused. SetUpdateTime and NewSpecialNode stay allowed. Replace exceptions: `isBlockedByInaccessibleDocument`.
[x] `Op.unparsedBlockMessage` names an inaccessible Directory Node or Workspace Node. Inaccessible is Unparsed or PullingFile. Directory Node `docs` uses `the owning directory docs is unparsed; parse it first`. A Workspace Node uses that sentence with `workspace` and that node's name. A Replace uses that parent when the parent yields this sentence. The next choice is the first such root among the containing document roots. A blocked File Node uses `operation cannot modify an unparsed document; parse it first`.
[x] `Op.undo` calls `undoAllowed` for Unparsed and for PullingFile.
[x] An Undo body and a Redo body pass `guardUnparsed` false. `Op.guardsUnparsedForBody`.
[x] Undo of each `Op` kind leaves `parseState`, `pullingFile`, and the document-state enum of every remaining Node unchanged.
[o] invert swaps old and new on SetText, SetClasses, Replace, SetName, SetDocumentState, and SetUpdateTime.
[ ] invert swaps old and new on SetText, SetClasses, Replace, SetName, and SetUpdateTime. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 12 NodeUnpersisted.
[x] invertAll reverses the list and drops NewNode and NewSpecialNode.
[o] SetText, SetClasses, SetName, and Replace mark the enclosing axis carrier Unpersisted. commandName Parse leaves PersistState unchanged. `marksOwningPersist`.
[ ] `origin` exists only on the placed `Order.Change`. `CoreEventDispatch` reads that `origin`, writes document files, and posts `Notice.NodeUnpersisted` for origin `Edit`. Origin `Parse` keeps the file skip `PostGraphOnly` uses today. The logged Change holds the op list. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 18 ChangeOrigin.

`Op` has no `SetPersistState` case.
[o] `Op.SetDocumentState`: not the writer of the parsed axis.

## Store

[o] Change, Undo, and Redo: an Op list on the Event body.
[o] Notice: an Event body. No Op list, no Undo target, and no Actor change. The queue puller appends each posted Notice to the event log, then applies it. Events-since returns it. Undo skips it.
[ ] `EventBody` is `Order of PlacedOrder | Notice of Notice`. The logged Change holds the op list. `origin` exists only on the placed `Order.Change`. `CoreEventDispatch` reads that `origin`. `Order.Undo` and `Order.Redo` carry the target `EventId`. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 1 Logged as placed and decision 18 ChangeOrigin.
[o] ActorStart and ActorStop: an Actor record. No Op list.
[x] `Order.StartActor` carries `ActorOrder`.
[x] `Order.ClientRequestActor` carries `ActorStart`. `EventBody.ActorStart` builds that order.
[ ] `Notice.ActorStopped` carries `NodeId * ActorResult`. [Message shape](../../plan/core-refinement/cqrs-messages.md) §2 Notice.

## Explanation

A content Op changes the Graph away from disk, so the enclosing carrier becomes Unpersisted and Persist can write the file. A Parse Action copies disk into the Graph, so that apply leaves PersistState unchanged. The parsed axis is `DocumentState.parseState` on the Node field `documentState`.
