# Delete Ref

Stage: doc
Summary: A person uses a Ref in Children to link to a Node Owned elsewhere in the Graph; this Project makes Delete unlink that appearance from Children and leave the Node in place, and makes Delete of an Owned Node with a self-Ref finish: the command must not hang and must not promote the self-Ref, and makes Delete of a File succeed when TRASH already has a File of that name by permanently deleting that previously trashed File.
Updated: 2026-12-12

## Notes

- 2026-12-12 — [03 — Delete succeeds when trash has a same-named file](issues/03-delete-when-trash-has-same-name/03-delete-when-trash-has-same-name-ticket.md) document step is written. The bug-fix sequence has no step after Doc. Status is `try` until Alan tries the program. `done` waits for that try.
