# 03 — Remove the dead caret restore and place the caret after a paste scope

Mode: implement. This report describes present edit-caret capture in `patchDOM`, paste end indexing, `placeEditingCaret` on the kept-live-caret path, and `EditingCaretPreserve` for [03 — Remove the dead caret restore and place the caret after a paste](plan/rowview-layout-behavior/issues/03-restore-edit-caret/03-restore-edit-caret-ticket.md).

## Signatures

[ ] `patchDOM : oldModel: VM -> newModel: VM -> dispatch: (Msg -> unit) -> cache: Map<SiteId, HTMLElement> -> Map<SiteId, HTMLElement>` in `src/Client/View.fs`.

[ ] `fillMountedBlankEdit : oldModel: VM -> newModel: VM -> unit` (private) in `src/Client/View.fs`.

[ ] `EditingCaretPreserve.shouldPreserveDomCaret : previousModel: VM option -> model: VM -> bool` in `src/Shared/ViewModel.fs`.

[ ] `EditingCaretPreserve` private helpers `focusNodeText`, `sameFocus`, and `staleEmptySameFocus` in `src/Shared/ViewModel.fs`.

[ ] `ManageFocus.shouldInvoke : previousModel: VM option -> model: VM -> bool` in `src/Shared/ViewModelSelection.fs`.

[ ] `manageFocus : previousModel: VM option -> model: VM -> rowByInstanceId: Map<SiteId, HTMLElement> -> scrollBefore: Scrollports -> unit` in `src/Client/FocusView.fs`.

[ ] `placeEditingCaret : preserveEditCaret: bool -> model: VM -> root: HTMLElement -> unit` (private) in `src/Client/FocusView.fs`.

[ ] `focusEditingField : preserveEditCaret: bool -> model: VM -> scrollBefore: Scrollports -> unit` (private) in `src/Client/FocusView.fs`.

[ ] `pasteEventResetsCaret : unit -> bool`, `storedCaretUtf16 : root: HTMLElement -> caret: EditCaret -> int`, and `scheduleCaretAfterPaste : pos: int -> unit` (private) in `src/Client/FocusView.fs`.

[ ] `setEditorCaret : root: HTMLElement -> pos: int -> unit` and `getContentEditableCaretOffset : root: HTMLElement -> int` in `src/Client/JsInterop.fs`.

[ ] `placeAfterPaste : request: PasteAfterRequest -> PasteAfter` and `PasteAfterRequest.OneLine of caretUtf16: int * pastedUtf16: int * nodeUtf16: int` in `src/Shared/Paste.fs`.

[ ] `oneLineCaretUtf16 : caretUtf16: int -> pastedUtf16: int -> nodeUtf16: int -> int` (private) in `src/Client/UpdatePaste.fs`.

[ ] `editingModeAfterPaste : m: VM -> focusId: NodeId -> caretUtf16: int -> VM` and `pasteEditingSingleLine` (private) in `src/Client/UpdatePaste.fs`.

[ ] `onPaste : ev: Event -> dispatch: (Msg -> unit) -> unit` in `src/Client/Controller.fs` sets and clears `data-amb-paste` on `document.documentElement`.

[ ] `Mode.Editing of originalText: string * caret: EditCaret` and `EditCaret` variants in `src/Shared/ViewModel.fs`.

## Match sites

[ ] `patchDOM` binds `preserveEditCaret` from `EditingCaretPreserve.shouldPreserveDomCaret (Some oldModel) newModel` in `src/Client/View.fs`.

[ ] `patchDOM` binds `savedEditCaret` to `None` when `not preserveEditCaret`, else `Some (getContentEditableCaretOffset el)` on `#edit-input` in `src/Client/View.fs`.

[ ] `patchDOM` calls `fillMountedBlankEdit oldModel newModel` before focus in `src/Client/View.fs`.

[ ] `patchDOM` calls `manageFocus (Some oldModel) newModel cache' scrollBefore` when `ManageFocus.shouldInvoke (Some oldModel) newModel` in `src/Client/View.fs`.

[ ] `patchDOM` has commented `//if preserveEditCaret then` and `//if false then` above the `manageFocus` call in `src/Client/View.fs`.

[ ] `patchDOM` matches `savedEditCaret` under `if false then` and calls `setEditorCaret el pos` on `#edit-input` in `src/Client/View.fs`.

