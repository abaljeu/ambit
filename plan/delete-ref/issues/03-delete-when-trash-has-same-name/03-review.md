# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Check: pass

## 1. Standards

- `python3 scripts/standards-scan.py --diff origin/staging` printed the new bindings in `ChangeAmendment` and `ViewModelDeleteOps`. Each binding is 40 lines or under. The scan printed no line over 100 characters and no GLOSSARY.md PHRASE line.
- **Judgement** — Duplicated Code. `introducedOwnedNames` in `ChangeAmendment` repeats the full-list versus partial-span split in `GraphMutate.replace`. A full list keeps children whose id and ref are already in the old list. A partial span treats every new child as introduced. Quote: `let fullList = oldChildren.Length = current.Length`.

## 2. Spec

`plan/delete-ref/spec.md` is absent. The score is the Decisions and the Process in the ticket.

- Alan 2026-12-12, every named Node: `claimTrashNodeName` in `ViewModelDeleteOps` releases the owned TRASH Node for every MoveToTrash Node with `Filename.Ok` when that Header is loaded. The incoming Node keeps its name. ``planDeleteOps second Directory with same name as one already in TRASH applies`` keeps `docs` on the incoming Directory. The older Directory leaves TRASH.
- Alan 2026-12-12, after [03 — Investigate 2](03-investigate-2.md): `ChangeAmendment.applyPosted` adds the permanent delete and accepts the change. ``applyPosted deletes the older TRASH File and keeps the incoming name`` builds the client Graph with `ResidentProjection.visibleClosureGraph`. The occupant Header is absent. `ChangeValidation.applyOps` is Invalid and the message contains `name conflict`. `applyPosted` is Changed and `amended` is true. The incoming File stays Unparsed, keeps `notes.txt`, and is Owned under TRASH.
- The same seam covers a Directory. ``applyPosted deletes the older TRASH Directory and keeps the incoming name`` keeps `docs`. The older Directory and its child leave ownership.
- ``applyPosted rejects a name conflict outside TRASH`` leaves `amended` false. The result is Invalid and the message contains `name conflict`.
- The `ViewModelDeleteOps` edits are the loaded-Header half of the Decision. `claimTrashNodeName` drops the File-only gate. A loaded Directory Header would otherwise take `buildTrashRenameOps` and land as `docs1`. `applyPosted` runs when the posted Replace has already failed with `name conflict`. A client `Op.SetName` is a plan the server accepts, so the amendment never sees that Directory.
- The source diff stays minimal. It is `ChangeAmendment.fs`, `ViewModelDeleteOps.fs`, and the `Compile Include` move in `Gambol.Shared.fsproj`. `trashSubtreeRelease` is `hardDeleteSubtreePlan` with the TRASH list left for the caller, plus the TRASH child ids the posted Replace drops. `releaseReplaceAllowed` still skips a Replace whose parent is an Unparsed or PullingFile document. The fsproj move compiles `ChangeAmendment.fs` after `ViewModelDeleteOps.fs` so `tryAmendTrashName` can call `trashNodeWithName` and `trashSubtreeRelease`.
- `trashNodeWithName` unions `GraphQuery.ownedArtifactsInUniquenessScope` with the owned children of TRASH. A Normal Node can hold `Filename.Ok` (`GraphMutate.setName`). `siblingOwnedNameConflict` gates that name. The direct children are that occupant.

## 3. Arch

`plan/delete-ref/arch.md` is absent.

- The source diff stays in `ChangeAmendment.applyPosted` in `src/Shared/ChangeAmendment.fs` and `claimTrashNodeName` in `src/Shared/ViewModelDeleteOps.fs`. Those are the source files the ticket names. `Gambol.Shared.fsproj` is the compile order for that call.
- No findings.

## 4. Tests

