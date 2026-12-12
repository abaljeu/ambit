# Delete Ref

Stage: build
Summary: A person uses a Ref in Children to link to a Node Owned elsewhere in the Graph; this Project makes Delete unlink that appearance from Children and leave the Node in place, and makes Delete of an Owned Node with a self-Ref finish: the command must not hang and must not promote the self-Ref, and makes Delete of a named Node succeed when TRASH already owns that name by permanently deleting the older TRASH Node.
Updated: 2026-12-12

## Notes

- 2026-12-12 — [03 — Delete succeeds when trash has a same-named file](issues/03-delete-when-trash-has-same-name/03-delete-when-trash-has-same-name-ticket.md) Status is review. `ChangeAmendment.applyPosted` adds the purge when a posted change puts a named Node into TRASH under a name an owned TRASH Node already has.
