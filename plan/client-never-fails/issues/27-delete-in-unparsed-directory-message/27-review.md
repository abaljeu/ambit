# 27 — Name the unparsed owning Directory Node when a delete is refused

Ticket: [[27-delete-in-unparsed-directory-message-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

`Op.applyAllowing` in `src/Shared/History.fs` names the unparsed owning Directory Node when a Delete is refused. For Directory Node `docs`, the apply message is `the owning directory docs is unparsed; parse it first`, and the display is `Delete: the owning directory docs is unparsed; parse it first`. A blocking File Node keeps `operation cannot modify an unparsed document; parse it first`. `Op.undo` keeps that sentence. Miss is empty, so the next step is refactor.

## 1. Standards

1. **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` printed five bindings in `Op` in `src/Shared/History.fs`: `inaccessibleOwnerWord` 6 lines, `isInaccessibleDocument` 5 lines, `owningDocumentMessage` 9 lines, `blockedDocumentRootIds` 17 lines, `unparsedBlockMessage` 13 lines. It printed `tests/Shared.Tests/HistoryTests.fs` line 978 at 121 characters and line 995 at 102 characters, and the script exited 1 on those two lines. The 100-character limit applies to source. Tests sit outside that limit. Each new binding is within 40 lines. `src/Shared/History.fs` is 655 lines. The scan printed no glossary phrase and no bare id.
2. **Owned-child filter.** **Judgement.** Duplicated Code. `Op.blockedDocumentRootIds` in `src/Shared/History.fs` repeats the owned-child filter from `Op.involvedNodeIds` in the same file. Source: [[plan/context/SMELLS.md]]. The hunk is `oldChildren @ newChildren |> List.choose (fun child -> if Node.childOwnership graph parentId child = Ownership.Owner then Some child.id else None)`.
3. **Root id name.** **Judgement.** Mysterious Name. `Op.blockedDocumentRootIds` in `src/Shared/History.fs` returns every containing document root for the op sites. `Op.owningDocumentMessage` then keeps an inaccessible Directory Node or Workspace Node. Source: [[plan/context/SMELLS.md]]. The hunk is `let private blockedDocumentRootIds (graph: Graph) (op: Op) =`.

## 2. Spec

1. **One job.** No findings. The refused Delete names Directory Node `docs` with `the owning directory docs is unparsed; parse it first`. The allowed Delete stays `ApplyResult.Changed` and the File Node lands under TRASH. A blocking File Node keeps `operation cannot modify an unparsed document; parse it first`. `Op.undo` keeps that sentence. The ticket names no spec story.

## 3. Arch

1. **History.** No findings. Arch section 2 item 8, History, names `src/Shared/History.fs` for the parent change check. The diff is `Op.unparsedBlockMessage` and `Op.applyAllowing` in that file.

## 4. Tests

1. **Targeted run.** This review ran `scripts/agent-test.sh --filter "FullyQualifiedName~delete of a File Node|FullyQualifiedName~unparsed invariant also applies to directory and workspace documents|FullyQualifiedName~edit or rename of unparsed file|FullyQualifiedName~edit of no-server-file document is rejected|FullyQualifiedName~nested file parse still allowed when enclosing directory is unparsed" shared`. Passed 7, failed 0. The full suite stayed unrun.
2. **Refused Delete.** `delete of a File Node is refused when its unparsed Directory Node also owns a Normal Node` in `tests/Shared.Tests/HistoryTests.fs` applies the planned Delete ops through `ResidentProjection.applyOps` and expects the apply message and `Delete: the owning directory docs is unparsed; parse it first` from `CmdLastResult.toDisplay`.
3. **Allowed Delete.** `delete of a File Node under an unparsed Directory Node is allowed when every owned child is an Artifact Node` in `tests/Shared.Tests/HistoryTests.fs` expects `ApplyResult.Changed`, the File Node absent under the Directory Node, and the File Node present under TRASH.
4. **File Node sentence.** `edit or rename of unparsed file root is rejected`, `edit or rename of unparsed file descendant is rejected`, and `edit of no-server-file document is rejected` in `tests/Shared.Tests/HistoryTests.fs` still expect `operation cannot modify an unparsed document; parse it first`.
5. **Helpers.** The Delete tests use these helpers.
   - `homeDocsNote`, `addOwnedNormal`, `deleteFileOps`, `withDocumentState`, `expectChanged`, and `expectInvalid` in `tests/Shared.Tests/HistoryTests.fs`
   - `FileNodeOps.planCreateWorkspace`, `FileNodeOps.planCreateOwnedDirectory`, and `FileNodeOps.planCreateOwnedFile` in `src/Shared/FileNodeOps.fs`
   - `ViewModelDeleteOps.classifyDeleteForChildSpan` and `ViewModelDeleteOps.planDeleteChildSpan` in `src/Shared/ViewModelDeleteOps.fs`
   - `ResidentProjection.applyOps` in `src/Shared/ResidentProjection.fs`
   - `CmdLastResult.toDisplay` in `src/Shared/ViewModel.fs`
   - `CommandEntry.displayName` in `src/Shared/CommandEntry.fs`

## 5. Miss

1. No findings.

## 6. Found elsewhere

1. **Reconciliation message.** **Accepted.** **Problem.** `LazyLoadReconciliation.planTrashNode` in `src/Shared/dotnet/LazyLoadReconciliation.fs` returns `operation cannot modify an unparsed document; parse it first` when the Node is a member of an Unparsed document. `tests/Shared.Tests/LazyLoadReconciliationTests.fs` asserts that sentence. **Fix.** A later ticket names the owning Directory Node in that reconciliation message, or uses the apply message. This ticket leaves that path as it is.
