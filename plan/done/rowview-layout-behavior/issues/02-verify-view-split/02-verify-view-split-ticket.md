# 02 — Verify the View split
**Status**: done
One job: Confirm that the split of the old monolithic client `View` is complete and clean. `RowView` holds row layout, `FocusView` holds focus behavior, and `View` is only a thin orchestrator. The layout steps in [RowView plan](plan/done/rowview-layout-behavior/plan.md) wait on this split. Write the ticket per [[plan/context/ticket-rules.md]].

## Stories

- As a developer, I open `View`, and it only arranges the views and passes data to them, with no row layout and no focus behavior of its own.
- As a developer, I look for row layout, and I find it in `RowView`.
- As a developer, I look for focus behavior, and I find it in `FocusView`.

Type: refactoring
Blockers: none

## Inputs

### Working

[x] `src/Client/RowView.fs` and `src/Client/FocusView.fs` are in the client build, ahead of `src/Client/View.fs`.
[x] `View.fs` is about 180 lines, and `RowView.fs` is about 500. The split appears largely done in code, so this ticket checks it rather than starting it.
[x] Whether `View.fs` still holds any row layout or focus behavior.
[x] Whether `RowView.fs` holds any focus behavior, or `FocusView.fs` holds any row layout.

## Do not load

[ ] Closed: the layout-versus-behavior steps in `plan/rowview-layout-behavior/plan.md`. Those come after this ticket.
[ ] Closed: paste behavior, which [01 — Caret after paste](plan/done/rowview-layout-behavior/issues/01-caret-after-paste/01-caret-after-paste-ticket.md) covers.
