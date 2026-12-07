# Split View by concern

Stage: review
Summary: Split the old monolithic client `View` into `RowView` (row layout) and `FocusView` (focus behavior), with `View` left as a thin orchestrator. The split looks done in code; the work left is to verify it is complete and clean.
Updated: 2026-12-07
Started: 2026-12-07

## Goal

- The old monolithic `View` is split into two modules:
    - `RowView` holds row layout.
    - `FocusView` holds focus behavior.
- `View` stays as a thin orchestrator that calls them.
- [RowView / FocusView layout vs behavior](plan/rowview-layout-behavior/project.md) waits on this split before its layout steps start.

## Status

- `RowView.fs` and `FocusView.fs` are in the client build, ahead of `View.fs`.
- `View.fs` is about 180 lines, and `RowView.fs` is about 500.
- The split therefore appears largely done in code. No earlier plan file for it exists; this Project is the record.

## Decisions

Alan, 2026-12-07:

1. This Project is recorded after the fact. The work is to verify that the split is complete and clean, not to start the split from scratch.
2. Once the check passes, the RowView layout-vs-behavior Project is no longer blocked.

## Work left

- Check that `View` holds only orchestration, with no row layout or focus behavior left in it.
- Check that row layout lives in `RowView` and focus behavior lives in `FocusView`, and name anything in the wrong module.
- Record the verdict here and in the RowView Project's summary.