- `scripts/agent-test.sh --full` on merge commit `8474833a` printed pid `2890` and `/tmp/ambit-full-suite-20261212-230808.log`. `scripts/check-test.sh 2890` printed `DONE` and that log path.
- `tests/Server.Tests` passed 840, failed 0, skipped 1, total 841. The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1970, failed 0, skipped 4, total 1974.
- The four Shared skips are ``WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, ``WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``, ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, and ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``.
- The merge of `origin/staging` (`e404322c`) brings [31 — Split test crashes on the new line](../../../client-never-fails/issues/31-split-test-crashes-on-the-new-line/31-split-test-crashes-on-the-new-line-ticket.md). That commit sets the suffix assertion to `Map.tryFind suffixId = None`. ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` passes. `ResidentProjection.applyOpsForSync` and `ChangeAmendment.applyPosted` are separate paths.
- ``applyPosted deletes the older TRASH File and keeps the incoming name`` in `tests/Shared.Tests/ChangeAmendmentTests.fs` calls `ViewModelDeleteOps.classifyDeleteForChildSpan` and `ViewModelDeleteOps.planDeleteChildSpan` on the closure, then `ChangeValidation.applyOps` and `ChangeAmendment.applyPosted` on the server Graph.
- ``applyPosted deletes the older TRASH Directory and keeps the incoming name`` uses that seam and asserts the child of the older Directory leaves `ownerParentByChild`.
- ``applyPosted rejects a name conflict outside TRASH`` posts a Workspace append and asserts `amended` is false.
- ``planDeleteOps second Directory with same name as one already in TRASH applies`` in `tests/Shared.Tests/DeleteOpsTests.fs` calls `ViewModelDeleteOps.planDeleteOps` with `ViewModelDeleteOps.classifyDeleteForSelection` and applies through `SpecialNodeTestHelpers.applyChange`. The incoming Directory keeps `docs`. The older Directory is absent from TRASH and from `ownerParentByChild`.
- Shared helpers for the amendment tests: `namedNode`, `placeOwned`, `workspaceWithTrashTwin`, `assertPurgedTwin`, and `applyPosted` live in `tests/Shared.Tests/ChangeAmendmentTests.fs`. `addDetachedMany` lives in `tests/Shared.Tests/GraphChildMapHelpers.fs`.
- Shared helpers for the Directory test: `workspaceDirectoryGraph`, `parentRange`, `specialNode`, and `stateOf` live in `tests/Shared.Tests/DeleteOpsTests.fs`. `SpecialNodeTestHelpers.applyChange` lives in `tests/Shared.Tests/SpecialNodeTestHelpers.fs`. `ModelBuilder.requireOk` lives in `src/Shared/ModelBuilder.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

The following issues were found beyond the ticket scope.  The fixes are suggested.

The PR body has no Found elsewhere list.

- No findings.

## 7. Post-refactor

Head `7aad0a3c` is `03: share the Replace introduced-children rule`. The range is that commit on `f19262dd`.

Check: pass

### 7.1 Standards

- `python3 scripts/standards-scan.py --diff f19262dd` printed `introducedReplaceChildren` at 18 lines and `ownedLowerNamesOf` at 16 lines.
- `python3 scripts/measure-fs-size.py` measured `introducedOwnedNames` at 11 lines and `siblingOwnedNameConflict` at 33 lines.
- Each of those bindings is 40 lines or under. Each new source line is 100 characters or under. The scan printed no tab, no mutable, and no GLOSSARY.md PHRASE line.
- `introducedReplaceChildren` takes four arguments. The Argument Count smell starts above four.
- Section 1. Standards names Duplicated Code in `introducedOwnedNames`. `introducedReplaceChildren` holds that full-list versus partial-span rule. `GraphMutate.replace` calls it with the Replace index and the current child list. `introducedOwnedNames` calls it at index 0. `ownedLowerNamesOf` holds the owned id and lowercase Filename list. `siblingOwnedNameConflict` and `introducedOwnedNames` call it.
- `GraphMutate.replace` stays 200 lines from before this commit. The hunk shortens that function. Long lines in it sit outside the hunk.
- No findings.

### 7.2 Spec

- A full list has index 0, and the old list length equals the current list length. That list keeps a child whose id and ref are already in the old list.
- A partial span treats every new child as introduced.
- `History.applyReplace` calls `GraphMutate.replace` with index 0. `Op.Replace` carries the old list and the new list.
- `introducedOwnedNames` passes index 0. With that index, a full list is the same length check the previous `introducedOwnedNames` used.
- `ownedLowerNamesOf` reads `Filename.Ok` through `nameLowerOk` and applies `ToLowerInvariant`. The removed `nameLowerOf` used that match.
- The Delete decisions stay on the same seams. A named Node that moves to TRASH keeps its name. The older TRASH Node of that name leaves ownership.

### 7.3 Arch

- `plan/delete-ref/arch.md` is absent.
- `introducedReplaceChildren` and `ownedLowerNamesOf` live in `GraphQuery`, beside `siblingOwnedNameConflict`. The callers stay `GraphMutate.replace` and `ChangeAmendment.introducedOwnedNames`.
- No findings.

### 7.4 Tests

- `scripts/agent-test.sh --full` at `7aad0a3c` printed pid `2732` and `/tmp/ambit-full-suite-20261213-010649.log`. `scripts/check-test.sh 2732` printed `DONE` and that log path.
- `tests/Server.Tests` passed 840, failed 0, skipped 1, total 841. Duration 3 m 43 s.
- `tests/Shared.Tests` passed 1970, failed 0, skipped 4, total 1974. Duration 28 s.
- The skip set matches section 4. Tests.
- ``applyPosted deletes the older TRASH File and keeps the incoming name``, ``applyPosted deletes the older TRASH Directory and keeps the incoming name``, and ``applyPosted rejects a name conflict outside TRASH`` cover the amendment caller. ``Replace rejects move of nested file onto root when workspace name conflicts`` covers a partial-span Replace through `GraphMutate.replace`.
- The helpers stay the list in section 4. Tests.

### 7.5 Miss

- No findings.

### 7.6 Found elsewhere

- The PR body has no Found elsewhere list.
- No findings.

Ticket Status stays doc.
