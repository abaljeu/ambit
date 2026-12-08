# RowView / FocusView layout vs behavior

Stage: build
Summary: Separate layout from behavior inside RowView/FocusView; plan complete, waits on the split-view-by-concern refactor landing.
Updated: 2026-12-08
Started: 2026-12-06

## Notes

- 2026-12-06 — [01 — Caret after paste](plan/rowview-layout-behavior/issues/01-caret-after-paste/01-caret-after-paste-ticket.md) is `coded`. The layout steps stay in [RowView plan](plan/rowview-layout-behavior/plan.md). This ticket places the caret and the focus after a paste. The paste listener and the caret after paint are the behavior that plan names.
- 2026-12-07 — [02 — Verify the View split](plan/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md) checks that the split of `View` into `RowView` and `FocusView` is complete, with `View` as a thin orchestrator. The plan waits on that split, and it appears done in code.
- 2026-12-07 — [03 — Remove the dead caret restore and place the caret after a paste](plan/rowview-layout-behavior/issues/03-restore-edit-caret/03-restore-edit-caret-ticket.md) is `refactor`. `patchDOM` has no caret capture or restore. A one-line paste stores a new Editing value at the end of the pasted text.
- 2026-12-08 — [03 — Remove the dead caret restore and place the caret after a paste](plan/rowview-layout-behavior/issues/03-restore-edit-caret/03-restore-edit-caret-ticket.md) is `coded`. The document step records the caret after a one-line paste and a poll that leaves the caret. Alan has not tried the program.
