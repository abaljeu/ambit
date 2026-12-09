# 01 — Caret after paste scope

Slice: After paste, the caret or the focus is after the pasted text. This report describes present paste, selection, and edit-field caret behavior for that ticket.

## Signatures

### Shared types

[ ] `EditCaret` in `src/Shared/ViewModel.fs`: `EndOfText` | `Utf16Index of int` | `LastVisualLineAtClientX of float` | `FirstVisualLineAtClientX of float`.

[ ] `EditCaret.utf16ClampedToLength : cursorUtf16: int -> textLen: int -> EditCaret` in `src/Shared/ViewModel.fs`.

[ ] `Selection` in `src/Shared/ViewModel.fs`: `{ range: SiteNodeRange; focus: int }` with comment that `focus` is always `range.start` or `range.endd - 1`.

[ ] `Mode` in `src/Shared/ViewModel.fs` includes `Selecting` and `Editing of originalText: string * caret: EditCaret`.

[ ] `EditingCaretPreserve.shouldPreserveDomCaret : previousModel: VM option -> model: VM -> bool` in `src/Shared/ViewModel.fs`.

[ ] `ManageFocus.focusedSiteId : model: VM -> SiteId` in `src/Shared/ViewModelSelection.fs`.

[ ] `ManageFocus.shouldInvoke : previousModel: VM option -> model: VM -> bool` in `src/Shared/ViewModelSelection.fs`.

[ ] `ViewModelSelection.focusedNodeId : graph: Graph -> sel: Selection -> NodeId` in `src/Shared/ViewModelSelection.fs`.

[ ] `ViewModelSelection.focusedInstanceId : sel: Selection -> SiteId option` in `src/Shared/ViewModelSelection.fs`.

[ ] `DocumentColdParse.planPasteOps : text: string -> Result<NodeId list * Op list, string>` in `src/Shared/documents/DocumentColdParse.fs`.

[ ] `DocumentColdParse.pasteRelativePath : text: string -> string` in `src/Shared/documents/DocumentColdParse.fs`.

[ ] `DocumentColdParse.PasteRelativePath` and `DocumentColdParse.PasteMarkdownRelativePath` literals in `src/Shared/documents/DocumentColdParse.fs`.

[ ] `DocumentColdParse.looksLikePastedMarkdown` is private; `pasteRelativePath` returns `PasteMarkdownRelativePath` when the markdown line test hits.

### Client paste and focus

[ ] `pasteNodes : pastedText: string -> preferredNodeIds: string option -> model: VM -> VM * Effect list` in `src/Client/UpdatePaste.fs`.

[ ] `pasteNodesOp : pastedText: string -> preferredNodeIds: string option -> model: VM -> VM * Effect list` in `src/Client/UpdateOps.fs`.

[ ] `onPaste : ev: Event -> dispatch: (Msg -> unit) -> unit` in `src/Client/Controller.fs`.

[ ] `readEditInputValue : unit -> string` and `readEditInputCursor : unit -> int` in `src/Client/UpdateHelpers.fs`.

[ ] `placeEditingCaret : preserveEditCaret: bool -> model: VM -> root: HTMLElement -> unit` (private) in `src/Client/FocusView.fs`.

[ ] `manageFocus : previousModel: VM option -> model: VM -> rowByInstanceId: Map<SiteId, HTMLElement> -> scrollBefore: Scrollports -> unit` in `src/Client/FocusView.fs`.

[ ] `patchDOM : oldModel: VM -> newModel: VM -> dispatch: (Msg -> unit) -> cache: Map<SiteId, HTMLElement> -> Map<SiteId, HTMLElement>` in `src/Client/View.fs`.

[ ] `RowView.Behavior.applyRowPatches : el: HTMLElement -> patches: RowPatch list -> unit` in `src/Client/RowView.fs`.

### UpdatePaste private helpers

[ ] `editingModeAfterPaste : m: VM -> focusId: NodeId -> caretUtf16: int -> VM` in `src/Client/UpdatePaste.fs`.

