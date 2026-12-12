# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Check: pass

## 1. Standards

- No findings. `executeCoalescedMove` in `src/Server/DocumentPersistChange.fs` takes `PathMoveDisk` and `DocumentPathMove`.
- `PathMoveDisk` holds `dataDir`, `preGraph`, `postGraph`, and `vacated`. `pathMoveDisk` builds that record. `validatePathMoves` and `executePathMoves` each build one record and pass it into the move fold.
- `omittedTrashFileIds` is the shared list of Owned Files under TRASH that the post Graph omits. `withoutOmittedTrashFiles` and `vacatedTrashFilePaths` call that list.
- `python3 scripts/standards-scan.py --diff origin/staging` printed the new bindings in `DocumentPersistChange` and `ViewModelDeleteOps`. Each binding is 40 lines or under. Each new source line is 100 characters or under.

## 2. Spec

The score is the One job and the Process in the ticket. `plan/delete-ref/spec.md` is absent.

- No findings.

## 3. Arch

The source diff stays in `ViewModelDeleteOps` in `src/Shared/ViewModelDeleteOps.fs` and `DocumentPersistChange` in `src/Server/DocumentPersistChange.fs`. Those are the source files the ticket names. `plan/delete-ref/arch.md` is absent.

- No findings.

## 4. Tests

- `scripts/check-test.sh 2811` printed `DONE` and `/tmp/ambit-full-suite-20261212-155421.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 834, failed 0, skipped 1, total 835. `tests/Shared.Tests` passed 1956, failed 0, skipped 4, total 1960.
- The same run is the build. `dotnet test` wrote `Gambol.Shared.dll`, `Gambol.Server.dll`, `Gambol.Client.dll`, `Gambol.Server.Tests.dll`, and `Gambol.Shared.Tests.dll`.
- ``Delete of an Unparsed File succeeds when TRASH has that File name`` in `tests/Shared.Tests/DeleteOpsTests.fs` calls `ViewModelDeleteOps.planDeleteOps` with `ViewModelDeleteOps.classifyDeleteForSelection` and applies through `SpecialNodeTestHelpers.applyChange`. The result is `ApplyResult.Changed`. The previous File is omitted from `ownerParentByChild` and from TRASH Children. The incoming File stays Unparsed, Owned under `Graph.trashId`, and keeps the name `notes.txt`.
- ``Delete of a File keeps its name when TRASH has that File name`` uses that same seam for a Current File. The incoming File keeps `notes.txt` under `Graph.trashId`.
- ``Delete replaces the previous TRASH file on disk`` in `tests/Server.Tests/DocumentPersistChangeTests.fs` builds the graphs through `ViewModelDeleteOps.planDeleteChildSpan` and `SpecialNodeTestHelpers.applyChange`. `DocumentPersistChange.validatePathMoves` returns `Ok ()`. `DocumentPersistChange.persistGraphChange` returns `Ok`. The TRASH path contains the incoming body `INCOMING`. The previous File is omitted from `ownerParentByChild` and from TRASH Children.
- Shared helpers: `owned`, `parentRange`, `stateOf`, `specialNode`, `fileNode`, `workspaceFileWithTrashTwin`, and `assertIncomingKeepsTrashName` live in `tests/Shared.Tests/DeleteOpsTests.fs`. `SpecialNodeTestHelpers.applyChange` and `SpecialNodeTestHelpers.changeEventZero` live in `tests/Shared.Tests/SpecialNodeTestHelpers.fs`. `addDetachedMany` lives in `tests/Shared.Tests/GraphChildMapHelpers.fs`. `ModelBuilder.requireOk` lives in `src/Shared/ModelBuilder.fs`.
- Server helpers: `newTempDir` lives in `tests/Server.Tests/TestBackend.fs`. `requireOk` and `artifactFullPath` live in `tests/Server.Tests/DocumentPersistenceFixtures.fs`. The apply helpers are the same `SpecialNodeTestHelpers` functions.

## 5. Miss

- No findings.

## 6. Found elsewhere

The following issues were found beyond the ticket scope.  The fixes are suggested.

The PR body has no Found elsewhere list.

- No findings.
