# 01 — Caret after paste

Ticket: [[01-caret-after-paste-ticket.md]]

Review: [[01-review.md]]

Check: pass

## 1. Parameter group

`finishMarkdownPaste` in `src/Client/UpdatePaste.fs` takes these arguments.

- `model`
- `PasteEdit`
- `PasteSlot`
- `ColdPastePlan`
- `effects`

[x] `PasteEdit` holds the live edit text, the caret, and the focused node.
[x] `pasteNodesEditing` builds `PasteEdit`. `pasteEditingMarkdown` and `finishMarkdownPaste` read it.
[x] `PasteSlot` holds the parent id, the parent row, and the child index.
[x] `pasteNodesEditing` builds `PasteSlot`. `pasteEditingMarkdown` and `finishMarkdownPaste` read it.
[x] `ColdPastePlan` holds the top-level node ids and the ops.
[x] `planColdPaste` returns `ColdPastePlan`. `pasteNodesSelecting`, `pasteEditingMultiline`, `pasteEditingMarkdown`, and `finishMarkdownPaste` read it.
[x] `ColdPastePlan.empty` is the plan with an empty id list and an empty op list.
[x] The caret, the focus, the created nodes, and the applied ops stay the same.

## 2. Placement types

[x] Process step 2 of the ticket names `PasteAfterRequest` and `PasteAfter`.
[x] `placeAfterPaste` in `src/Shared/Paste.fs` reads `PasteAfterRequest` and returns `PasteAfter`.
[x] Both types keep `[<RequireQualifiedAccess>]`.
[x] Each type name is more than one word.

## 3. Select paste

[x] `selectionOnPastedSpan` in `src/Client/UpdatePaste.fs` builds the pasted span with the focus on the first node.
[x] A link paste in `selectionAfterSelectPaste` calls `selectionOnPastedSpan`.
[x] `selectionAfterSelectPaste` calls `selectionOnPastedSpan` when `placeAfterPaste` returns a value other than `PasteAfter.SelectNode`.
[x] A `PasteAfter.SelectNode` result still sets `start`, `endd`, and `focus` from that result.

## 4. Saved caret restore

[x] `patchDOM` in `src/Client/View.fs` keeps `if false then` on the saved edit-caret restore.

## 5. Suite

[x] The branch contains `origin/staging` at `e8a511b2`.
[x] `bash scripts/check-test.sh 3213` printed `DONE` and `/tmp/ambit-full-suite-20261206-201548.log`.
[x] The log ends `full suite finished`.
[x] Server passed 807, failed 0, skipped 1, total 808, duration 3 m 15 s.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1952, failed 0, skipped 4, total 1956, duration 29 s.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``

## 6. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] The measure block lists each binding at 40 lines or under.
[x] `finishMarkdownPaste` is 15 lines.
[x] `selectionAfterSelectPaste` is 15 lines.
[x] `selectionOnPastedSpan` is 6 lines.
