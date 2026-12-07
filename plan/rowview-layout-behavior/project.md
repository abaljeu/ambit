# RowView / FocusView layout vs behavior

Stage: build
Summary: Separate layout from behavior inside RowView/FocusView; plan complete, waits on the split-view-by-concern refactor landing.
Updated: 2026-12-06
Started: 2026-12-06

## Notes

- 2026-12-06 — [01 — Caret after paste](plan/rowview-layout-behavior/issues/01-caret-after-paste/01-caret-after-paste-ticket.md) is `coded`. The layout steps stay in [RowView plan](plan/rowview-layout-behavior/plan.md). This ticket places the caret and the focus after a paste. The paste listener and the caret after paint are the behavior that plan names.
- 2026-12-07 — [02 — Verify the View split](plan/rowview-layout-behavior/issues/02-verify-view-split/02-verify-view-split-ticket.md) checks that the split of `View` into `RowView` and `FocusView` is complete, with `View` as a thin orchestrator. The plan waits on that split, and it appears done in code.
- 2026-12-07 — [03 — Remove the dead caret restore and place the caret after a paste](plan/rowview-layout-behavior/issues/03-restore-edit-caret/03-restore-edit-caret-ticket.md) deletes the switched-off caret restore in `View.patchDOM` and makes a paste leave the caret at the end of the pasted text.