[ ] `pasteNodesSelecting`, `pasteNodesEditing`, `pasteEditingSingleLine`, `pasteEditingMultiline`, `pasteEditingMarkdown`, `pasteEditingLink`, `pasteEditingPlainText`, `selectPasted`, `spliceTextAtCaret`, `normalizePasteLines`, `planColdPaste`, `tryPasteLinkIds`, `tryResolveNodeIdsFormat` in `src/Client/UpdatePaste.fs`.

## Match sites

### Entry and dispatch

[ ] `RowView.Behavior.wireEditText` attaches `paste` on `.amb-text` and calls `onPaste ev dispatch` in `src/Client/RowView.fs`.

[ ] `App.fs` attaches `paste` on `hidden-input` and calls `onPaste ev dispatch` in `src/Client/App.fs`.

[ ] `onPaste` calls `dispatch (ApplyOp (withDiagnostic (Some "Paste") (pasteNodesOp pastedText nodeIds)))` in `src/Client/Controller.fs`.

[ ] `pasteNodesOp` calls `pasteNodes` then `withSiteMap` in `src/Client/UpdateOps.fs`.

### pasteNodes mode and selection guards

[ ] `pasteNodes` returns unchanged when `selectedNodes` is `None` in `src/Client/UpdatePaste.fs`.

[ ] `pasteNodes` returns unchanged when `parsePasteText pastedText` is empty in `src/Client/UpdatePaste.fs`.

[ ] `pasteNodes` matches `model.mode` to `Selecting` → `pasteNodesSelecting`, `Editing (originalText, _)` → `pasteNodesEditing`, overlays → unchanged in `src/Client/UpdatePaste.fs`.

### Select-mode paste

[ ] `pasteNodesSelecting` matches `tryPasteLinkIds` to link ids (`existingIds, []` ops) or `planColdPaste pastedText` in `src/Client/UpdatePaste.fs`.

[ ] `pasteNodesSelecting` builds `ChildListWire.edit` at `selRange.start` with delete span `selRange.endd - selRange.start` and insert `childrenForPaste model.graph topLevelIds` in `src/Client/UpdatePaste.fs`.

[ ] `pasteNodesSelecting` sets `selectedNodes` to `{ range = { parent; start = selRange.start; endd = selRange.start + topLevelIds.Length }; focus = selRange.start }` and does not change `mode` in `src/Client/UpdatePaste.fs`.

### Edit-mode paste

[ ] `pasteNodesEditing` reads `currentText`, `cursorPos`, `focusId`, `parentId`, `focusIdx` from DOM and selection in `src/Client/UpdatePaste.fs`.

[ ] `pasteNodesEditing` matches link ids → `pasteEditingLink`, markdown path → `pasteEditingMarkdown`, else `pasteEditingPlainText` in `src/Client/UpdatePaste.fs`.

[ ] `pasteEditingPlainText` matches one normalized line → `pasteEditingSingleLine`, multiple lines → `pasteEditingMultiline` in `src/Client/UpdatePaste.fs`.

[ ] `pasteEditingSingleLine` uses `spliceTextAtCaret`, `Op.SetText`, then `editingModeAfterPaste m focusId (cursorPos + firstText.Length)` when text changes in `src/Client/UpdatePaste.fs`.

[ ] `pasteEditingMultiline` splices first line into focus node, `planColdPaste restText` for following ids, `ChildListWire.insertAt` at `focusIdx + 1`, then `editingModeAfterPaste m focusId (cursorPos + firstText.Length)` in `src/Client/UpdatePaste.fs`.

[ ] `pasteEditingMarkdown` on empty `currentText` uses `ChildListWire.edit` replace one child at `focusIdx`; on non-empty uses `insertAt` at `focusIdx + 1`; empty → `selectPasted`, non-empty → `editingModeAfterPaste m focusId cursorPos` in `src/Client/UpdatePaste.fs`.

