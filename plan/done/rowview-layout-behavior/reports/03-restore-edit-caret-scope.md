# [03 — Remove the dead caret restore and place the caret after a paste](plan/done/rowview-layout-behavior/issues/03-restore-edit-caret/03-restore-edit-caret-ticket.md) — implement scope

Mode: implement. Review: [03 — Remove the dead caret restore and place the caret after a paste review](plan/done/rowview-layout-behavior/issues/03-restore-edit-caret/03-review.md).

### Signatures

[ ] `type EditCaret` in `src/Shared/ViewModel.fs`: `EndOfText` | `Utf16Index of int` | `LastVisualLineAtClientX of float` | `FirstVisualLineAtClientX of float`.
[ ] `EditCaret.utf16ClampedToLength : int -> int -> EditCaret` in `src/Shared/ViewModel.fs`.
[ ] `type Mode` in `src/Shared/ViewModel.fs`: includes `Editing of originalText: string * caret: EditCaret`.
[ ] `type VM` in `src/Shared/ViewModel.fs`: record with `mode: Mode` and the graph, selection, and site-map fields.
[ ] `EditingCaretPreserve.shouldPreserveDomCaret : VM option -> VM -> bool` in `src/Shared/ViewModel.fs`.
[ ] `EditingCaretPreserve` private helpers in `src/Shared/ViewModel.fs`: `focusNodeText : VM -> string option`, `sameFocus : VM -> VM -> bool`, `staleEmptySameFocus : VM -> VM -> string -> EditCaret -> bool`.
[ ] `ManageFocus.shouldInvoke : VM option -> VM -> bool` in `src/Shared/ViewModelSelection.fs`.
[ ] `ManageFocus.focusedSiteId : VM -> SiteId` in `src/Shared/ViewModelSelection.fs`.
[ ] `type PasteAfterRequest` in `src/Shared/Paste.fs`: `OneLine of caretUtf16: int * pastedUtf16: int * nodeUtf16: int` | `CreatedTexts of string list` | `Select of start: int * pastedCount: int * childCount: int`.
[ ] `type PasteAfter` in `src/Shared/Paste.fs`: `EditFocus of EditCaret` | `EditLastCreated of index: int * caret: EditCaret` | `SelectNode of start: int * endd: int * focus: int`.
[ ] `placeAfterPaste : PasteAfterRequest -> PasteAfter` in `src/Shared/Paste.fs`.
[ ] `pasteEventResetsCaret : unit -> bool` (private) in `src/Client/FocusView.fs`.
[ ] `storedCaretUtf16 : HTMLElement -> EditCaret -> int` (private) in `src/Client/FocusView.fs`.
[ ] `scheduleCaretAfterPaste : int -> unit` (private) in `src/Client/FocusView.fs`.
[ ] `scheduleStoredPasteEnd : HTMLElement -> VM -> unit` (private) in `src/Client/FocusView.fs`.
[ ] `placeEditingCaret : bool -> VM -> HTMLElement -> unit` (private) in `src/Client/FocusView.fs`.
[ ] `focusEditingField : bool -> VM -> Scrollports -> unit` (private) in `src/Client/FocusView.fs`.
[ ] `manageFocus : VM option -> VM -> Map<SiteId, HTMLElement> -> Scrollports -> unit` in `src/Client/FocusView.fs`.
[ ] `patchDOM : VM -> VM -> (Msg -> unit) -> Map<SiteId, HTMLElement> -> Map<SiteId, HTMLElement>` in `src/Client/View.fs`.
[ ] `oneLineCaretUtf16 : int -> int -> int -> int` (private) in `src/Client/UpdatePaste.fs`.
[ ] `editingModeAfterPaste : VM -> NodeId -> int -> VM` (private) in `src/Client/UpdatePaste.fs`.
[ ] `editingUnchangedAtCaret : VM -> string -> int -> VM` (private) in `src/Client/UpdatePaste.fs`.
[ ] `pasteEditingSingleLine : VM -> string -> string -> int -> NodeId -> string -> VM * Effect list` (private) in `src/Client/UpdatePaste.fs`.
[ ] `pasteNodes : string -> string option -> VM -> VM * Effect list` in `src/Client/UpdatePaste.fs`.
[ ] `pasteNodesOp : string -> string option -> VM -> VM * Effect list` in `src/Client/UpdateOps.fs`.
[ ] `onPaste : Event -> (Msg -> unit) -> unit` in `src/Client/Controller.fs`.

### Match sites

