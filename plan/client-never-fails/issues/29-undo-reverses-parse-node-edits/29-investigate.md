# 29 — Undo reverses the Node edits of a parse

This step reports the cause and the options. Alan chooses the fix. No source change is in this step.

## 1. Cause

A parse writes its Node edits as a Server Change. The browser applies that Change to the Graph. `ClientHistory.record` runs only for a Change this tab mints. The Parse Change stays off the undo stack.

`UpdateOps.undoOp` calls `SyncLogic.applyLocalUndo`. That reads `ClientHistory.undo`. With no action on the stack, the result is `Undo: nothing to undo`, from `CmdLastResult.undoResult` in [ViewModel](src/Shared/ViewModel.fs). The Graph stays as the parse left it.

With an earlier local action on the stack, Undo reverses that action. The parse's Node edits stay.

## 2. Path of a parse

The browser builds no parse ops.

- `stackLoad` in [UpdateWorkspaceSync](src/Client/UpdateWorkspaceSync.fs) submits a mailbox Load.
- `ParseThread.postParseOps` in [ParseThread](src/Server/ParseThread.fs) posts `Notice.NodeParsing`, then one Change.
- `GraphOnlyChangePost.mint` in [GraphOnlyChangePost](src/Server/GraphOnlyChangePost.fs) sets `commandName` to `Parse` and `authority` to `Parse`, with a new `submissionId`.
- `CoreMailboxApi.postGraphOnly` in [CoreMailboxApi](src/Server/Core/CoreMailboxApi.fs) stores that Change as `Order.Change` with `ChangeOrigin.Parse`.
- `DocumentColdParse.planOpsFromGraphs` in [DocumentColdParse](src/Shared/documents/DocumentColdParse.fs) builds the ops: `NewNode`, `NewSpecialNode`, `SetText`, `SetName`, `SetClasses`, and `Replace`. Dropped owned children go out through `ViewModelDeleteOps.planDeleteDroppedOwnedMany`, which is also Replace ops.
- `DocumentPersistWrite.parseOpsWithMtimeStamp` in [DocumentPersistWrite](src/Server/DocumentPersistWrite.fs) can append `SetUpdateTime`.
- `finishParse` posts `Notice.NodeParsed` after the Change.

A file parse and a directory reconcile on this thread are one Change each. [LazyLoadReconciliationServer](src/Server/LazyLoadReconciliationServer.fs) posts the same `commandName` through `GraphOnlyChangePost.postChunks`. [GraphOnlyChangeChunks](src/Shared/GraphOnlyChangeChunks.fs) splits that list at 80 ops, so that path is one Change per chunk.

The Load's `submissionId` and the Parse Change's `submissionId` are different values. The stored Change carries no field that names the Load.

The browser applies the Change through `SyncLogic.foldProjectedEvents` in [SyncLogic](src/Shared/SyncLogic.fs). `applySyncResponse` and `consumeCatchUpPoll` call that fold. `applyServerTail` and `applyLoadResponse` call `applySyncResponse`. `Update.update` on `CommandDone` reaches the same fold through `UpdateActorLive.applyCommandEvents` in [UpdateActorLive](src/Client/UpdateActorLive.fs). `foldProjectedEvents` applies the ops and the Notices. It leaves `ClientHistory` as it was.

## 3. What Undo reads

`ClientHistory` in [ClientHistory](src/Shared/ClientHistory.fs) is the Emacs action stack. `tryTakeAction` keeps an event when `Ev.isAction` is true. `Ev.isAction` in [History](src/Shared/History.fs) is true when `Ev.ops` returns `Some`. That is `Order.Change`, `Order.Undo`, and `Order.Redo`. A Notice returns `None`. An Order other than Change, Undo, and Redo returns `None`.

`ClientHistory.undo` builds `Order.Undo` from `Op.invertAll`. `Op.invertAll` keeps the inverse of `SetText`, `SetClasses`, `SetName`, `SetUpdateTime`, and `Replace`. It drops `NewNode` and `NewSpecialNode`.

`SyncLogic.applyInverse` applies that inverse with `guardUnparsed` false. The command name on the inverse is the command name of the action it reverses.

## 4. Open question 1 — Remote Changes

A remote Change is a Change this tab did not mint. Today that Change is applied to the Graph and stays outside `ClientHistory`.

This covers three arrivals.

- A Change from another tab, or from another client, on a Poll tail.
- A Server-side Change. `RunAgentActor.postReplace` in [RunAgentActor](src/Server/RunAgentActor.fs) posts `Order.Change` with authority `Actor` and an empty command name.
- The Node edits of a parse, including a directory reconcile and a lazy-load reconcile chunk. Those arrive as `commandName` `Parse`.

`ClientHistory.approve` stamps a Server id onto an event already on the stack. It adds no event.

Whether remote Changes should be locally undoable is Alan's choice. Section 7 lists the options. This step does not pick one.

## 5. Open question 2 — Entries in ClientHistory

An event enters the stack only through `SyncLogic.applyLocalEvent`, which calls `ClientHistory.record` and stores the event at `EventId.zero`.

