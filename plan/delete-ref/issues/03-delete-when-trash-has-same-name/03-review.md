# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

Check: pass

## 1. Standards

- **Hard.** `executeCoalescedMove` in `src/Server/DocumentPersistChange.fs` takes five positional arguments: `vacated`, `dataDir`, `preGraph`, `postGraph`, and `move`. [[.agents/rules/fsharp-source.md]] requires a named reused type for parameters that belong together. This diff adds `vacated` to that list. The smell is Argument Count. Source: [[plan/context/SMELLS.md]]. The signature is `executeCoalescedMove (vacated: Set<string>) (dataDir: string) (preGraph: Graph) (postGraph: Graph) (move: DocumentPathMove)`.
- `python3 scripts/standards-scan.py --diff origin/staging` printed the new bindings. Each binding is under 40 lines. The scan printed no line over 100 characters, no glossary phrase, and no bare number.

## 2. Spec

The score is the One job and the Process in the ticket. `plan/delete-ref/spec.md` is absent.

- No findings.

## 3. Arch

The diff stays in `ViewModelDeleteOps` in `src/Shared/ViewModelDeleteOps.fs` and `DocumentPersistChange` in `src/Server/DocumentPersistChange.fs`. Those are the source files the ticket names. `plan/delete-ref/arch.md` is absent.

- No findings.

## 4. Tests

- `scripts/check-test.sh 2728` printed `DONE` and `/tmp/ambit-full-suite-20261212-152519.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 834, failed 0, skipped 1, total 835. `tests/Shared.Tests` passed 1956, failed 0, skipped 4, total 1960.
- ``Delete of an Unparsed File succeeds when TRASH has that File name`` in `tests/Shared.Tests/DeleteOpsTests.fs` calls `ViewModelDeleteOps.planDeleteOps` with `ViewModelDeleteOps.classifyDeleteForSelection` and applies through `SpecialNodeTestHelpers.applyChange`. The result is `ApplyResult.Changed`. The previous File is omitted from `ownerParentByChild` and from TRASH Children. The incoming File stays Unparsed, Owned under `Graph.trashId`, and keeps the name `notes.txt`.
- ``Delete of a File keeps its name when TRASH has that File name`` uses that same seam for a Current File. The incoming File keeps `notes.txt` under `Graph.trashId`.
- ``Delete replaces the previous TRASH file on disk`` in `tests/Server.Tests/DocumentPersistChangeTests.fs` builds the graphs through `ViewModelDeleteOps.planDeleteChildSpan` and `SpecialNodeTestHelpers.applyChange`. `DocumentPersistChange.validatePathMoves` returns `Ok ()`. `DocumentPersistChange.persistGraphChange` returns `Ok`. The TRASH path contains the incoming body `INCOMING`. The previous File is omitted from `ownerParentByChild` and from TRASH Children.
- Shared helpers: `parentRange`, `stateOf`, `fileNode`, `workspaceFileWithTrashTwin`, and `assertIncomingKeepsTrashName` live in `tests/Shared.Tests/DeleteOpsTests.fs`. `SpecialNodeTestHelpers.applyChange` and `SpecialNodeTestHelpers.changeEventZero` live in `tests/Shared.Tests/SpecialNodeTestHelpers.fs`. `addDetachedMany` lives in `tests/Shared.Tests/GraphChildMapHelpers.fs`. `ModelBuilder.requireOk` lives in `src/Shared/ModelBuilder.fs`.
- Server helpers: `newTempDir` lives in `tests/Server.Tests/TestBackend.fs`. `requireOk` and `artifactFullPath` live in `tests/Server.Tests/DocumentPersistenceFixtures.fs`. The apply helpers are the same `SpecialNodeTestHelpers` functions.

## 5. Miss

- No findings.

## 6. Found elsewhere

The following issues were found beyond the ticket scope.  The fixes are suggested.

The PR body has no Found elsewhere list.

- No findings.
