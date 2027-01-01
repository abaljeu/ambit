# Browser residency

Labels: wayfinder:map

## 1. Destination

A person opens the Browser on a Graph that is already large on the Server. The Browser starts with a small Zoom-scoped bootstrap Graph, not the whole Server Graph. It grows by auto wants that the Browser computes from its ViewModel. One Want lists Unloaded Included Nodes, then their Unloaded Children, then the Unloaded grandchildren. Fold stops the Included walk. Those two ranks still include Children of folded Nodes. After an answer is installed, the Browser computes the Want again. An Unloaded Node shows a hollow-circle Bullet until those Children arrive. Auto wants need no click and no command. When Find picks a hit that is not Resident, later work may Fetch those Nodes before navigate (see tickets). Post-Event and Poll carry Changes plus the current Want. Commands that name Nodes come later and are not required for this destination.

Bootstrap is a small visible-closure, not a complete Workspace: Children of reserved Nodes ROOT, TRASH, Workspaces Node, and SYSTEM, plus the ancestor path to the Zoom root and the Zoom root's Children. The saved Zoom only frames initial State; it does not tell the Server what Fold-aware Included means. Fold restore remains Browser session state. After restore, `Want.compose` computes the Want list from the ViewModel and the Browser sends it. Auto wants ride every post-Event and Poll with Changes. The Server answers with child edges (`Graph.childMap`) and the Nodes those edges point at. Hollow-circle presentation stays Unloaded (absent `childMap` key) or Unparsed as today. Find defaults to residence only; a Server-mode Find is postponed on this map.

## 2. Notes

1. **Skills** — [[.agents/skills/wayfinder/SKILL.md]], [[.agents/skills/grilling/SKILL.md]], [[.agents/skills/domain-modeling/SKILL.md]], [[.agents/skills/research/SKILL.md]]. Use [[.agents/skills/implement-fsharp-feature/SKILL.md]] only after the way is clear.
2. **Part of** — [[plan/roadmap/epics/chapters/incremental-operations.md]].
3. **Successor** — This Project succeeds [[plan/selective-client-loading/project.md]] (Stage done; prior whole-Workspace slice).
4. **Vocabulary** — Prefer CONTEXT terms Resident, Unloaded, Included, Fetch, Load, Poll, Change, and `childMap`.
5. **Silent residency growth** — Auto wants ride post-Event and Poll with Changes. The Server answers with edges plus Nodes. Auto growth is not the user-facing Load command. Do not un-wire hollow-circle → Load if present; hollow-click Load may remain, but the auto path does not require a click or a command.
6. **Want** — A Want names Nodes whose Children are desired. The answer returns child edges (`Graph.childMap`) and the Nodes those edges point at — no dangling edges. An absent `childMap` key is Unloaded. This matches the childMap redesign.
7. **Want computation (ongoing)** — `Want.compose` returns Unloaded Included Nodes, then their Unloaded Children, then the Unloaded grandchildren. Fold bounds the Included walk and does not drop those two ranks. After an answer is installed, the Browser computes the Want again. Reserved Nodes and the Zoom framing path are not an ongoing tier.
8. **Hollow circle** — Unloaded (absent `childMap`) or Unparsed as today. No new per-Node loading Status.
9. **Find** — Default searches residence only. A later ticket on this map redesigns a Server mode that asks the Server and the Browser receives found Nodes.
10. **Explicit Load** — The Load command remains, but its Fetch stage uses the same edges-plus-Nodes answer as Poll and post-Event. The legacy `packages` API is removed; there is no dual-run or compatibility path.
11. **Parse thread** — How Parse consumes Browser wants is out of scope. Pointer: [[plan/parse-thread/project.md]].
12. **File transit** — Out of scope. Pointer: [[plan/transport-layer/project.md]].
13. **Selective leftovers** — [28 — Make hollow-circle clicks invoke Load](plan/selective-client-loading/issues/28-make-hollow-circle-clicks-invoke-load.md) and [29 — Validate two-phase state loading exploration](plan/selective-client-loading/issues/29-validate-two-phase-state-loading.md) are cancelled against this destination. [24 — Keep navigation and Find resident-only](plan/selective-client-loading/issues/24-keep-navigation-and-find-resident-only.md), [27 — Document delivered selective-loading baseline](plan/selective-client-loading/issues/27-document-delivered-selective-loading-baseline.md), [30 — Ledger reuse on already-synced Load](plan/selective-client-loading/issues/30-ledger-reuse-on-already-synced-load.md), [31 — Skip workspace-inventory when Unloaded](plan/selective-client-loading/issues/31-skip-workspace-inventory-when-unloaded.md), and [32 — Defer or narrow path-sync ledger waterfall after push](plan/selective-client-loading/issues/32-defer-path-sync-ledger-waterfall.md) are cancelled or retargeted from that done Project. Pointers live on [04 — Retire selective hollow-click and resident-only Find assumptions](issues/04-retire-selective-hollow-click-find.md).