Three callers mint that event with `ClientHistory.mintChange`. The authority on the mint is `Browser`.

- `applyAndPost` in [UpdateHelpers](src/Client/UpdateHelpers.fs). Callers use it for Edit node, Split at cursor, Rename, Exec, Insert file, Move, Duplicate, Delete, Edit classes, Paste, and Cut.
- `applyAndPostSync` in `UpdateWorkspaceSync`. Callers use it for Save, for marking Server files present, and for creating a Workspace. The last two use the Load display name.
- `applyStructureLocally` in the same file. The workspace-inventory stub path uses it, also under the Load display name.

Undo and Redo then push their own inverse onto the stack. That is the Emacs rule already in `ClientHistory.recordEvent`: a new action folds the future back into the past.

These arrivals stay off the stack.

- Poll, Load, boot novel, and command-done tails, through `foldProjectedEvents`.
- A Want answer. `installWantAnswer` fills Absent Nodes and writes no stack event.
- Notices, including `NodeParsing`, `NodeParsed`, `NodeUnparsed`, and persist Notices.
- A full `/state` load. `Update.stateLoaded` in [Update](src/Client/Update.fs) sets `ClientHistory.clear`. The boot model in `Program.fs` starts from the same clear stack.

A local action stays undoable after the Server acknowledges it. `approve` writes the Server id onto that same stack entry.

## 6. Open question 3 — Broader gap

The parse case is one instance of a broader gap.

Every Server Change that this tab did not mint takes the `foldProjectedEvents` path. The Graph updates. The undo stack stays. Parse, another tab's edit, an Actor Change, a directory reconcile, and a lazy-load reconcile chunk are the same gap.

Notices sit beside that gap. A Notice is not an action, so Undo has no Notice to reverse. Parse state moves on `Notice.NodeParsed` and `Notice.NodeUnparsed` in [NoticeGraph](src/Shared/NoticeGraph.fs). No `Op` case carries parse state. That split is the standing rule in its current form.

## 7. Options

Each option below keeps Undo off parse state while Notices stay unrecorded and no `Op` writes parse state. The build of any chosen option rechecks that.

### 7.1. Option A — Leave Server Changes off the stack

The code stays as it is.

- Rule 1 of [29 — Undo reverses the Node edits of a parse](29-undo-reverses-parse-node-edits-ticket.md) stays unmet.
- An empty stack shows `Undo: nothing to undo`.
- A stack that already holds a local action reverses that action. The parse's Nodes stay.
- Another tab, an Actor, and a Server reconcile stay off the stack.
- The change is empty. The ticket's rule 1 asks for a change.

### 7.2. Option B — Record every received Parse Change

On `foldProjectedEvents`, an `Order.Change` whose `commandName` is `Parse` is passed to `ClientHistory.record`. Notices stay unrecorded.

- One file parse is one stack action. One Undo reverses that action's reversible ops.
- A lazy-load reconcile is one stack action per 80 ops. Undo reverses the latest chunk first.
- `Op.invertAll` drops `NewNode` and `NewSpecialNode`. The inverse `Replace` restores the prior child list. `GraphMutate.replace` writes that list and leaves the created Node in the node map. `Op.undo` would remove the Node. The product Undo path uses `Op.invertAll`.
- A Parse Change that contains only `NewNode` and `NewSpecialNode` has an empty inverse. `CoreEventDispatch.completeUndoRedo` in [CoreEventDispatch](src/Server/Core/CoreEventDispatch.fs) then looks up target `EventId.zero` and returns `target Event not found`. A parse that also has `Replace` or a field op keeps a non-empty inverse, and the Server accepts target zero.
- `ClientHistory.record` stores the action at `EventId.zero`. The Undo target starts at zero. `Mailbox.placeForCaller` in [CoreMsg](src/Server/Core/CoreMsg.fs) replaces the posted authority with the caller. The command name stays `Parse`.
- `Op.persistMarkVersion` returns `None` when the command name is `Parse`. The inverse leaves persist state as it was. The outline can move back while the file on disk keeps the parsed bytes.
- `ChangeAmendment.markCreatedUnparsed` in [ChangeAmendment](src/Shared/ChangeAmendment.fs) runs for command name `Parse` on the Server apply. The inverse has no `NewSpecialNode`, so that mark writes nothing. `markForwardParseCreatedUnparsed` already skips an Undo body on the client replay.
- The client cannot tell this tab's parse from another tab's parse, or from a Server reconcile. All of them share `commandName` `Parse` and a fresh `submissionId`.
- A catch-up replay runs `foldProjectedEvents` again from the baseline. A recorder inside that fold records the same Parse Change a second time unless it skips an event already on the stack.
- A boot novel tail uses the same fold. A recorder there puts a Parse Change from before this session onto the new stack. `Update.stateLoaded` still clears the stack.

### 7.3. Option C — Record the Parse Change this tab's Load caused

The stack gains the Parse Change that answers the Load this tab submitted. Another tab's Change, an Actor Change, and a Server reconcile stay off the stack.