[ ] `pasteEditingLink` may `SetText` when `currentText <> originalText`, then `insertAt` at `focusIdx + 1` with resolved refs, then `editingModeAfterPaste m focusId cursorPos` in `src/Client/UpdatePaste.fs`.

[ ] `selectPasted` sets `mode = Selecting` and `selectedNodes = Some { range; focus = start }` in `src/Client/UpdatePaste.fs`.

[ ] `editingModeAfterPaste` sets `mode = Editing (m.graph.nodes.[focusId].text, EditCaret.utf16ClampedToLength caretUtf16 t.Length)` in `src/Client/UpdatePaste.fs`.

### DOM patch and focus after apply

[ ] `patchDOM` computes `preserveEditCaret = EditingCaretPreserve.shouldPreserveDomCaret (Some oldModel) newModel` in `src/Client/View.fs`.

[ ] `patchDOM` may capture `savedEditCaret` from live DOM when `preserveEditCaret` is true; restoration is gated by `if false then` (dead branch) in `src/Client/View.fs`.

[ ] `patchDOM` calls `manageFocus (Some oldModel) newModel cache' scrollBefore` when `ManageFocus.shouldInvoke (Some oldModel) newModel` in `src/Client/View.fs`.

[ ] `applyRowPatches` matches `SetText txt` and sets `.amb-text` `textContent` in `src/Client/RowView.fs`.

[ ] `manageFocus` in `Editing _` calls `focusEditingField preserveEditCaret model scrollBefore` in `src/Client/FocusView.fs`.

[ ] `placeEditingCaret` when `not preserveEditCaret` matches `Editing (_, caret)` and calls `setEditorCaret` for `Utf16Index` and other `EditCaret` cases in `src/Client/FocusView.fs`.

[ ] `manageFocus` in `Selecting` focuses `#hidden-input` and scrolls focused row when focused site id changes in `src/Client/FocusView.fs`.

### Cold parse classification

[ ] `planPasteOps` uses `pasteRelativePath text` on a stub graph via `planApplyCold` and `peelDocumentRootOps` in `src/Shared/documents/DocumentColdParse.fs`.

[ ] `pasteNodesEditing` branches markdown when `DocumentColdParse.pasteRelativePath pastedText = PasteMarkdownRelativePath` in `src/Client/UpdatePaste.fs`.

## Present behavior — select mode

[ ] Select-mode external paste replaces the selected child span: `ChildListWire.edit` removes `selRange.endd - selRange.start` children starting at `selRange.start` and inserts pasted top-level nodes at that index.

[ ] After select-mode paste, `range.start` stays the pre-paste selection start index; `range.endd` becomes `selRange.start + topLevelIds.Length`.

[ ] After select-mode paste, `Selection.focus` is `selRange.start`, the index of the first pasted node, not the index after the pasted span.

[ ] Select-mode paste leaves `model.mode` as `Selecting`; only `selectedNodes` updates.

[ ] Link paste in select mode uses the same `pasteNodesSelecting` replace path with `topLevelIds = existingIds` and `pasteOps = []`.

[ ] `ManageFocus.focusedSiteId` after select-mode paste resolves via `focusedInstanceId`, which reads `sel.range.parent.children.[sel.focus]` — the first pasted row instance when focus equals `range.start`.

## Present behavior — edit mode one plain line

[ ] One plain line pastes into the focused node text at `cursorPos` via `spliceTextAtCaret currentText cursorPos firstText`; leading tab depth on the line is stripped before splice.

[ ] When the spliced text differs from graph `originalText`, paste applies `Op.SetText(focusId, originalText, newText)`.

[ ] After one-line paste, stored caret is `cursorPos + firstText.Length`, passed through `EditCaret.utf16ClampedToLength` against post-apply graph node text in `editingModeAfterPaste`.

[ ] One-line paste keeps `mode` as `Editing` on the same focused node; `pasteNodesEditing` does not move selection to a new instance.

[ ] `editingModeAfterPaste` allocates a new `Editing` mode value, so `LanguagePrimitives.PhysicalEquality` with the pre-paste mode is false.

