# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Check: pass

## 1. Standards

- `python3 scripts/standards-scan.py --diff origin/staging` measured each new and changed binding at 27 lines or under (`introducedOwnedArtifacts` in `src/Shared/GraphQuery.fs` is 27 lines). Every new source line is 100 characters or under, with zero tabs, zero `mutable`, and zero `GLOSSARY.md` phrase findings.
- **Hard** — `trashReleaseAndAppend` in `src/Shared/ChangeAmendment.fs` takes six positional arguments (`graph`, `current`, `intentRemoves`, `intentAdds`, `occupants`, `message`). Rule: [F# source](../../../../.agents/rules/fsharp-source.md) requires grouping related function parameters into a named record type instead of lengthening the argument list above four positional parameters.
- **Hard** — `claimDescendantArtifacts` and `buildTrashNamePlan` in `src/Shared/ViewModelDeleteOps.fs` concatenate lists with `@` inside `List.fold` (`List.rev occs @ rels` and `List.rev release @ releases`). Rule: `fsharp-source.md` requires accumulating with `::` inside a fold and reversing once at the end.

## 2. Spec

- `plan/delete-ref/spec.md` is absent; the ticket Decisions, Process, and Outputs define the specification.
- Process step 7: `GraphQuery.introducedOwnedArtifacts`, `GraphQuery.tryArtifactNameConflict`, `GraphQuery.artifactNameConflict`, `GraphQuery.trySiblingOwnedNameConflict`, and `GraphQuery.siblingOwnedNameConflict` in `src/Shared/GraphQuery.fs`, together with `GraphMutate.replace` in `src/Shared/GraphMutate.fs`, detect and name collisions on direct Owned children and on File Nodes and Directory Nodes Owned below an introduced Normal Node.
- Process step 8: `ViewModelDeleteOps.trashNodesWithName`, `ViewModelDeleteOps.claimDirectNodeName`, `ViewModelDeleteOps.claimDescendantArtifacts`, and `ViewModelDeleteOps.claimTrashNodeName` in `src/Shared/ViewModelDeleteOps.fs` collect every loaded colliding TRASH Node for direct names and Normal-owned descendant artifacts while keeping `buildTrashRenameOps` for a second Node in the same Delete plan. `ChangeAmendment.tryAmendTrashReplace` in `src/Shared/ChangeAmendment.fs` intercepts both `name conflict` and `old span does not match` under `Graph.trashId`, derives incoming additions with `ChildListMerge.diff`, releases every colliding older TRASH subtree (preserving non-colliding siblings under an older Normal Node in TRASH), drops removed and colliding direct TRASH children from the Server's current TRASH Children, appends incoming Nodes, and delegates non-colliding stale spans to `ChildListMerge.resolve`.
- Process step 9: `DocumentPersistChange.isOmittedTrashArtifact`, `DocumentPersistChange.omittedTrashArtifactIds`, `DocumentPersistChange.withoutOmittedTrashFiles`, `DocumentPersistChange.vacatedTrashPaths`, `DocumentPersistChange.deleteVacatedPaths`, and `DocumentPersistChange.executePathMoves` in `src/Server/DocumentPersistChange.fs` vacate omitted TRASH File Nodes (including case-only differences) and Directory Nodes (recursively) before path moves execute, and exclude unlinked TRASH artifacts and their descendants from post-move writes.

## 3. Arch

- `plan/delete-ref/arch.md` is absent.
- All ticket edits stay within the five source files named in Reference (`src/Shared/GraphQuery.fs`, `src/Shared/GraphMutate.fs`, `src/Shared/ViewModelDeleteOps.fs`, `src/Shared/ChangeAmendment.fs`, and `src/Server/DocumentPersistChange.fs`), plus the merged compile fix from [PR 744 — Fix Server build under .NET SDK 10.0.115 (rename land to landFile)](https://github.com/abaljeu/ambit/pull/744) across `src/Server/WorkspaceDavMethods.fs`, `src/Server/WorkspaceWebDav.fs`, `src/Server/WorkspaceUploadLock.fs`, and `src/Server/RouteRegistration.fs`.
- No findings.

## 4. Tests

- `scripts/agent-test.sh --full` on commit `12edf6c` printed pid `157696` and `/tmp/ambit-full-suite-20261218-022825.log`. `scripts/check-test.sh 157696` printed `DONE` and `/tmp/ambit-full-suite-20261218-022825.log`.
- `tests/Server.Tests` passed 848, failed 0, skipped 1, total 849 (duration 1 m 48 s).
- `tests/Shared.Tests` passed 1981, failed 0, skipped 4, total 1985 (duration 31 s).
- ``applyPosted amends stale TRASH Replace on prefix reorder omit and duplicate`` in `tests/Shared.Tests/ChangeAmendmentTests.fs` exercises prefix, reordered, omitted-occupant, and duplicate-occupant TRASH child lists plus a non-colliding stale removal through `ChangeAmendment.applyPosted`, asserting `ApplyResult.Changed`, `amended` true, colliding occupants unlinked, and `Filename.Ok "notes.txt"` preserved.
- ``applyPosted purges TRASH twins of artifacts under a deleted Normal Node`` in `tests/Shared.Tests/ChangeAmendmentTests.fs` builds a `ResidentProjection.visibleClosureGraph` client closure without TRASH headers, deletes an unnamed Normal Node owning `notes.txt` and `docs`, verifies `ChangeValidation.applyOps` returns `name conflict`, and asserts `ChangeAmendment.applyPosted` unlinks `Notes.TXT` and `docs` (with its child) while keeping `keep.txt` under the older Normal Node in TRASH and preserving incoming names.
- ``planDeleteOps Normal Node with named artifacts releases TRASH twins`` in `tests/Shared.Tests/DeleteOpsTests.fs` plans Delete with loaded TRASH headers via `ViewModelDeleteOps.classifyDeleteForSelection` and `ViewModelDeleteOps.planDeleteOps`, applies through `SpecialNodeTestHelpers.applyChange`, and asserts `ApplyResult.Changed` with colliding twins unlinked, `keep.txt` retained, and incoming names unchanged.
- ``Delete replaces colliding TRASH directory and Normal-wrapped file on disk`` in `tests/Server.Tests/DocumentPersistChangeTests.fs` writes the pre Graph to disk, plans Delete via `ViewModelDeleteOps.classifyDeleteForChildSpan` and `ViewModelDeleteOps.planDeleteChildSpan`, validates with `DocumentPersistChange.validatePathMoves`, persists with `DocumentPersistChange.persistGraphChange`, and verifies `Notes.TXT` and `docs/stale.txt` are removed from disk while `notes.txt`, `docs/fresh.txt`, and `keep.txt` hold expected contents.
- The four earlier named tests in Outputs (`Delete of an Unparsed File succeeds when TRASH has that File name`, `Delete of a File keeps its name when TRASH has that File name`, `planDeleteOps second Directory with same name as one already in TRASH applies`, and `Delete replaces the previous TRASH file on disk`) all remain present and passing.
- Test helpers in `tests/Shared.Tests/ChangeAmendmentTests.fs`: `postedEvent`, `applyPosted`, `namedNode`, `placeOwned`, `workspaceWithTrashTwin`, and `assertPurgedTwin`; `addDetachedMany` in `tests/Shared.Tests/GraphChildMapHelpers.fs`; `ModelBuilder.requireOk` in `src/Shared/ModelBuilder.fs`.
- Test helpers in `tests/Shared.Tests/DeleteOpsTests.fs`: `owned`, `stateOf`, `parentRange`, `specialNode`, and `fileNode`; `SpecialNodeTestHelpers.changeEventZero` and `SpecialNodeTestHelpers.applyChange` in `tests/Shared.Tests/SpecialNodeTestHelpers.fs`.
- Test helpers in `tests/Server.Tests/DocumentPersistChangeTests.fs`: `requireOk` in `tests/Server.Tests/DocumentPersistenceFixtures.fs`; `newTempDir` and `artifactFullPath` in `tests/Server.Tests/TestBackend.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.

## 7. Post-refactor

Head `6481b28` refactors both Hard findings from section 1. Standards and deduplicates `GraphQuery.nodeNameLower` and `GraphQuery.ownedLowerNamesOf`.

Check: pass

- `python3 scripts/standards-scan.py --diff origin/staging` exited 0 with every measured binding at 26 lines or under, every new source line at 100 characters or under, and zero Hard findings remaining.
- `scripts/agent-test.sh --full` printed pid `184216` and `/tmp/ambit-full-suite-20261218-023958.log`. `scripts/check-test.sh 184216` printed `DONE` and `/tmp/ambit-full-suite-20261218-023958.log`.
- `tests/Server.Tests` passed 848, failed 0, skipped 1, total 849 (duration 1 m 54 s).
- `tests/Shared.Tests` passed 1981, failed 0, skipped 4, total 1985 (duration 33 s).
