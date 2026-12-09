# RowView / FocusView layout vs behavior architecture

Spec: [[spec.md]]

Marks: [x] exists today. [ ] required. [o] obsolescent.

## 1. Bounds

In scope: `RowView` and `FocusView` after the split of `View` into those modules, with a `Layout` group and a `Behavior` group nested inside them.

Out of scope: CommandDock, Overlays, StatusView, and SearchDialogView; the `planPatchDOM` and `RowPatch` vocabulary; new Client DOM tests; visual or behavior changes.

## 2. Types

This change adds no record or union. The groups use these existing types:

```fsharp
// [x] src/Shared/ViewModelDomPlan.fs
type RowPatch =
    | SetClassName of newClass: string
    | SetText of newText: string
    | SetTextClasses of classes: CssClasses
    | SetFoldArrow of arrow: string
    | SetNodeName of name: string
    | SetFileIndicator of text: string * title: string option

type RowMutation =
    | RemoveRow of instId: SiteId
    | CreateRow of instId: SiteId
    | RecreateRow of instId: SiteId
    | PatchRow of instId: SiteId * patches: RowPatch list
```

```fsharp
// [x] src/Shared/ViewModelChildrenIndicator.fs
type RowChildrenIndicator =
    | FoldChevron
    | SolidCircle
    | HollowCircle
    | SlashedHollowCircle
```

```fsharp
// [x] src/Client/JsInterop.fs
type Scrollports =
    { docTop: float
      docLeft: float
      winX: float
      winY: float }
```

`VM`, `SiteMap`, `SiteEntry`, `SiteId`, `NodeId`, and `Msg` stay as they are.

## 3. Interfaces

### Row layout

- [x] `computeDepth : SiteMap -> SiteEntry -> int` — Depth of the entry in the site map. The root's children are at depth 0.
- [x] `rebuildZoomPath : VM -> HTMLElement -> HTMLElement option` — Rebuilds zoom-path structure and text only. The path is hidden when it has fewer than two ids. The result is the element when the path is shown.
- [x] `firstRowAnchor : HTMLElement -> Browser.Types.Node` — The first row node after the zoom path, or the first child when there is no path.
- [x] `applyRowPatches : HTMLElement -> RowPatch list -> unit` — Updates classes, text, and indicators on an existing row. This function is appearance-only.
- [x] `buildRowElement : VM -> int -> SiteEntry -> HTMLElement * HTMLElement * HTMLElement * bool * RowChildrenIndicator` — Builds the row tree: classes, indents, fold or leaf glyph, text, name, file indicator, and cancel control. It builds structure and content only. The result is the row, the text div, the bullet, whether the row uses a fold chevron, and the children indicator.

`RowView` re-exports `computeDepth` and `firstRowAnchor` at the module top level.

### Row behavior

- [x] `deferSelectionScroll : bool` — A mutable flag. When it is true, `scrollFocusedRow` waits 400 milliseconds before it scrolls.
- [x] `cancelPendingSelectionScroll : unit -> unit` — Clears a scheduled selection scroll.
- [x] `scrollFocusedRow : HTMLElement -> unit` — Scrolls the focused row into view at once, or after the 400 millisecond defer when the flag is set.
- [x] `wireZoomPath : (Msg -> unit) -> NodeId list -> HTMLElement -> unit` — Attaches click listeners on zoom-path segments that are not the current segment.
- [x] `wireRow : VM -> (Msg -> unit) -> SiteEntry -> HTMLElement -> HTMLElement -> bool -> RowChildrenIndicator -> unit` — Attaches fold, edit, or selecting listeners on a layout-built row, and writes scroll-defer flags. The fold-toggle timer stays private to this group. The fold-toggle defer and the double-tap scroll defer both use 400 milliseconds.
- [x] `wireCancelControl : (Msg -> unit) -> NodeId -> HTMLElement -> unit` — Attaches the cancel-control listeners on the row.

`RowView` re-exports `cancelPendingSelectionScroll` and `scrollFocusedRow` at the module top level.

### Zoom-path compose

- [x] `syncZoomPath : VM -> (Msg -> unit) -> HTMLElement -> HTMLElement option` — Rebuilds the zoom-path DOM, then attaches segment clicks. `View` calls this name.

### Row compose

- [x] `makeRowElement : VM -> (Msg -> unit) -> int -> SiteEntry -> HTMLElement` — Builds the row with Row layout, then wires listeners with Row behavior. `View` and Row resolve call this name.

### Row resolve

- [x] `resolveRow : VM -> (Msg -> unit) -> int -> SiteEntry -> SiteId -> Map<SiteId, RowMutation> -> Map<SiteId, HTMLElement> -> HTMLElement * Map<SiteId, HTMLElement>` — A `RecreateRow`, a `CreateRow`, or a missing cache entry calls `makeRowElement`, so listeners are attached on a fresh tree. A `PatchRow` calls `applyRowPatches` only, so listeners stay as they were.

