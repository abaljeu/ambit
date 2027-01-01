# Browser residency

Stage: try
Summary: The Browser starts with a small bootstrap Graph and grows from ViewModel-derived Wants: Unloaded Included Nodes, then their Children, then the grandchildren. An Unloaded Node shows a hollow-circle Bullet until its Children arrive. Every post-Event and Poll carries Changes plus the current Want.
Updated: 2027-01-01
Started: 2026-09-26
Actual: 8h 27m

**Part of:** [[plan/roadmap/epics/chapters/incremental-operations.md]]

## Notes

- Successor to [[plan/selective-client-loading/project.md]] (Stage done; prior whole-Workspace slice).
- Auto wants need no click and no command. Commands that name Nodes come later.
- File transit stays on [[plan/transport-layer/project.md]]. Parse thread home stays on [[plan/parse-thread/project.md]].
- Map: [[map.md]].
- Spec: [[spec.md]].
- Arch: [[arch.md]].
- Implementation: [07 — Expand Want and edges/Nodes package](issues/07-expand-want-and-edges-nodes-package.md), [08 — Migrate Shared wire](issues/08-migrate-shared-wire.md), [09 — Migrate Server Sync doors](issues/09-migrate-server-sync-doors.md), [10 — Migrate Browser Poll, post-Event, and Boot](issues/10-migrate-browser-poll-post-event-and-boot.md), and [11 — Migrate Bullet and Included readers](issues/11-migrate-bullet-included-and-bootstrap-wants.md) are done. [12 — Contract old Load Fetch packages](issues/12-contract-old-load-fetch-packages.md) is coded.
- 2026-10-13 — Reopened for [13 — Skip an already-applied Event](issues/13-skip-already-applied-event.md). Status `coded`. Prior finish was 2026-10-07.
- Server Find ([05 — Chart server-mode Find](issues/05-chart-server-mode-find.md)) is parked toward [[plan/online-search/project.md]] (Chapter [[plan/roadmap/epics/chapters/find-what-i-wrote.md]]).
- 2026-12-31 — Reopened (Alan): deactivate `Unloaded` on the generator side across `/search` and `BootCache.truncationGraph`, send `Node.owner` on the wire so `Want.compose` walks `zoomRoot` owners transitively to `ROOT` plus four breadth-first child levels below `Included`, page past unanswered ids across 100-id windows, start `Poll` immediately on view and Load changes, and install fill-only Want answers in every sync state. Slices: [Slices](slices.md). Active tickets: [14 — Carry each Node's child list on search replies and boot cache truncation](issues/14-carry-child-list-on-search-and-boot-cache/14-carry-child-list-on-search-and-boot-cache-ticket.md), [15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want](issues/15-walk-zoomroot-owners-and-four-levels/15-walk-zoomroot-owners-and-four-levels-ticket.md), and [16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy](issues/16-responsive-unanswered-safe-want-poll-loop/16-responsive-unanswered-safe-want-poll-loop-ticket.md).
- 2026-12-31 — 14 — Carry each Node's child list on search replies and boot cache truncation reached `try` (build, review, refactor, and doc complete).
- 2026-12-31 — 15 — Walk zoomRoot owners to ROOT and four breadth-first child levels in Want reached `try` (build, review, refactor, and doc complete).
- 2026-12-31 — 16 — Page Want past unanswered IDs, start Poll on view changes, and keep Want answers when busy reached `try` (build, review, refactor, and doc complete).
- 2027-01-01 — 13 — Skip an already-applied Event reached `try` (verified Event-id skip and Event-then-Want order, guarded monotonic `eventId` on ack/catch-up, added mixed/replay/ack tests, and recorded the invariant in [Multi-client sync](doc/current/sync-mvp.md)).
- 2027-01-01 — [04 — Retire selective hollow-click and resident-only Find assumptions](issues/04-retire-selective-hollow-click-find.md) marked `done` (all leftover `plan/selective-client-loading/` tickets cancelled and its Next ticket cleared).
- 2027-01-01 — 05 — Chart server-mode Find marked `cancelled` as superseded by Online search; Browser residency moves to Stage `try` with 13–16 awaiting verification.