[ ] `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs`, function `shouldPreserveDomCaret`: arm `Some prev, Editing (text, _) when PhysicalEquality prev.mode model.mode` → `true`.
[ ] Same function: arm `Some prev, Editing (text, caret) when staleEmptySameFocus prev model text caret` → `true`.
[ ] Same function: wildcard arm → `false`.
[ ] `EditingCaretPreserve.staleEmptySameFocus`: arm `Editing ("", _), EditCaret.Utf16Index 0` with non-empty `text`, `sameFocus`, and `focusNodeText` matching node text → `true`.
[ ] `placeEditingCaret` in `src/Client/FocusView.fs`: `if not preserveEditCaret` branch matches `model.mode` as `Editing (_, caret)` and nests `match caret` on `EndOfText`, `Utf16Index`, `LastVisualLineAtClientX`, `FirstVisualLineAtClientX`.
[ ] Same function: `elif pasteReset` calls `scheduleStoredPasteEnd root model` when `preserveEditCaret` is true.
[ ] `scheduleStoredPasteEnd` in `src/Client/FocusView.fs`: matches `model.mode` as `Editing (_, caret)` and passes `storedCaretUtf16 root caret` to `scheduleCaretAfterPaste`.
[ ] `storedCaretUtf16` in `src/Client/FocusView.fs`: matches `EditCaret` variants; `EndOfText` uses `root.textContent.Length`; `Utf16Index p` returns `p`; visual-line variants call `getContentEditableCaretOffset root`.
[ ] `oneLineCaretUtf16` in `src/Client/UpdatePaste.fs`: matches `placeAfterPaste (PasteAfterRequest.OneLine (...))` as `PasteAfter.EditFocus (EditCaret.Utf16Index index)` or falls back to `caretUtf16 + pastedUtf16`.
[ ] `pasteEditingSingleLine` in `src/Client/UpdatePaste.fs`: when `newText = originalText` calls `editingUnchangedAtCaret`; else `applyAndPost` then `editingModeAfterPaste`.
[ ] `placeAfterPaste` in `src/Shared/Paste.fs`: `PasteAfterRequest.OneLine` arm returns `PasteAfter.EditFocus (caretAfterInsert caretUtf16 pastedUtf16 nodeUtf16)`.
[ ] `manageFocus` in `src/Client/FocusView.fs`: `Editing _` arm calls `focusEditingField preserveEditCaret model scrollBefore`.
[ ] `focusEditingField` in `src/Client/FocusView.fs`: calls `placeEditingCaret preserveEditCaret model root` on `#edit-input`.
[ ] Caller `manageFocus` in `src/Client/FocusView.fs`: invoked from `render` in `src/Client/View.fs` with `previousModel = None`.
[ ] Caller `manageFocus` in `src/Client/FocusView.fs`: invoked from `patchDOM` in `src/Client/View.fs` when `ManageFocus.shouldInvoke (Some oldModel) newModel`.
[ ] Caller `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Client/FocusView.fs`, function `manageFocus`: binds `preserveEditCaret` before the `model.mode` match.
[ ] Caller `onPaste` in `src/Client/Controller.fs`: sets `data-amb-paste="1"`, dispatches `ApplyOp (pasteNodesOp ...)`, removes the attribute.
[ ] Caller `pasteEventResetsCaret` in `src/Client/FocusView.fs`, function `placeEditingCaret`: reads `document.documentElement.getAttribute "data-amb-paste"`.
[ ] Caller `pasteNodesOp` in `src/Client/Controller.fs`, function `onPaste`: sole paste dispatch from the paste event.
[ ] Caller `pasteNodes` in `src/Client/UpdateOps.fs`, function `pasteNodesOp`: wraps with `withSiteMap`.
[ ] Caller `pasteEditingPlainText` in `src/Client/UpdatePaste.fs`: single-line arm calls `pasteEditingSingleLine`.
[ ] Caller `pasteNodesEditing` in `src/Client/UpdatePaste.fs`, function `pasteNodes`: `Editing` mode calls `pasteNodesEditing`.
[ ] `patchDOM` in `src/Client/View.fs`: no `preserveEditCaret`, `savedEditCaret`, `if false then`, or commented restore lines; ends with conditional `manageFocus` only.

### Existing tests

