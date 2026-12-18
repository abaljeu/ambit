# Delete Ref

Stage: try
Summary: A person uses a Ref in Children to link to a Node Owned elsewhere in the Graph; this Project makes Delete unlink that appearance from Children and leave the Node in place, and makes Delete of an Owned Node with a self-Ref finish: the command must not hang and must not promote the self-Ref, and makes Delete of a named Node succeed when TRASH already owns that name by deleting the older TRASH Node's file and removing the link from TRASH.
Updated: 2026-12-18

## Notes

- 2026-12-18 — 03 — Delete succeeds when trash has a same-named file Status is try. [03 — Doc](issues/03-delete-when-trash-has-same-name/03-doc.md) records the operations, persist, and user editing updates for stale TRASH lists, Normal-owned artifacts, and TRASH Directories. Stage is try.
- 2026-12-18 — 03 — Delete succeeds when trash has a same-named file Status is doc. [03 — Refactor](issues/03-delete-when-trash-has-same-name/03-refactor.md) groups `TrashReplacePlan`, accumulates fold releases with `::`, and shares `GraphQuery.nodeNameLower` and `GraphQuery.ownedLowerNamesOf`.
- 2026-12-18 — 03 — Delete succeeds when trash has a same-named file Status is refactor. [03 — Review](issues/03-delete-when-trash-has-same-name/03-review.md) records zero Miss findings and two Hard standards findings for the refactor step.
- 2026-12-18 — [03 — Delete succeeds when trash has a same-named file](issues/03-delete-when-trash-has-same-name/03-delete-when-trash-has-same-name-ticket.md) Status is review. [03 — Build](issues/03-delete-when-trash-has-same-name/03-build.md) records the stale TRASH list amendment, Normal-owned artifact twins, and TRASH Directory vacation on disk.
- 2026-12-18 — [03 — Delete succeeds when trash has a same-named file](issues/03-delete-when-trash-has-same-name/03-delete-when-trash-has-same-name-ticket.md) Status is build. [03 — Investigate 3](issues/03-delete-when-trash-has-same-name/03-investigate-3.md) records the server `name conflict` that remains after PR 730. Alan saw that alert on Azure on 2026-12-17.
- 2026-12-13 — [03 — Delete succeeds when trash has a same-named file](issues/03-delete-when-trash-has-same-name/03-delete-when-trash-has-same-name-ticket.md) Status is try. [03 — Doc](issues/03-delete-when-trash-has-same-name/03-doc.md) records Delete of a named Node when TRASH already owns that name. Stage is try.
- 2026-12-13 — [03 — Delete succeeds when trash has a same-named file](issues/03-delete-when-trash-has-same-name/03-delete-when-trash-has-same-name-ticket.md) Status is doc. `introducedReplaceChildren` holds the full-list versus partial-span rule.
- 2026-12-12 — [03 — Delete succeeds when trash has a same-named file](issues/03-delete-when-trash-has-same-name/03-delete-when-trash-has-same-name-ticket.md) Status is build. The review of `97dbf364` finds the Shared suite fails ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` because this branch lacks `f2a77ca2`. The Delete decisions hold.
