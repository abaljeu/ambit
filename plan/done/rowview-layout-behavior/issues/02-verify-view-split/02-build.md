# 02 — Verify the View split build

Check: fail: `patchDOM` in `src/Client/View.fs` still captures the live edit caret and contains a disabled restore through `setEditorCaret`.

## 1. Stories

### 1. View only arranges the views

[x] `render` and `patchDOM` in `src/Client/View.fs` arrange the document. They remove stale rows, call `syncZoomPath`, `makeRowElement`, and `resolveRow` in `src/Client/RowView.fs`, keep preorder with `firstRowAnchor`, then call `manageFocus` in `src/Client/FocusView.fs` and `renderSyncChrome`.
[x] Row layout lives in `Layout` in `src/Client/RowView.fs`. `View` places whole row elements.
[x] `patchDOM` captures the live `#edit-input` caret with `getContentEditableCaretOffset` and has a disabled `setEditorCaret` restore.
[x] `fillMountedBlankEdit` in `src/Client/View.fs` writes recovered Node text into a mounted blank `#edit-input`.

### 2. Row layout is in RowView

[x] `Layout.buildRowElement`, `Layout.applyRowPatches`, and `Layout.rebuildZoomPath` in `src/Client/RowView.fs` build and patch the row and zoom-path DOM.

### 3. Focus behavior is in FocusView

[x] `manageFocus`, `focusEditingField`, and `placeEditingCaret` in `src/Client/FocusView.fs` place focus and the caret after paint.
[x] `scrollFocusedRow`, `cancelPendingSelectionScroll`, and `deferSelectionScroll` live in `Behavior` in `src/Client/RowView.fs`. `manageFocus` in `src/Client/FocusView.fs` uses them for post-paint selection scroll.

## 2. Check

[x] The stories and the open Working lines were checked against `src/Client/View.fs`, `src/Client/RowView.fs`, and `src/Client/FocusView.fs`.
[x] The ticket names no test command. `dotnet` is unavailable on this box, so the client build was not run.
