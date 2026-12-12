# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Check: fail: the Shared suite fails ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` on commit `97dbf364`. That assertion is the one [31 — Split test crashes on the new line](../../../client-never-fails/issues/31-split-test-crashes-on-the-new-line/31-split-test-crashes-on-the-new-line-ticket.md) already changed on `origin/staging`.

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

- `scripts/agent-test.sh --full` printed pid `2721` and `/tmp/ambit-full-suite-20261212-225222.log`. `scripts/check-test.sh 2721` printed `DONE` and that log path.
- `tests/Server.Tests` passed 840, failed 0, skipped 1, total 841. The skip is ``DocumentPersistenceTests.Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1968, failed 1, skipped 4, total 1973. The failure is ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs`. The throw is `KeyNotFoundException` at the `nodes` indexer for the suffix id.
- The four Shared skips are ``WorkspaceUploadStructureTests.reuses existing owned path without duplicating``, ``WorkspaceUploadStructureTests.planServerFilePresentOps transitions only matching absent files``, ``EventTests.recover silently drops a stale Replace and freezes the parent's children empty``, and ``WorkspaceLocalInventoryTests.listForPush without git still returns walk``.
- The branch point with `origin/staging` is `6c36f358`. `origin/staging` adds `f2a77ca2`, 31 — Split test crashes on the new line. That commit sets the suffix assertion to `Map.tryFind suffixId = None`. This branch still asserts the text `lo`. The Header is absent after the undo, so the indexer throws. A merge of `origin/staging` into this commit keeps that assertion. The merged tree passes this test. `ResidentProjection.applyOpsForSync` and `ChangeAmendment.applyPosted` are separate paths.
- ``applyPosted deletes the older TRASH File and keeps the incoming name`` in `tests/Shared.Tests/ChangeAmendmentTests.fs` calls `ViewModelDeleteOps.classifyDeleteForChildSpan` and `ViewModelDeleteOps.planDeleteChildSpan` on the closure, then `ChangeValidation.applyOps` and `ChangeAmendment.applyPosted` on the server Graph.
- ``applyPosted deletes the older TRASH Directory and keeps the incoming name`` uses that seam and asserts the child of the older Directory leaves `ownerParentByChild`.
- ``applyPosted rejects a name conflict outside TRASH`` posts a Workspace append and asserts `amended` is false.
- ``planDeleteOps second Directory with same name as one already in TRASH applies`` in `tests/Shared.Tests/DeleteOpsTests.fs` calls `ViewModelDeleteOps.planDeleteOps` with `ViewModelDeleteOps.classifyDeleteForSelection` and applies through `SpecialNodeTestHelpers.applyChange`. The incoming Directory keeps `docs`. The older Directory is absent from TRASH and from `ownerParentByChild`.
- Shared helpers for the amendment tests: `namedNode`, `placeOwned`, `workspaceWithTrashTwin`, `assertPurgedTwin`, and `applyPosted` live in `tests/Shared.Tests/ChangeAmendmentTests.fs`. `addDetachedMany` lives in `tests/Shared.Tests/GraphChildMapHelpers.fs`.
- Shared helpers for the Directory test: `workspaceDirectoryGraph`, `parentRange`, `specialNode`, and `stateOf` live in `tests/Shared.Tests/DeleteOpsTests.fs`. `SpecialNodeTestHelpers.applyChange` lives in `tests/Shared.Tests/SpecialNodeTestHelpers.fs`. `ModelBuilder.requireOk` lives in `src/Shared/ModelBuilder.fs`.

## 5. Miss

- **Failing test.** ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` fails on `97dbf364`. The three-dot diff against `origin/staging` leaves that file alone. The tree of this branch still has the pre-`f2a77ca2` assertion `Assert.Equal("lo", next.graph.nodes.[suffixId].text)`. The suffix Header is absent, and the indexer throws.

## 6. Found elsewhere

The following issues were found beyond the ticket scope.  The fixes are suggested.

The PR body has no Found elsewhere list.

- No findings.

## Fix brief

- Read `tests/Shared.Tests/SplitOriginTraceTests.fs` on this branch and the same file at `origin/staging` commit `f2a77ca2`.
- Merge `origin/staging` into this branch. The assertion becomes `Assert.Equal(None, Map.tryFind suffixId next.graph.nodes)`.