[ ] `EditingCaretPreserve.shouldPreserveDomCaret` is false after one-line paste because the `Editing` mode reference changes.

[ ] `ManageFocus.shouldInvoke` is true after one-line paste because mode physical reference changes.

[ ] `RowView.Behavior.applyRowPatches` `SetText` assigns `textContent` on `.amb-text`, which clears the live contenteditable caret before `manageFocus` runs.

[ ] `placeEditingCaret` with `preserveEditCaret = false` sets the DOM caret from `EditCaret.Utf16Index` in the new `Editing` mode.

## Present behavior — edit mode multiline plain

[ ] Multiline plain paste splices only the first line into the focused node; remaining lines are cold-planned and inserted as following siblings under the same parent at `focusIdx + 1`.

[ ] Multiline plain paste keeps `mode` as `Editing` on the original focused node id, not on the last created sibling node.

[ ] Multiline plain paste stores caret at `cursorPos + firstText.Length` (end of first-line splice in the focus node), not at the end of text in the last new node.

## Present behavior — edit mode markdown paste

[ ] Markdown path is selected when `pasteRelativePath pastedText` is `PasteMarkdownRelativePath` (heading, table line, or two or more list-marker lines per `looksLikePastedMarkdown`).

[ ] When the focus node `currentText` is empty, markdown paste replaces that child slot via `ChildListWire.edit` at `focusIdx` with the pasted tree, then `selectPasted` sets `Selecting` with range covering pasted nodes and `focus = focusIdx`.

[ ] When the focus node already has text, markdown paste inserts the tree at `focusIdx + 1`, keeps `Editing` on the original focus node, and stores caret at pre-paste `cursorPos` unchanged.

[ ] Non-empty markdown paste may still emit `SetText` when `currentText <> originalText` before insert.

## Present behavior — edit mode link paste

[ ] Link paste in edit mode commits live text with `Op.SetText` when `currentText <> originalText`, then inserts resolved existing nodes at `focusIdx + 1`.

[ ] Link paste in edit mode stays `Editing` on the original focus node with stored caret at pre-paste `cursorPos` via `editingModeAfterPaste`.

[ ] Link paste in select mode uses the same replace-and-selection update as external text paste in `pasteNodesSelecting`.

## Existing tests

[ ] `buildPasteOpsFromClipboard single node gets fresh id and same text` in `tests/Shared.Tests/PasteTests.fs` checks clipboard op building; it does not cover caret or selection after paste.

[ ] `buildPasteOpsFromClipboard remaps parent-child relationship` in `tests/Shared.Tests/PasteTests.fs` checks id remap; no caret or selection.

[ ] `buildPasteOpsFromClipboard multiple top-level nodes` in `tests/Shared.Tests/PasteTests.fs` checks top-level count; no caret or selection.

[ ] `buildPasteOpsFromClipboard all old ids absent from new graph keys` in `tests/Shared.Tests/PasteTests.fs` checks new ids; no caret or selection.

[ ] `select-mode external multiline paste keeps non-selected siblings` in `tests/Shared.Tests/DocumentColdParseTests.fs` checks sibling texts after replace mirroring `pasteNodesSelecting`; it does not assert `Selection.focus`, `range.endd`, or mode.

[ ] `live-parent planApplyCold peel is empty when siblings exist` in `tests/Shared.Tests/DocumentColdParseTests.fs` documents stub-root planning; no caret or selection.

[ ] Markdown line-test facts (`paste heading uses markdown path`, `paste one dash line stays plain`, and related) in `tests/Shared.Tests/DocumentColdParseTests.fs` check `pasteRelativePath` and op shapes; no paste caret or selection.

[ ] `EditingCaretPreserve false when EditCaret in model changes` in `tests/Shared.Tests/ViewModelTests.fs` covers preserve rules; not wired to paste.

[ ] `ManageFocus true when EditCaret in model changes` in `tests/Shared.Tests/ViewModelTests.fs` covers focus gate; not wired to paste.