[ ] `App.fs` calls `patchDOM prev newModel dispatch elementCache` after incremental model updates in `src/Client/App.fs`.

[ ] `render` calls `manageFocus None vm cache scrollBefore` without `patchDOM` caret capture in `src/Client/View.fs`.

[ ] `manageFocus` binds `preserveEditCaret` from `EditingCaretPreserve.shouldPreserveDomCaret previousModel model` in `src/Client/FocusView.fs`.

[ ] `manageFocus` matches `Editing _` and calls `focusEditingField preserveEditCaret model scrollBefore` in `src/Client/FocusView.fs`.

[ ] `focusEditingField` calls `placeEditingCaret preserveEditCaret model root` on `#edit-input` in `src/Client/FocusView.fs`.

[ ] `placeEditingCaret` when `not preserveEditCaret` matches `model.mode` to `Editing (_, caret)`, applies `setEditorCaret` from `caret`, and when `pasteEventResetsCaret ()` calls `scheduleCaretAfterPaste (storedCaretUtf16 root caret)` in `src/Client/FocusView.fs`.

[ ] `placeEditingCaret` when `preserveEditCaret` and `pasteEventResetsCaret ()` calls `scheduleCaretAfterPaste (getContentEditableCaretOffset root)` in `src/Client/FocusView.fs`.

[ ] `storedCaretUtf16` matches `EditCaret.Utf16Index p` to `p`, `EndOfText` to `textContent.Length`, and visual-line cases to `getContentEditableCaretOffset root` in `src/Client/FocusView.fs`.

[ ] `EditingCaretPreserve.shouldPreserveDomCaret` matches `Some prev, Editing (text, _)` with `PhysicalEquality prev.mode model.mode` to `true` in `src/Shared/ViewModel.fs`.

[ ] `EditingCaretPreserve.shouldPreserveDomCaret` matches `Some prev, Editing (text, caret)` through `staleEmptySameFocus prev model text caret` to `true` in `src/Shared/ViewModel.fs`.

[ ] `staleEmptySameFocus` matches `Editing ("", _), EditCaret.Utf16Index 0` when graph node text equals new edit text and `sameFocus` in `src/Shared/ViewModel.fs`.

[ ] `pasteEditingSingleLine` computes `afterCaret` via `oneLineCaretUtf16 cursorPos firstText.Length newText.Length` and passes `afterCaret` to `editingModeAfterPaste` or `editingUnchangedAtCaret` in `src/Client/UpdatePaste.fs`.

[ ] `oneLineCaretUtf16` matches `placeAfterPaste (PasteAfterRequest.OneLine (...))` to `EditCaret.Utf16Index index` in `src/Client/UpdatePaste.fs`.

[ ] `editingModeAfterPaste` sets `mode = Editing (t, EditCaret.utf16ClampedToLength caretUtf16 t.Length)` from graph node text in `src/Client/UpdatePaste.fs`.

[ ] `onPaste` sets `data-amb-paste` to `"1"` before `dispatch (ApplyOp (... pasteNodesOp ...))` and removes the attribute after dispatch in `src/Client/Controller.fs`.

[ ] `View.patchDOM` and `FocusView.manageFocus` are the only production callers of `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Client`.

## Existing tests

[ ] ``EditingCaretPreserve None means apply caret from model`` in `tests/Shared.Tests/ViewModelTests.fs` asserts `shouldPreserveDomCaret None editing` is false.

[ ] ``EditingCaretPreserve false when not editing`` in `tests/Shared.Tests/ViewModelTests.fs` asserts preserve is false when the next model is not in `Editing` mode.

[ ] ``EditingCaretPreserve true when only sync fields change`` in `tests/Shared.Tests/ViewModelTests.fs` asserts preserve is true when `Editing` mode ref is unchanged and only `syncInfo` changes.

[ ] ``EditingCaretPreserve true when stale-empty draft becomes node text`` in `tests/Shared.Tests/ViewModelTests.fs` asserts preserve is true for empty draft retarget to node text while live caret index stayed non-zero in the model.

[ ] ``empty draft one-line paste keeps the caret at the end of the pasted text`` in `tests/Shared.Tests/ViewModelTests.fs` builds paste model transition with `EditCaret.Utf16Index pasted.Length`, asserts `shouldPreserveDomCaret` is false, `ManageFocus.shouldInvoke` is true, and model caret index equals pasted length.

