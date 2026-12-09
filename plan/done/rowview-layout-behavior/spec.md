# RowView / FocusView layout vs behavior

Map: [[map.md]]

## 1. User stories

1. **Stable appearance** — As an outliner, I want each row and the zoom path to look as they do today, so that the layout and behavior split leaves the outline looking the same.
2. **Stable behavior** — As an outliner, I want every current row action to work as it does today, so that runtime behavior stays the same.
3. **Appearance-only patches** — As a developer, I want a `PatchRow` to update only classes, text, and indicators on the existing element, so that listeners stay as they were attached.
4. **Recreate refreshes listeners** — As a developer, I want a `RecreateRow` or a new row to build the element tree and then attach listeners, so that a refresh of behavior goes through create or recreate.
5. **Identical defer timings** — As an outliner, I want the double-tap scroll defer and the fold-toggle defer to stay 400 milliseconds, so that those two timings stay identical.
6. **Thin View** — As a developer, I want `View` to keep calling the same compose entry points, so that it stays a thin orchestrator of rows, the zoom path, and focus.
7. **Layout group** — As a developer, I want a `Layout` group inside `RowView` that builds or patches DOM structure, classes, text, and indicators, so that I can see what a row looks like in one place.
8. **Behavior group** — As a developer, I want a `Behavior` group inside `RowView` that attaches listeners and owns the scroll-defer and fold-toggle timers, so that I can see what a row does in one place.
9. **Focus home** — As a developer, I want `FocusView.manageFocus` to stay the post-paint focus, caret, and scroll surface, and to use the `Behavior` group's scroll-defer functions, so that focus work has one owner.
10. **Name-stable compose** — As a developer, I want `makeRowElement`, `resolveRow`, `syncZoomPath`, `manageFocus`, and the scroll helpers to keep those names, so that `View` and `FocusView` call sites stay stable.