- The Load and the Parse Change share no id today. A correlation is new: a field on the Change, or a client guess such as the next Parse Change for that subject.
- The inverse limits in option B stay: dropped `NewNode` and `NewSpecialNode`, persist mark skipped while the command name stays `Parse`, empty inverse on a creation-only Change, and catch-up replay if the recorder sits in the shared fold.
- This matches the report Alan gave: Undo after his parse reverses that parse's Node edits, and other people's Changes stay off his stack.
- The work is a correlation plus a record. It includes recording the Parse Change and adds the link between the Load and the Parse Change.

### 7.4. Option D — Record every received action

Every `Order.Change`, `Order.Undo`, and `Order.Redo` that `foldProjectedEvents` applies is recorded. Notices and other Orders stay off the stack.

- Another tab's edit, an Actor Change, a parse, and a reconcile all become local Undo actions, latest first.
- Undo then posts that reversal. The other tab receives it as a new remote Change.
- A catch-up replay can record an action that is already on the stack, including this tab's own acknowledged edit, unless the recorder skips a known `submissionId`.
- `ClientHistory` stops meaning "this tab's commands since the last `/state`" and starts meaning "actions this tab has applied since the last `/state`".
- This is a product change. Parse state stays on the Notice side under the same condition as option B.

### 7.5. Option E — Re-mint the correlated parse ops as a Browser Change

Option C, and the recorded action uses a command name other than `Parse`, minted as this tab's own Change.

- `Op.persistMarkVersion` then returns an event id. The inverse marks the owning Special `Unpersisted`. The Server persist path can write the reversed outline back to the file.
- The File Node stays at the parse state the Notices set. The file bytes follow the undone outline.
- The inverse limits for `NewNode` and `NewSpecialNode` stay, because the product Undo path still uses `Op.invertAll`.
- The correlation from option C is still required. A re-mint with no correlation is option B with a different command name, and it still records every Parse Change this tab applies.

## 8. How each option relates to the two rules

Alan decides. No option has been chosen.

If option B is chosen, it relates to the two rules on the reversible ops as follows.

- Rule 1: Undo reverses `SetText`, `SetName`, `SetClasses`, `SetUpdateTime`, and `Replace` from the latest Parse Change on the stack.
- Rule 2: Notices stay unrecorded. No `Op` writes parse state. The inverse carries no `NewSpecialNode`, so the Server's created-unparsed mark stays idle.

Option B has these limits.

- Undo removes a created Node from the child list and leaves it in the node map.
- The undone outline stays `Persisted`, so the file on disk keeps the parsed bytes.
- A Parse Change from another tab or from the Server is undoable in this tab.
- A lazy-load reconcile undoes one 80-op chunk per Undo.
- Catch-up and boot novel need a guard so the same Change is recorded once.

Option C records only the Parse Change that answers this tab's Load. Option E is option C plus a persist write of the reversed outline. Option D records every received action, which covers remote Changes. Option A leaves rule 1 unmet.

## 9. Standing rule

Undo leaves parse state as it is. The facts that hold today are in [28 — Investigate](plan/client-never-fails/issues/28-undo-succeeds-in-unparsed-document/28-investigate.md).

- Parse state is written by Notice apply: `Ev.apply` for a Notice, `ResidentProjection.applyDocumentNotice`, and `NoticeGraph.writeGraph`.
- `ClientHistory` undoes an action. A Notice is not an action.
- `Op.persistMarkVersion` and the document-state enum are different axes. A content undo can mark `Unpersisted` when the command name is other than `Parse`. That write is the persist axis.

## 10. Input correction

The cause matches the ticket. One Inputs line omitted a caller. `applyLocalEvent` has three callers: `applyAndPost`, `applyAndPostSync`, and `applyStructureLocally`. The third records a local stub Change under the Load display name. The ticket line now names it.

## 11. Evidence

The record call is the one `ClientHistory.record` in `SyncLogic.applyLocalEvent`. A search of `src` shows that single call.

These tests passed on this branch. The command was `scripts/agent-test.sh --filter "FullyQualifiedName~applyServerTail non-empty tail preserves History|FullyQualifiedName~applyServerTail with changes preserves History|FullyQualifiedName~non-empty Poll tail preserves ClientHistory|FullyQualifiedName~toDisplay Undo empty is nothing to undo" shared`. Passed: 4. Failed: 0.

- `applyServerTail non-empty tail preserves History` in [SyncLogicTests](tests/Shared.Tests/SyncLogicTests.fs). A Server `SetText` changes the Node text. `ClientHistory` is the same value as before the tail.
- `applyServerTail with changes preserves History` in the same file. A Server Change leaves a recorded local action as the stack's action.
- `non-empty Poll tail preserves ClientHistory` in [ClientHistoryRuntimeTests](tests/Shared.Tests/ClientHistoryRuntimeTests.fs). A Poll `SetText` changes the Node text to `remote`. The stack stays the local `Edit node` action.
- `toDisplay Undo empty is nothing to undo` in [ViewModelCmdLastResultTests](tests/Shared.Tests/ViewModelCmdLastResultTests.fs). An empty undo name displays `Undo: nothing to undo`.

[Projects overview](plan/index.md) stays on [23 — Confirmed-graph baseline](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).
