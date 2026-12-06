# Status

This file is the single source of truth for the **Status** list on every ticket. Glossary names: [[GLOSSARY.md]]. **Stage** is [[project-status.md]].

`**Status:**` is a ticket field only. Projects, Epics, Chapters, and the Roadmap do not carry Status.

| Status | Meaning |
| --- | --- |
| `needs-info` | Get more information |
| `defined` | Spec complete. Implement when every listed blocker has passed review; otherwise hold for those dependencies |
| `coded` | Review the implementation |
| `done` | Alan has tried the program |
| `cancelled` | Reject or abandon this ticket |

When you write a ticket's Status, add a ticket, land a ticket, or cancel a ticket, update [Projects overview](../../plan/index.md) in the same commit: that Project's Stage and Summary cells, and its Next ticket row (which ticket is next, and whether it can start). How that catalog stays current is the section How this is kept current at the top of that file.

Each value names the next action, or a closed end. Use `defined` when the spec is complete. `Blocked by:` is the list of blocking issues and carries dependency order; Status is spec readiness. A ticket is unblocked when every listed blocker has passed review. Passed review is `<nn>-review.md` in the ticket folder whose Miss section is `No findings.` No Status value means passed review. `done` does not gate unblocking. An unblocked `defined` ticket is the implement frontier. Represent an external wait with a blocking issue instead of a Status value. Closed is `done` only. Implement writes `coded`. Alan, 2026-11-10: Status becomes `done` only after Alan has tried the program. Review approval and land leave the ticket `coded`. Git **agent-done** is not `coded` and not `done`. Do not write `blocked`, `ready-for-agent`, `ready-for-human`, or `ready-to-implement` on new tickets. Existing tickets may still carry retired values; when touched, replace them with a current Status without rewriting unrelated history. `cancelled` is reject or abandon of a ticket, not Stage `dead`. Do not use `needs-triage`, `wontfix`, `open`, `resolved`, `claimed`, `closed`, `agent-done`, or `in-progress`. Do not use `dead` on a ticket; `dead` is a Stage.
