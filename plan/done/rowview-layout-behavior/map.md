# RowView / FocusView layout vs behavior

## 1. Problem

- `RowView` mixes two jobs in the same functions:
    - building the row's DOM (structure, classes, text, indicators)
    - wiring its behavior (event listeners, scroll-defer and fold-toggle timers, dispatch)
- Zoom-path sync rebuilds the breadcrumb DOM and wires its clicks in one pass.
- `FocusView.manageFocus` shares scroll-defer state with row click handlers buried inside `makeRowElement`.
- So it is hard to tell what a row looks like apart from what it does.

## 2. Solution

- Inside `RowView` and `FocusView`, separate a layout group, which builds or patches the DOM, from a behavior group, which attaches listeners and owns timers, focus, caret and scroll.
- Keep the public entry points (`makeRowElement`, `resolveRow`, `syncZoomPath`, `manageFocus`) name-stable, so the thin `View` does not change.
- Change no runtime behavior.
- The steps are in [RowView plan](plan/done/rowview-layout-behavior/plan.md).

## 3. Scope

- In scope:
    - `RowView` and `FocusView` only, after the split of `View` into those modules.
    - [02 — Verify the View split](plan/done/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md) checks that split first.
- Out of scope:
    - CommandDock, Overlays, StatusView and SearchDialogView.
    - `planPatchDOM` and the `RowPatch` vocabulary.
    - New Client DOM test infrastructure.
    - Visual or behavior changes.
