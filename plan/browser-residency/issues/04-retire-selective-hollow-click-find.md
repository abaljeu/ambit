# 04 — Retire selective hollow-click and resident-only Find assumptions

**Type:** task
**Status:** done
**Blocked by:** None

## 1. Question

Record the retirement of leftover [selective client loading](plan/selective-client-loading/project.md) tickets against the [browser-residency](plan/browser-residency/map.md) destination, and confirm no useful bit still lives as active work under that done Project.

Required pointers:

1. **Cancel against the new destination** — [28 — Make hollow-circle clicks invoke Load](plan/selective-client-loading/issues/28-make-hollow-circle-clicks-invoke-load.md) and [29 — Validate two-phase state loading exploration](plan/selective-client-loading/issues/29-validate-two-phase-state-loading.md). Auto wants do not require hollow-click Load. Do not un-wire hollow-circle → Load if present.
2. **Retarget or cancel with a pointer** — [24 — Keep navigation and Find resident-only](plan/selective-client-loading/issues/24-keep-navigation-and-find-resident-only.md) useful bits: residence-only Find stays the default until [05 — Chart server-mode Find](05-chart-server-mode-find.md); auto wants, not Zoom, grow residency ([03 — Lock ongoing want priority and when wants are attached](03-lock-ongoing-want-priority.md)). [27 — Document delivered selective-loading baseline](plan/selective-client-loading/issues/27-document-delivered-selective-loading-baseline.md) must not promote the complete-Workspace baseline as current; later docs wait on this map.
3. **File transit, not this map** — [30 — Ledger reuse on already-synced Load](plan/selective-client-loading/issues/30-ledger-reuse-on-already-synced-load.md), [31 — Skip workspace-inventory when Unloaded](plan/selective-client-loading/issues/31-skip-workspace-inventory-when-unloaded.md), and [32 — Defer or narrow path-sync ledger waterfall after push](plan/selective-client-loading/issues/32-defer-path-sync-ledger-waterfall.md) point at [[plan/transport-layer/project.md]].

## Comments

- 2027-01-01 — Closed `done`. All seven named leftover tickets (`24`, `27`, `28`, `29`, `30`, `31`, `32`) were cancelled on 2026-09-26 with the required pointers. Also cancelled the five remaining legacy open tickets (`20`–`22`, `25`–`26`) in `plan/selective-client-loading/` and cleared its Next ticket in [Projects overview](plan/index.md).