[ ] ``EditingCaretPreserve None means apply caret from model`` in `tests/Shared.Tests/ViewModelTests.fs`: `shouldPreserveDomCaret None` is false when editing.
[ ] ``EditingCaretPreserve false when not editing`` in `tests/Shared.Tests/ViewModelTests.fs`: preserve is false when mode is not `Editing`.
[ ] ``EditingCaretPreserve true when only sync fields change`` in `tests/Shared.Tests/ViewModelTests.fs`: same `Editing` mode ref across sync-only model change.
[ ] ``EditingCaretPreserve true when stale-empty draft becomes node text`` in `tests/Shared.Tests/ViewModelTests.fs`: `retargetEditingSelection` on stale-empty draft; preserve is true.
[ ] ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs`: new `Editing` value with caret at `pasted.Length`; `shouldPreserveDomCaret` false; `ManageFocus.shouldInvoke` true.
[ ] ``EditingCaretPreserve false when EditCaret in model changes`` in `tests/Shared.Tests/ViewModelTests.fs`: preserve false when caret index changes on the same text.
[ ] ``EditingCaretPreserve true when graph changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs`: poll-style graph stamp; preserve true.
[ ] ``EditingCaretPreserve true when selection changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs`: selection change with same `mode` reference; preserve true.
[ ] ``plain one-line paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/PasteTests.fs`: `placeAfterPaste` with `PasteAfterRequest.OneLine` returns `caret + pasted.Length`.
[ ] ``ManageFocus None means invoke`` through ``ManageFocus false when Selecting and only sync fields change`` in `tests/Shared.Tests/ViewModelTests.fs`: gate for `manageFocus` after paint.
[ ] Helper `buildFlat` in `tests/Shared.Tests/ViewModelTests.fs`: flat graph for `EditingCaretPreserve` tests.
[ ] Helper `modelWithSel` in `tests/Shared.Tests/ViewModelTests.fs`: selection for draft and focus tests.
[ ] Helper `emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs`: base models for sync and selection tests.
[ ] Helper `retargetEditingSelection` in `src/Shared/ViewModelRowState.fs`: stale-empty snapshot in the stale-empty preserve test.
[ ] Helper `Graph.setText` in `src/Shared/GraphOps.fs`: graph update in the empty-draft paste test.
[ ] Helper `singleSelection` in `src/Shared/ViewModelSelection.fs`: selection change preserve test.

### Copy-from

[ ] `placeAfterPaste` with `PasteAfterRequest.OneLine` in `src/Shared/Paste.fs`, using private `caretAfterInsert`, computes the UTF-16 index after a one-line insert (`caretUtf16 + pastedUtf16` clamped to node length).
[ ] `oneLineCaretUtf16` in `src/Client/UpdatePaste.fs`, function `oneLineCaretUtf16`: Client wrapper that calls `placeAfterPaste` for the same one-line end index during paste update.

### implement

[ ] Ticket story — `patchDOM` has no dead caret capture or restore: code matches; `src/Client/View.fs` `patchDOM` has no `savedEditCaret`, `if false then`, or commented restore.
[ ] Ticket story — one-line paste leaves the caret at the end of the pasted text on every path: code differs on the kept-caret path; when `EditingCaretPreserve.shouldPreserveDomCaret` is true and `pasteEventResetsCaret` is true, `placeEditingCaret` takes `elif pasteReset` and `scheduleStoredPasteEnd` reads `model.mode`’s `EditCaret`, which is still the pre-paste caret (same `Editing` mode reference as before the update, or stale-empty `EditCaret.Utf16Index 0`), not the end of the pasted text.
[ ] Ticket story — poll or sync does not move the caret: code matches; preserve stays true for same mode ref; `patchDOM` has no restore block; `onPaste` alone sets `data-amb-paste`.
[ ] Ticket input — no step restores a saved caret position: code differs on the kept-caret paste path; `scheduleStoredPasteEnd` schedules `storedCaretUtf16` from the model caret (same-position answer) instead of the one-line paste end.
[ ] Ticket input — `EditingCaretPreserve` doc no longer describes restoring a saved offset: code matches; module comment in `src/Shared/ViewModel.fs` describes field caret through paint and paste storing end on a new `Editing` value.
[ ] Named new test ``kept-caret paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` is absent today.
[ ] The new test should build `prev` and `next` where `shouldPreserveDomCaret (Some prev) next` is true after a one-line paste (for example same `Editing` mode reference with a pre-paste caret index, or stale-empty with `EditCaret.Utf16Index 0` while graph text holds the pasted line), with paste metrics `caretUtf16`, `pastedUtf16`, and post-paste node UTF-16 length.
[ ] The new test should assert a new Shared public function returns the UTF-16 index from `placeAfterPaste (PasteAfterRequest.OneLine (...))`, not the `EditCaret` index on `next.mode`, because Client has no test project and `scheduleStoredPasteEnd` lives in Client-only `FocusView.fs`.
[ ] The new Shared function should sit beside `placeAfterPaste` in `src/Shared/Paste.fs` and `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` (and may use `ManageFocus.shouldInvoke` only if the gate must couple to focus); `FocusView.scheduleStoredPasteEnd` should call that Shared function on the kept-caret paste path instead of reading `model.mode`’s caret.
[ ] `UpdatePaste.oneLineCaretUtf16` already calls `placeAfterPaste` when the paste stores a new `Editing` value; the remaining work wires the same end index into the preserve-true paste schedule without reintroducing any saved-position restore.