## 3. Decisions so far

1. **[01 — Lock Sync want + edges/Nodes package shape](issues/01-lock-sync-want-package-shape.md)** — Current-version-only wire: required `want` request field; `nodes` plus `childMap` answer; `ApiVersion.current = 13`; no interoperation between versions.
2. **[02 — Lock bootstrap visible-closure set](issues/02-lock-bootstrap-visible-closure.md)** — Initial `/state` uses saved Zoom only for a small base Graph. After local Fold restore, the Browser computes and sends the ViewModel-derived Want list; the Server does not derive Included.
3. **[03 — Lock ongoing want priority and when wants are attached](issues/03-lock-ongoing-want-priority.md)** — Every Poll and post-Event carries the current `Want.compose` result, including `[]`. The list is Unloaded Included Nodes, then their Unloaded Children, then the Unloaded grandchildren. Recompute after each install. Repeated Wants are allowed.
4. **[06 — Dual-run vs migrate explicit Load Fetch](issues/06-dual-run-vs-migrate-explicit-load.md)** — No dual-run: explicit Load Fetch uses the edges-plus-Nodes answer and the legacy `packages` API is removed.
5. **No throttle** — Expect only a few wants at a time; no batching or backpressure design.
6. **Same wants** — App and Browser use the same wants.
7. **2026-12-31 reopen** — Event replay transfers Children added after creation. `Unloaded` stays deactivated on the generator side (`/search` replies and `BootCache.truncationGraph` carry `childMap`). `Node` JSON carries `owner` so `Want.compose` walks `zoomRoot` owners transitively to `ROOT`, plus four breadth-first child levels below `Included`. Successive 100-id windows page past unanswered ids and reset on non-Notice Server Events. View and Load transitions start `Poll` immediately when `currentWant` is non-empty, and fill-only Want answers install in every sync state. Sequence: [Slices](slices.md).

## 4. Not yet specified

1. **[05 — Chart server-mode Find](issues/05-chart-server-mode-find.md)** — Server Find and Fetch-before-navigate remain postponed. They do not gate the current residence-only Find path or residency migration tickets.

## 5. Out of scope

1. **Parse thread design** — How Parse consumes Browser wants. Pointer: [[plan/parse-thread/project.md]].
2. **File transit Actor** — Workspace Upload, Download, and ledger or inventory Load-path work. Pointer: [[plan/transport-layer/project.md]].
3. **Document partition** — Document-scoped Server residency and partition membership.
4. **Cache leases** — Server or Browser interest leases.
5. **LRU** — Eviction by recency.
6. **IndexedDB** — Browser persistence of a resident snapshot.
7. **Server eviction** — Removing Nodes from the Server Graph cache.
8. **Commands that name Nodes** — User-facing commands that request named Nodes. They come later and are not required for this destination.
9. **Whole-Workspace bootstrap** — Complete Workspace residency at first paint. Superseded by Zoom-scoped visible-closure.