### Focus after paint

- [x] `manageFocus : VM option -> VM -> Map<SiteId, HTMLElement> -> Scrollports -> unit`
    - Applies focus, caret, and scroll after paint. `previousModel` is `None` on a full render.
    - In `Editing`, this function cancels a pending selection scroll, clears `deferSelectionScroll`, places the caret, restores the captured scroll, and scrolls the edit field.
    - In `Selecting`, it focuses the hidden input. When the focused site changes, or on a full render, it calls `scrollFocusedRow`.
    - Overlay modes leave focus to the overlay renderers.
    - This owner uses Row behavior for `cancelPendingSelectionScroll`, `deferSelectionScroll`, and `scrollFocusedRow`. `FocusView` opens `RowView.Behavior` for that surface.

### View orchestration

- [x] `render : VM -> (Msg -> unit) -> Map<SiteId, HTMLElement>` — Rebuilds every visible row from scratch, then calls `manageFocus`.
- [x] `patchDOM : VM -> VM -> (Msg -> unit) -> Map<SiteId, HTMLElement> -> Map<SiteId, HTMLElement>` — Applies the existing mutation plan, then calls `manageFocus` when `ManageFocus.shouldInvoke` is true.

Both functions call `syncZoomPath`, `computeDepth`, `makeRowElement` or `resolveRow`, and `firstRowAnchor` by those names. `View` stays a thin orchestrator.

## 4. Flow paths

1. Full render:

```
View orchestration.render
  Zoom-path compose.syncZoomPath
    Row layout.rebuildZoomPath
    Row behavior.wireZoomPath
  Row layout.computeDepth
  Row compose.makeRowElement
    Row layout.buildRowElement
    Row behavior.wireRow
    Row behavior.wireCancelControl
  Focus after paint.manageFocus
```

2. Incremental patch:

```
View orchestration.patchDOM
  Zoom-path compose.syncZoomPath
  Row layout.computeDepth
  Row resolve.resolveRow
    RecreateRow or CreateRow -> Row compose.makeRowElement
    PatchRow                 -> Row layout.applyRowPatches
  Focus after paint.manageFocus
```

3. Selecting navigation scroll:

```
Focus after paint.manageFocus
  Row behavior.scrollFocusedRow
```

4. Edit focus:

```
Focus after paint.manageFocus
  Row behavior.cancelPendingSelectionScroll
```

## 5. Module map

- [x] Row layout. File: `src/Client/RowView.fs`, nested module `Layout`. Functions: `computeDepth`, `rebuildZoomPath`, `firstRowAnchor`, `applyRowPatches`, `buildRowElement`. Uses: none of the other owners.
- [x] Row behavior. File: `src/Client/RowView.fs`, nested module `Behavior`. Functions: `wireRow`, `wireCancelControl`, `wireZoomPath`, `scrollFocusedRow`, `cancelPendingSelectionScroll`, and the `deferSelectionScroll` flag. The 400 millisecond defer constant and the fold-toggle timer live here. Uses: none of the other owners.
- [x] Zoom-path compose. File: `src/Client/RowView.fs`, function `syncZoomPath`. Uses: Row layout, Row behavior.
- [x] Row compose. File: `src/Client/RowView.fs`, function `makeRowElement`. Uses: Row layout, Row behavior.
- [x] Row resolve. File: `src/Client/RowView.fs`, function `resolveRow`. Uses: Row compose, Row layout.
- [x] Focus after paint. File: `src/Client/FocusView.fs`, function `manageFocus`. Uses: Row behavior.
- [x] View orchestration. File: `src/Client/View.fs`, functions `render` and `patchDOM`. Uses: Zoom-path compose, Row compose, Row resolve, Row layout, Focus after paint.

## 6. Seams

- [x] View orchestration and Row resolve. Shared tests of `planPatchDOM` cover when a row is created, recreated, or patched.
- [x] Row layout and the Shared presentation helpers. Shared tests of `rowChildrenIndicator` and the ownership and sync classes cover what a row shows.
- [x] Focus after paint and Row behavior. Shared tests of `ManageFocus.shouldInvoke` and `EditingCaretPreserve.shouldPreserveDomCaret` cover when focus and caret run. Client build and a manual smoke check cover scroll defer, fold, and double-tap in the browser.

## 7. Slicing strategy

`module-build`. The `Layout` and `Behavior` groups sit inside the existing modules, and the compose entry points stay name-stable. The step order is in [[plan.md]].

## 8. Open questions

- Whether to split `Layout` and `Behavior` into sibling files later. The default is to leave them nested.
- Whether to add Shared helpers that decide which listeners a row mode needs, so those decisions can be unit-tested. The default is to leave that out of this pass.

The nested group names are `Layout` and `Behavior`.
