Check: pass

`ChangeAmendment.applyPosted` accepts Delete when the posted TRASH Children equal the server Children. `applyPosted` returns `name conflict: '<name>' under 'TRASH' (00000001)` with `amended` false when the posted Children are one of these:

- a proper prefix of the server Children
- a different order
- a list that omits the older Owner

[03 — Delete succeeds when trash has a same-named file](03-delete-when-trash-has-same-name-ticket.md) records the equal-list acceptance. Alan's alert on Azure on 2026-12-17 is this rejection.

## 1. Cause

[ ] `GraphMutate.replace` checks the old span, then the name. A posted list that equals the head of the server Children is a matching span. `GraphQuery.introducedReplaceChildren` marks every child in the new list as introduced when the posted length is shorter than the server length.
[ ] `GraphQuery.siblingOwnedNameConflict` is true when those introduced names repeat. `GraphMutate.formatNameConflict` returns `name conflict: '<name>' under 'TRASH' (00000001)`. The parent label is the TRASH Filename. The parent tail is `00000001`.
[ ] `ChangeAmendment.trashOccupantIds` returns an empty list when the introduced lowercase names are not unique. On that prefix span the older Owner and the incoming Node are both introduced, and both carry the name.
[ ] `ChangeAmendment.tryAmendTrashName` returns that same message when the occupant list is empty. `ChangeAmendment.applyMarked` returns `ApplyResult.Invalid` and stores `amended` false.
[ ] `ChangeAmendment.trashNameReplaceOps` edits the posted lists. A server Child past the posted prefix stays in the suffix of `GraphMutate.replace`.
[ ] `ChangeAmendment.tryAmendReplace` sends `old span does not match` to `ChildListMerge.resolve`. The merge keeps the older Owner and adds the incoming Node. `ChangeAmendment.applyReplacement` applies that Replace with `Op.apply`. `GraphMutate.replace` returns `name conflict`. `applyReplacement` returns that error.
[ ] `ViewModelDeleteOps.trashNodeWithName` returns the first Owner of the lowercase name. A second Owner of that name stays in the server Children. The rebuilt Replace still conflicts. `Graph.replace` refuses a second Owner of that name, so that Children list comes from a direct child-map write.

## 2. Rejection path

[ ] `deleteChildSpan` in `src/Client/UpdateOps.fs` posts the Delete ops.
[ ] `FileAgent.applyOne` in `src/Server/Core/FileAgent.fs` and `DbAgentPost.applyOneEvent` in `src/Server/Core/DbAgentPost.fs` call `ChangeAmendment.applyPosted`.
[ ] `applyPosted` calls `applyMarked`. A full-list name conflict calls `tryAmendTrashName`. A span mismatch calls `ChildListMerge.resolve`.
[ ] `Api.agentErrorResult` in `src/Server/Api.fs` returns HTTP 400 `{ error }` with that Invalid message.
[ ] `SubmitChangeCallbacks.onPostHttp` reads the error. `Update.submitRejected` calls `rejectPending`. `syncState` becomes `ServerRejected`.
[ ] `Overlays.renderSyncRiskAlert` sets the title `Server rejected change`. `SyncRiskAlert.serverRejectedAlertText` puts the server message in the body.

## 3. Equal list

[ ] A closure whose TRASH Children equal the server Children, with the older Header absent, is `amended` true. The incoming File keeps `notes.txt`. The older File leaves TRASH.
[ ] The same acceptance holds for a zoom at the Workspace, a JSON round trip of that closure, a File inside a Directory, a TRASH name `Notes.TXT`, an Unparsed Directory occupant with a child, a parsed File occupant with a child, and a File nested under a Normal under TRASH.
[ ] A client Graph that already holds the older Header plans the purge. `applyPosted` is Changed and `amended` is false. The incoming File keeps the name.
[ ] ``applyPosted deletes the older TRASH File and keeps the incoming name`` is this equal-list seam.

## 4. Smallest fix

[ ] On a Replace under `Graph.trashId` whose message is `name conflict` or `old span does not match`, drop every Owned TRASH Node of each incoming lowercase name from the server's current Children, then append the incoming Node.
[ ] The replacement's old list is the server Children. The posted Children supply the incoming ids.
[ ] The incoming Node keeps its name. A second Owner of that name is dropped too.
[ ] `GraphMutate.replace` stays the reject when the server Children still hold that name after the drop.

## 5. Evidence

[ ] The probes are absent from the tree.
[ ] Equal-list closure, zoom at the File: plain Invalid `name conflict: 'notes.txt' under 'TRASH' (00000001)`. Posted `amended` true. TRASH Children are `notes.txt`.
[ ] Server Children `[notes.txt, late.txt]`, client Children `[notes.txt]`: posted `amended` false. The message is `name conflict: 'notes.txt' under 'TRASH' (00000001)`.
[ ] Client Children omit the occupant id: posted `amended` false. The message is that same name conflict.
[ ] Client order is the reverse of the server order: plain Invalid `old span does not match`. Posted `amended` false. The message is that same name conflict.
[ ] Two Owner rows named `notes.txt`: posted `amended` false. The message is that same name conflict.