[ ] `joinWithNextPlan joins current text into next node` in `tests/Shared.Tests/ViewModelJoinOpsTests.fs` asserts `EditCaret.Utf16Index` at join boundary; analog to splice caret, not paste.

[ ] `utf16ClampedToLength` tests in `tests/Shared.Tests/EditCaretTests.fs` cover clamp helper used by `editingModeAfterPaste`; not paste integration.

[ ] No test in `tests/Shared.Tests` or elsewhere asserts `pasteNodes`, `editingModeAfterPaste`, or post-paste `Selection.focus` for edit or select mode.

## Copy-from

[ ] `editingModeAfterPaste` in `src/Client/UpdatePaste.fs` is the helper that sets post-paste `Editing` baseline text from graph and UTF-16 caret clamped to node length.

[ ] `applyJoin` in `src/Client/UpdateEdit.fs` sets `mode = Editing (text, caret)` after graph ops and is the Client pattern for applying a stored `EditCaret` after `SetText`-class patches.

[ ] `joinWithNextPlan` in `src/Shared/ViewModelJoinOps.fs` places `EditCaret.Utf16Index currentText.Length` at the splice boundary when joining into the next node (end of inserted current text, not start).

[ ] `joinWithPreviousPlan` / `previousJoinPlan` in `src/Shared/ViewModelJoinOps.fs` places `EditCaret.Utf16Index prevNode.text.Length` at the join boundary into the previous node.

[ ] `continueEditAfterSplit` in `src/Shared/ViewModelSplitOps.fs` places `EditCaret.Utf16Index 0` on continue-edit text after split (start of target field, not end of pasted content).

[ ] Split join copy-from for end-of-insert placement is `joinWithNextPlan` caret `currentText.Length`, not split continue-edit.

## write-ticket

### Source files

[ ] `src/Client/UpdatePaste.fs` — caret index, focus node or instance, and select-mode `Selection.focus` after paste.

[ ] `src/Client/FocusView.fs` — DOM caret placement when paste changes `Editing` or `Selecting` focus semantics.

[ ] `src/Client/View.fs` — interaction of `patchDOM`, `EditingCaretPreserve`, and `manageFocus` after paste-driven `SetText`.

[ ] `src/Shared/ViewModel.fs` — only if `EditingCaretPreserve` or `Selection` focus rules must change for paste (optional).

### Tests to add or change (at most four)

[ ] `edit single-line paste stores caret after inserted text` in `tests/Shared.Tests` — exercise mirror of `pasteEditingSingleLine` / `editingModeAfterPaste` on `VM.mode` caret index.

[ ] `edit multiline paste stores caret on last created node at end of last line` in `tests/Shared.Tests` — assert intended post-ticket caret node and index (will fail until implemented).

[ ] `select-mode paste sets selection focus after pasted nodes` in `tests/Shared.Tests` — extend select-paste mirror to assert `focus` and `range` after replace (will fail until implemented).

[ ] `paste allocates new Editing mode so ManageFocus invokes caret apply` in `tests/Shared.Tests` — `ManageFocus.shouldInvoke` and `EditingCaretPreserve` across a paste model transition.

## Summary for ticket author

[ ] Select mode today: replace selected children with pasted top-level nodes; selection range covers those nodes at indices `[start, start + count)`; `focus` is `range.start` (first pasted node); mode stays `Selecting`.

[ ] Edit mode one line today: splice at caret; stored caret is `cursorPos + pastedLineLength` clamped; new `Editing` mode triggers `manageFocus` and DOM caret from model after `SetText` clears the field.

[ ] Edit mode multiline plain today: first line stays in focus node with caret at end of that splice; following lines become siblings; focus node and `Editing` target stay the original row.

[ ] Edit mode markdown today: empty focus node → `Selecting` with range over pasted tree and `focus` at first pasted index; non-empty focus node → tree as following siblings, `Editing` on original node, caret at pre-paste `cursorPos`.

[ ] Edit mode link today: same select replace as external paste in select mode; in edit mode insert refs below, stay `Editing` on original node, caret at pre-paste `cursorPos`.