[ ] ``EditingCaretPreserve false when EditCaret in model changes`` in `tests/Shared.Tests/ViewModelTests.fs` asserts preserve is false when `Utf16Index` changes inside `Editing` with new mode allocation.

[ ] ``EditingCaretPreserve true when graph changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs` asserts preserve is true when graph is replaced but `Editing` mode physical ref is unchanged (poll-style).

[ ] ``EditingCaretPreserve true when selection changes but Editing mode ref unchanged`` in `tests/Shared.Tests/ViewModelTests.fs` asserts preserve is true when `selectedNodes` changes but `Editing` mode ref is unchanged.

[ ] ``plain one-line paste leaves the caret at the end of the pasted text`` in `tests/Shared.Tests/PasteTests.fs` calls `placeAfterPaste` with `PasteAfterRequest.OneLine` and asserts `EditCaret.Utf16Index` equals insert index plus pasted length.

[ ] No test in `tests/Shared.Tests` calls `placeEditingCaret`, `patchDOM`, or `scheduleCaretAfterPaste`.

[ ] No test in `tests/Shared.Tests` asserts the `preserveEditCaret` branch schedules paste-end index instead of live DOM offset.

## Copy-from

[ ] `placeEditingCaret` when `not preserveEditCaret` and `pasteEventResetsCaret ()` already calls `scheduleCaretAfterPaste (storedCaretUtf16 root caret)` from model `EditCaret` in `src/Client/FocusView.fs`.

[ ] `oneLineCaretUtf16` in `src/Client/UpdatePaste.fs` delegates end-of-paste index to `placeAfterPaste` in `src/Shared/Paste.fs` via `PasteAfterRequest.OneLine`.

[ ] `caretAfterInsert` in `src/Shared/Paste.fs` computes UTF-16 index `caretUtf16 + pastedUtf16` clamped to node length for one-line paste placement.

[ ] `editingModeAfterPaste` in `src/Client/UpdatePaste.fs` stores that index in `Editing (_, EditCaret.utf16ClampedToLength caretUtf16 t.Length)` after graph apply.

## implement

[ ] [03 — Remove the dead caret restore and place the caret after a paste](plan/rowview-layout-behavior/issues/03-restore-edit-caret/03-restore-edit-caret-ticket.md) claims `patchDOM` has no `preserveEditCaret` capture, no `savedEditCaret`, no `if false then` restore, and no commented `//if preserveEditCaret then` or `//if false then`; present `patchDOM` still has all of those.

[ ] The ticket claims no step restores a saved caret position; present `patchDOM` still captures `savedEditCaret` and retains a disabled restore block that would call `setEditorCaret` with that offset.

[ ] The ticket claims a paste schedules the end of the pasted text on the kept-live-caret path in `placeEditingCaret`; present code calls `scheduleCaretAfterPaste (getContentEditableCaretOffset root)` when `preserveEditCaret` and `pasteEventResetsCaret ()`.

[ ] The ticket claims the `EditingCaretPreserve.shouldPreserveDomCaret` doc comment must drop restore-saved-offset wording while `FocusView` keeps calling it; present module doc describes keeping the live `#edit-input` caret during same `Editing` mode ref and stale-empty retarget, and `patchDOM` comments still describe capture and restore before paint.

[ ] The ticket story for poll or sync during edit expects the caret to stay put via `shouldPreserveDomCaret` true without DOM restore from `patchDOM`; present Shared tests already cover that gate, and removing `savedEditCaret` restore aligns `patchDOM` with that contract.

[ ] The ticket names no new test in an Outputs section.

[ ] Implement can extend ``empty draft one-line paste keeps the caret at the end of the pasted text`` at the public seam `EditingCaretPreserve.shouldPreserveDomCaret` and `ManageFocus.shouldInvoke` when a follow-on test adds a kept-live-caret plus paste model pair; no such assertion exists today.

[ ] Implement can add a Shared test on `placeAfterPaste` / `oneLineCaretUtf16` mirrors for paste-end index when the ticket later names one; Client-only `placeEditingCaret` behavior has no Shared caller seam unless exposed or mirrored.