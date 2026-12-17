# View

Category: Capability

See Also:

[Browser](browser.md)
[Workspace graph](graph.md)
[Gambol.Client](gambol-client.md)
[Gambol.Shared](gambol-shared.md)

The Browser view layer is the site tree, the selection span, and line rendering.

## Site

[x] Conceptual type: sitenode.
[x] A sitenode holds a node and an occurrence scope.
[x] Opened means the view includes children.
[x] Children: a nodeview list.
[x] Root: a sitenode. Selection: a nodeview plus a span.
[x] Site model lives in `src/Shared/ViewModel.fs`.

## Lines

[x] `viewroot` yields a nodeview and a trace.
[x] Lines are editable, capture keys, and recurse through sitenodes while they respect fold state.
[x] Line updates are incremental on site-node replace, remove, and insert.
[x] Line rendering lives in `src/Client/View.fs`.

## Caret

[x] `patchDOM` in `src/Client/View.fs` captures scroll, applies the row mutations, calls `fillMountedBlankEdit`, and calls `manageFocus` when `ManageFocus.shouldInvoke` is true.
[x] A one-line paste stores a new Editing value at the end of the pasted text. `placeEditingCaret` in `src/Client/FocusView.fs` writes that stored index. When the paste event resets the caret, `scheduleCaretAfterPaste` writes that same index again.
[x] A poll or sync that keeps the same Editing value leaves the live caret. `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` is true, and `ManageFocus.shouldInvoke` is false.
[x] A one-second pause post stores a new `Editing` value with the same focus and the same `EditCaret`. `EditingCaretPreserve.shouldPreserveDomCaret` in `src/Shared/ViewModel.fs` is true for that pair.
[x] `FocusView.placeEditingCaret` in `src/Client/FocusView.fs` leaves the field caret when `shouldPreserveDomCaret` is true and `#edit-input` already has focus.
[x] `Layout.applyRowPatches` in `src/Client/RowView.fs` leaves `#edit-input` text in place when that text is already the live text.
[x] An outline-edge arrow stores a new `EditCaret` on the same `Editing` text. `EditingCaretPreserve.sameCaretSameFocus` in `src/Shared/ViewModel.fs` is false for that pair. `FocusView.placeEditingCaret` in `src/Client/FocusView.fs` writes `EditCaret.Utf16Index` at that index and writes `EditCaret.EndOfText` at the end of the cell text.
