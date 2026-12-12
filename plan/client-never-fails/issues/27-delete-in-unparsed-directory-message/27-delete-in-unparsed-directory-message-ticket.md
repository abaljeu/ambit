# 27 — Name the unparsed owning Directory Node when a delete is refused
**Status**: build
One job: When a user tries to delete a File Node whose owning Directory Node is unparsed, and the delete is refused, the error message names that unparsed owning Directory Node as the reason.

Type: bug-fixing
Blockers: none

## Incident

[ ] On 2026-12-12 Alan reported: "Minor bug: attempt to delete a file in an unparsed directory fails with an error message that isn't clearly identifying that the problem is the owner." The owner is the unparsed Directory Node that owns the File Node.

## Inputs

### Working

[ ] `Op.unparsedDocumentError` in `src/Shared/History.fs` (lines 210–211) is the literal `"operation cannot modify an unparsed document; parse it first"`. It names no Node and does not say that the owner is unparsed.
[ ] `Op.applyAllowing` in `src/Shared/History.fs` (lines 405–407) returns `ApplyResult.Invalid(state, unparsedDocumentError)` when `blockedForApply` is true. `Op.undo` (lines 501–503) returns the same message.
[ ] `Op.replaceIsBlocked` in `src/Shared/History.fs` (lines 261–283) decides whether a `Replace` is blocked. It checks whether the parent or a touched owned child is a member of an inaccessible document, with an exception for attaching or detaching document-root stubs under an Unparsed Directory or Workspace shell.
[ ] `Op.isBlockedByInaccessibleDocument` in `src/Shared/History.fs` (lines 292–307) applies `replaceIsBlocked` to `Op.Replace` and, for other ops, checks the involved Node ids.
[ ] `DocumentPartition.containingDocumentRootIds` in `src/Shared/DocumentPartition.fs` (lines 54–64) returns a document root and, for a document root such as a File Node, its enclosing document root, which is the owning Directory Node. `isMemberOfInaccessibleDocument` (lines 147–154) is true when one of those roots is Unparsed or PullingFile.
[ ] `ViewModelDeleteOps.planDeleteChildSpan` in `src/Shared/ViewModelDeleteOps.fs` (lines 422–427, planning in `planFromClassified` at lines 341–366) builds the Delete ops. Removing the child is a `Replace` on the parent through `ChildListWire.removeIndices`. A MoveToTrash item also adds a `Replace` that appends to TRASH, and a `SetName` when the name collides under TRASH.
[ ] A Delete of a File Node whose owning Directory Node is Unparsed is allowed when every owned child of that Directory Node is an Artifact Node. `replaceIsBlocked` takes the stub path, and the TRASH `Replace` is allowed because that File Node is a document root.
[ ] That same Delete is allowed when the File Node itself is Unparsed and every owned child of the Directory Node is an Artifact Node.
[ ] That Delete is refused when the Directory Node also owns a Normal Node. The refusing op is the first op, the `Replace` from `ChildListWire.removeIndices` on the Directory Node.
[ ] On that refused `Replace`, `replaceIsBlocked` has `stub` false, and both `parentBlocked` and `touched` are true. The apply message is `unparsedDocumentError`. The user sees `Delete: operation cannot modify an unparsed document; parse it first`.
[ ] `SetName` in that plan runs after the detach `Replace`. It is refused when the File Node itself is Unparsed and its name collides under TRASH. After the detach, the blocking root from `containingDocumentRootIds` is the File Node.
[ ] `UpdateOps.deleteChildSpan` in `src/Client/UpdateOps.fs` (lines 455–477, the error at line 475) calls `applyAndPost (displayName Delete)` and, on `Error msg`, sets `lastCmdResult` to `CmdLastResult.Error(None, msg)`.
[ ] `applyAndPost` in `src/Client/UpdateHelpers.fs` (line 216) applies the event locally through `SyncLogic.applyLocalEvent`, which calls `ResidentProjection.applyOps` (`src/Shared/SyncLogic.fs`, line 320; `src/Shared/ResidentProjection.fs`, line 81) and returns the apply message on `Invalid`. So the refusal happens in the browser client before any post.
[ ] `Controller.withDiagnostic` in `src/Client/Controller.fs` (lines 66–75) stamps the command name onto the result. `CmdLastResult.toDisplay` in `src/Shared/ViewModel.fs` (lines 264–272) formats it as `"<name>: <message>"`. `setCmdLastResultDisplay` (`src/Client/Controller.fs`, lines 78–81) writes it to `#cmd-last-result` (`src/Server/wwwroot/gambol.template.html`, line 19).
[ ] The download report shows this prefix pattern, `Download: operation cannot modify an unparsed document; parse it first` ([Download no-parse fix report](../../../download-no-parse-fix/report.md)).
[ ] `tests/Shared.Tests/HistoryTests.fs` (lines 320–325) holds `unparsedError` with this exact text and asserts it in `assertUnparsedInvalid`.

### Reference

- [[plan/context/bug-fix-sequence.md]]
- [[plan/context/ticket-rules.md]]

## Do not load

- Other Projects under `plan/`, except the download report named above.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Investigate: reproduce the refused delete of a File Node in an unparsed Directory Node, or name the evidence that shows it. Confirm which op and which branch of `replaceIsBlocked` refuses it, and confirm the exact text shown. The confirmed cause is in [27 — Investigate](27-investigate.md).
3. [ ] Investigate: write `27-investigate.md` with the cause, the files and functions, and the smallest fix that makes the message name the unparsed owning Directory Node. Change no source code.

## Outputs

- The message text shown when this delete is refused.
- Tests that assert the old text, such as `tests/Shared.Tests/HistoryTests.fs`.
- `delete of a File Node is refused when its unparsed Directory Node also owns a Normal Node` in `tests/Shared.Tests/HistoryTests.fs`. The build changes its expected message.
- `delete of a File Node under an unparsed Directory Node is allowed when every owned child is an Artifact Node` in `tests/Shared.Tests/HistoryTests.fs`. This Delete stays allowed.

## Stop when

[ ] Rewrite `27-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `Client never fails`: `<test name>`
[ ] All executed tests pass.
[ ] Rewrite `27-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
