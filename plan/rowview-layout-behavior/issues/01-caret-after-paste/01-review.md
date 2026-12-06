Check: fail: a one-line paste whose stored edit draft is empty leaves the caret at the start of the field.

# 01 — Caret after paste

Ticket: [[01-caret-after-paste-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. The measure lines are all under the 40-line limit. The longest new functions are `selectionAfterSelectPaste` at 20 lines, `finishMarkdownPaste` at 19, `placeOnCreated` at 18, and `placeAfterPaste` at 16. No `LONG`, `TAB`, `MUTABLE`, `PHRASE`, `BLANK_BLANK`, `BARE_ID`, or `FILE` line.
- **Hard.** `finishMarkdownPaste` takes nine positional arguments: `model`, `currentText`, `cursorPos`, `focusId`, `parentEntry`, `focusIdx`, `topLevelIds`, `pasteOps`, and `effects`. `.agents/rules/fsharp-source.md` says to group related function parameters into a named, reused type.
- **Judgement.** No findings.
- **Rules.** The source diff matches `.agents/rules/core-api.md`, `.agents/rules/writing-markdown.md`, `.agents/rules/refer-by-name.md`, and `.agents/rules/main-agent-behavior.md`.

## 2. Spec

- **One plain line, stored draft.** `pasteEditingSingleLine` stores `placeAfterPaste` of `PasteAfterRequest.OneLine`, which is the caret plus the pasted length, clamped to the node text. When the stored edit draft is not `""`, `EditingCaretPreserve.shouldPreserveDomCaret` is false. `placeEditingCaret` writes that index into `#edit-input` and `scheduleCaretAfterPaste` writes it again after the paste event.
- **Partial.** **One plain line, empty draft.** A one-line paste whose stored edit draft is `""` still stores the end index in `editingModeAfterPaste`. `shouldPreserveDomCaret` is true through `staleEmptySameFocus`. `ManageFocus.shouldInvoke` is also true, because the mode value is new. `placeEditingCaret` skips the stored end and schedules the live offset. The row patch assigns `textContent` on `.amb-text`, which clears the selection, so `getContentEditableCaretOffset` returns 0. The field shows the start of the text. The Working input records `shouldPreserveDomCaret` as false after a text replace. This draft makes that check true.

```fsharp
    elif pasteReset then
        scheduleCaretAfterPaste (getContentEditableCaretOffset root)
```

- **Several nodes.** `pasteEditingMultiline` calls `placeOnCreated` when the paste creates following nodes. `finishMarkdownPaste` calls `placeOnCreated` when more than one node is created. The mode is Editing on the last created node, and the caret is the end of that node's text. `revealCreatedNode` opens each collapsed ancestor so that node has a row.
- **Select mode.** `selectionAfterSelectPaste` uses `PasteAfterRequest.Select`. The selection is the one child after the pasted span, and the focus index is that child. When the pasted span already ends the parent, the selection is the last pasted node. Link paste keeps the pasted span and the focus on its first node.
- **Unnamed.** `PasteAfterRequest` and `PasteAfter` are new public types in `src/Shared/Paste.fs`. The ticket names the placement and leaves these type names unstated.

## 3. Arch

- No findings.

## 4. Tests

- **Suite.** `bash scripts/check-test.sh 2590` printed `DONE` and `/tmp/ambit-full-suite-20261206-151757.log`. Server tests: 804 passed, 1 skipped, 805 total. Shared tests: 1951 passed, 4 skipped, 1955 total. Failed: 0. The skip on the server run is ``Change.upload structure persistence preserves existing file mtime``.
- **One plain line.** ``plain one-line paste leaves the caret at the end of the pasted text`` calls `placeAfterPaste` with `PasteAfterRequest.OneLine` for caret 6 and `"there"` inside `"hello world"`. It expects index 11, before the end of the merged text.
- **Several nodes.** ``paste that creates several nodes leaves the caret at the end of the last node`` calls `placeAfterPaste` with `PasteAfterRequest.CreatedTexts` of `"alpha"`, `"beta"`, and `"gamma"`. It expects index 2 and a caret of 5.
- **Select mode.** ``select-mode paste focuses the node after the pasted nodes`` calls `placeAfterPaste` with `Select(1, 2, 5)` and expects the node at index 3. It calls `Select(1, 2, 3)` and expects the last pasted node at index 2.
- **Outputs.** The three named tests exist. Each checks the placement the Outputs line names.

## 5. Miss

- **Partial.** **One plain line, empty draft.** The field shows the caret at the start. The next step is another build round.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Accepted.** **Problem.** `src/Client/View.fs` gates the saved edit-caret restore with `if false then`. The restore body is unreachable. **Fix.** Remove the dead branch, or restore the saved caret when the edit caret should be preserved.
