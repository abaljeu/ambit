# Client never fails on server data

Stage: slicing
Summary: The Browser takes in every Event and answer that the Server sends, and never asks the user to reload because of server data.
Updated: 2026-12-12
Started: 2026-10-29

## Notes

- 2026-10-29 — Opened by Alan. Source statement: [140 — Client never fails on server data](../core-refinement/issues/140-client-never-fails-on-server-data.md). That ticket stays in core-refinement as the original statement; this Project does its work.
- 2026-10-29 — Alan agreed the points in [[plan/client-never-fails/map.md]] one at a time in chat. Alan added Notices as the first case: with no pending changes, the Browser accepts each Notice and never blocks on it. Evidence: [[plan/client-never-fails/reports/notice-trip-findings.md]].
- 2026-10-29 — Alan answered the open questions on the draft PR. The map and the spec hold the answers. A post reply applies Notices. The placeholder is drawn in color #444444. A merge in progress ignores the reply, posts the rest, and waits for a clean merge (rule for now). An edit posts after a one-second typing pause. A Poll that removes the edited Node ends edit mode. The Server writes the Event first, then the Graph, so the Browser needs no handling for an event id with no Events.
- 2026-10-29 — Alan: remove Loaded and Unloaded. Each state return for a NodeId includes both its Header and its child list. Resident and Absent keep their glossary meaning; an Absent child is the placeholder. Findings: [[plan/client-never-fails/reports/remove-loaded-findings.md]].
- 2026-10-29 — Alan: cost accepted. Poll and child-id lists have no width limit. Parse holds the safety valve for size. The Load refusal `LoadRefuse.MultiWorkspace` stays; it is not residency Poll.
- 2026-10-29 — Alan confirmed the answer to the child-id cost question from PR #471: we don't care. A collapsed row sending every child id is acceptable, even when a large File Node sends thousands. Startup sending one level more than today is also acceptable. This closes that open item, and no code changes.
- 2026-10-29 — Arch written: [[plan/client-never-fails/arch.md]]. Story paths and the slicing strategy follow Alan's seven steps, from Notices through the reload prompt. Direction: `tracer-cut`.
- 2026-10-29 — Alan: the placeholder comes before the child-list step. Order: Notices, Event then Graph, placeholder, child list on each Node, Absent fetch, protocol then the one-second typing pause, reload prompt last.
- 2026-10-29 — Slicing revised. `ChildrenStatus` stays. The Server-sends-child-list ticket is 06 — Server sends each Node with its child list. `includeWorkspace` is one ticket, 07 — Delete includeWorkspace, blocked by 16 — Poll for nearby Absent Nodes. Ticket `Status` stays empty. The worker sets the stage when it starts that stage. Scope facts sit in each ticket.
- Alan 2026-11-05 — Want third child rank + per-poll Want cap 100 (Want list only; child-id list width decision from 2026-10-29 unchanged).
- 2026-12-11 — Alan: residency must be extremely simple and fault-proof. Rule: once the browser client holds a node, only an event alters it locally; polls and Want answers only fill absent nodes (the server always sends a node with its children, so a held child list is the true one). The event reconcile path stays (undo to baseline, replay server events, reapply remaining client edits) and must be idempotent.
- 2026-12-11 — Alan, definitive statements: The server at version N is a state. Event N+1 applied to state N produces state N+1. The client receives part of state N. The client applies a change to N and submits it to the server; the server accepts it and produces event N+1. Event N+1 is usually the same as the received change, but sometimes different. The client polls from state N, or posts from state N, and receives the events after N. A poll also requests missing state. Applying the events since N to the client's subset brings the client current. Then adding newly polled nodes is acceptable. Nodes already held do not need to be considered, because by design they already match the server.
- 2026-12-11 — Alan directed the Poll-queue fix. An edit queued while a Poll is in flight produces no POST: `SyncPlanner.tryStartSubmit` returns no `SubmitPendingBatch` while `syncState` is `Polling`. When that Poll ends, `pollDone` sets `Idle` and the queued edit waits for the next edit, which then posts both. At the end of `pollDone`, when the resulting `syncInfo` is `Idle` and `pending` is not empty, call `SyncPlanner.tryStartSubmit` with the resulting event id and append its effects. `DataOutdated` and other blocked states stay unsent. A send already started by `submitPendingAfterNotices` is `Sending`, so that second call is a no-op.

## Tickets

- [20 — Apply own persist notices during a Poll](issues/20-apply-own-persist-notices-during-a-poll/20-apply-own-persist-notices-during-a-poll-ticket.md) — Status `coded`.
- [21 — Fill-only Want installs](issues/21-fill-only-want-installs/21-fill-only-want-installs-ticket.md) — Status `coded`. Blockers: none. Addresses incident A, the cursor jump.
- [22 — Full child-list check in GraphMutate.replace](issues/22-full-child-list-check/22-full-child-list-check-ticket.md) — Status empty. Blockers: none. Needs a short scope pass.
- [23 — Confirmed-graph baseline](issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) — Status empty. Blocked by 21 — Fill-only Want installs.
- [24 — Absent Nodes always fill](issues/24-absent-nodes-always-fill/24-absent-nodes-always-fill-ticket.md) — Status empty. Blocked by 21 — Fill-only Want installs. Needs a short scope pass to confirm incident B.
- [25 — One parse-state representation](issues/25-one-parse-state-representation/25-one-parse-state-representation-ticket.md) — Status empty. Blocked by 23 — Confirmed-graph baseline. The cause of incident C is an inference that needs scope confirmation.
- [26 — Submit a pending edit when a Poll returns to Idle](issues/26-submit-pending-when-poll-returns-to-idle/26-submit-pending-when-poll-returns-to-idle-ticket.md) — Status `doc`. Blockers: none. Written after the fix landed in [Submit a pending edit when a Poll returns to Idle (#716)](https://github.com/abaljeu/ambit/pull/716). Alan passed the review on 2026-12-12. Refactor ran on 2026-12-12. Doc ran on 2026-12-12. Status stays `doc` until Alan tries the program.
- [27 — Name the unparsed owning Directory Node when a delete is refused](issues/27-delete-in-unparsed-directory-message/27-delete-in-unparsed-directory-message-ticket.md) — Status `refactor`. Blockers: none. Bug-fixing, opened 2026-12-12 from Alan's report that deleting a file in an unparsed directory fails with a message that does not identify the owner. Investigate on 2026-12-12: the refusing op is the child-list Replace on that Directory Node when it also owns a Normal Node. Build on 2026-12-12: `Op.applyAllowing` names that Directory Node. `Op.undo` keeps the current sentence. A later ticket removes the unparsed-document prohibition from `Op.undo`. Review on 2026-12-12: Miss is empty. The report is [27 — Review](issues/27-delete-in-unparsed-directory-message/27-review.md).

## Open questions

- spec.md story 13 still says remove Loaded and Unloaded, including `ChildrenStatus`, the wire values, the `residencyText` children line, and the glossary entries.
- arch.md path 6 still says this removes Loaded and Unloaded, and steps 6.8, 6.11, and 6.12 still delete the wire field and the type. Section 4 still proposes deleting the Loaded and Unloaded glossary entries.
