# 06 — The actor re-runs on a node that has children
**Status**: cancelled
One job: Cancelled by the 2026-12-17 survey decision changing re-run behavior from append to replace, which public `ExprRun.materialise` already provides in [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md).

Type: coding
Blockers: 03 — The actor builds children from stdout

## Reason for cancellation

- Decision (Alan, 2026-12-17, recorded in [spec](../spec.md)): Run replaces the start node's existing children on process exit instead of appending after existing children.
- Because `ExprRun.materialise` in `src/Shared/ExprRun.fs` already emits `Op.Replace` replacing existing children, re-run child replacement is covered directly by 03 — The actor builds children from stdout with no separate append ticket.
