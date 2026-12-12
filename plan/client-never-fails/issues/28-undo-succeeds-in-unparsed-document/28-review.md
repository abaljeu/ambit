# 28 — Undo succeeds inside an unparsed document

Ticket: [[28-undo-succeeds-in-unparsed-document-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

`Op.undo` in `src/Shared/History.fs` calls `undoAllowed` for every document state. `Op.guardsUnparsedForBody` in that file returns false for an Undo body and a Redo body. `Ev.apply`, `SyncLogic.foldProjectedEvents`, `BootCache.applyLoggedEvent`, and `ChangeAmendment.applyPosted` pass that result as `guardUnparsed`. `SyncLogic.applyInverse`, `ResidentProjection.undoAllPending`, and `SyncLogic.undoPendingGraph` pass false. Ordinary edits stay gated by `Op.isBlockedByInaccessibleDocument`. The Invalid undo fallback stays. Miss is empty, so the next step is refactor.

## 1. Standards

1. **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` printed two bare-id lines in `28-undo-succeeds-in-unparsed-document-ticket.md` and `src/Shared/History.fs::internal` at lines 393–394 (2 lines). The script exited 1. `marksOwningPersist` is that 2-line binding. The scanner reads `let internal` as the name `internal`. `Op.guardsUnparsedForBody` is lines 405–412 (8 lines). `Op.undo` is lines 561–562. Each new binding is within 40 lines. No added source line exceeds 100 characters. `src/Shared/History.fs` is 664 lines. The scan printed no glossary phrase.
2. **Pull request number.** **Hard.** The Reference item in `28-undo-succeeds-in-unparsed-document-ticket.md` identifies 720 — Name the unparsed owning Directory Node when a delete is refused by number only: `until PR #720 lands`. Cite [[.agents/rules/refer-by-name.md]]: never identify anything only by number. The same scan's link text is 715 — Confirmed-graph baseline, so that line keeps its name.

## 2. Spec

1. **One job.** No findings. The ticket names no spec story. `Op.undo` restores the prior value when the File Node is Unparsed or PullingFile. `SyncLogic.applyLocalUndo` does the same for the user Undo command. Undo of each `Op` case leaves `parseState`, `pullingFile`, and the document-state enum of every remaining Node unchanged. `ChangeAmendment.markCreatedUnparsed` still runs from `ChangeAmendment.applyPosted` when `commandName` is `Parse`. A product Undo body has no `Op.NewSpecialNode`, because `Op.invertAll` drops that case, so that mark writes no parse state.

## 3. Arch

1. **Apply and undo modules.** No findings. Arch section 2 item 1 names `src/Shared/SyncLogic.fs` for undo and replay. Item 3 names `src/Shared/ResidentProjection.fs` for `applyOpAllowing`. Item 8 names `src/Shared/History.fs` and `tests/Shared.Tests/HistoryTests.fs`. `BootCache.applyLoggedEvent` and `ChangeAmendment.applyPosted` are the boot fold and the server post the ticket names. The map assigns that gate to no other module.

## 4. Tests

1. **Targeted run.** This review ran `scripts/agent-test.sh --filter "FullyQualifiedName~undo of SetText inside an Unparsed File restores the text|FullyQualifiedName~applyLocalUndo inside an Unparsed File restores the text|FullyQualifiedName~Op.undo of each Op kind on a Current graph leaves parse state|FullyQualifiedName~edit or rename of unparsed file|FullyQualifiedName~edit of no-server-file document is rejected" shared`. Passed 6, failed 0. The full suite stayed unrun.
2. **Parse axes.** ``Op.undo of each Op kind on a Current graph leaves parse state`` in `tests/Shared.Tests/HistoryTests.fs` applies each `Op` case while the File Node is Current, sets that File Node to Unparsed and a second File Node to PullingFile, snapshots `parseState`, `pullingFile`, and the document-state enum, calls `Op.undo`, and expects each remaining Node to match the snapshot. The case names match `FSharpType.GetUnionCases` of `Op`.
3. **Direct undo.** ``undo of SetText inside an Unparsed File restores the text`` in `tests/Shared.Tests/HistoryTests.fs` applies `Op.SetText` while the File Node is Current, sets that File Node to Unparsed, calls `Op.undo`, and expects `ApplyResult.Changed` with text `file.txt` and document state Unparsed. The same undo restores `file.txt` when that File Node is PullingFile.
4. **User Undo.** ``applyLocalUndo inside an Unparsed File restores the text`` in `tests/Shared.Tests/HistoryTests.fs` records a local Edit whose new text `file.txt` is already on an Unparsed File Node, calls `SyncLogic.applyLocalUndo`, and expects `Ok` with text `before`, document state Unparsed, `ParseState.Unparsed`, and `pullingFile` false.
5. **Ordinary edits.** `edit or rename of unparsed file root is rejected`, `edit or rename of unparsed file descendant is rejected`, and `edit of no-server-file document is rejected` in `tests/Shared.Tests/HistoryTests.fs` still expect `operation cannot modify an unparsed document; parse it first` from `Op.apply`.
6. **Helpers.** The undo tests use these helpers.
   - `unparsedFileState`, `withDocumentState`, `expectChanged`, `parseAxes`, `snapshotAxes`, `assertAxesHeld`, `undoCases`, and `runUndoCase` in `tests/Shared.Tests/HistoryTests.fs`
   - `Op.apply` and `Op.undo` in `src/Shared/History.fs`
   - `ClientHistory.clear`, `ClientHistory.record`, and `ClientHistory.mintChange` in `src/Shared/ClientHistory.fs`
   - `ClientSyncState.create` in `src/Shared/ActorLive.fs`
   - `SyncLogic.applyLocalUndo` in `src/Shared/SyncLogic.fs`
   - `GraphMutate.setDocumentState` in `src/Shared/GraphMutate.fs`
   - `Node.documentStateEnum` in `src/Shared/Model.fs`

## 5. Miss

1. No findings.

## 6. Found elsewhere

1. No findings. The pull request body has no Found elsewhere list.
