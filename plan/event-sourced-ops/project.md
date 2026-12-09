# Event-sourced ops

Stage: build
Summary: Give one semantic standard for how an Actor's Change enters a Graph so every Actor uses the same path and concurrent work merges instead of being refused.
Updated: 2026-09-29

Start at [[overview.md]] — objective and semantic means. Then [[architecture.md]] — roles, the life of a Change, the two channels.

Implementation issues (dependency order): [[issues/01-shared-success-envelope-expand.md]] through [[issues/14-drop-replace-index-wire-migration.md]], except [01 — Generalized Server Actor produce path](plan/core-creation/issues/01-generalized-server-actor-produce-path.md). Parse remains [[issues/08-parse-file-realignment-tracer.md]]. Advisory soft-lock behavior and Browser job access remain [[issues/09-job-identity-with-advisory-soft-lock.md]]. Core pool machinery is [[plan/core-creation/issues/02-core-actor-pool.md]]. Done wire slices: [[issues/13-migrate-producers-full-list-replace-wire.md]], [[issues/14-drop-replace-index-wire-migration.md]]. Draft and quiz history: [[to-tickets-draft.md]]. Live tickets: [16 — Fix pending+merged-events: undo-then-apply instead of DataOutdated reload](issues/16-fix-pending-merged-events-undo-then-apply.md) — Type `bug-fixing`, Status `defined`. [17 — Instrument apply-error → DataOutdated with op type and mismatch reason](issues/17-instrument-apply-error-dataoutdated.md) — Type `bug-fixing`, Status `defined` (diagnostics only). Related consume tickets (other Project): [01 — Poll/sync recoverable mismatch: undo all pending, then apply Server merge](plan/done/split-node-trace/issues/01-poll-sync-cas-undo-all-pending-apply-merge.md) — Type `coding`, Status `done`. [02 — Poll/sync leftover pending: re-apply for visibility](plan/done/split-node-trace/issues/02-poll-sync-leftover-pending-reapply.md) — Type `coding`, Status `done`. Both sit on [Split-node origin TRACE](plan/done/split-node-trace/project.md).

Details, by topic:

- [[details/vocabulary.md]] — locked terms, and the words this project refuses
- [[details/merge-invariant.md]] — critical information, amendment order, single owner
- [[details/conflict-resolution.md]] — the conflict kinds and what merge does with each
- [[details/replace-amendment.md]] — full-list Replace shape, three-way resolve, acceptBoth algorithm
- [[details/client-consume.md]] — rewind and replay, baseline, leftover pending
- [[details/messaging.md]] — post against poll, success against Reject, History
- [[details/completing-ops.md]] — Server fill-in and its timing
- [[details/soft-lock.md]] — the advisory subtree reservation
- [[details/actors-and-jobs.md]] — long-running jobs, shell commands, launch and cancel
- [[details/undo.md]] — what Undo inverts, and the retained open question
- [[details/relation-to-relaxed-concurrency.md]] — build-upon layer on this project; what stays, what was superseded
- [[plan/relaxed-concurrency/map.md]] — verified knowns, audit docs, shared rejections, frontier D–F
- [[details/permanent-history-and-genesis.md]] — permanent log, server-restart stale-client flaw, derivable genesis
- [[details/as-implemented-facts.md]] — today's behavior, including behavior to beat
- [[details/open-questions.md]] — accepted, proposed, open, parked
- [[details/decision-log.md]] — how each point was reached, and what was superseded

Build-upon layer: [[plan/relaxed-concurrency/]] — verified facts, shared rejections, frontier D–F on this foundation ([[plan/relaxed-concurrency/map.md]]). Implementation and standard live here.
