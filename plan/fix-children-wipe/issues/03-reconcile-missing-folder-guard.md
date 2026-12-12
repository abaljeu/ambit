# 03 — Guard DirectoryReconcile against a missing folder

**Status**: parked (Alan 2026-12-12). [01 — Run the event-log queries](01-run-event-log-queries.md) did not confirm reconcile against a missing folder as a cause (the `bentley` history shows no event removing its children), so this is hardening only. Alan's rule below stands if it is ever picked up.
Blockers: [01 — Run the event-log queries](01-run-event-log-queries.md) — this ticket does not start before the event-log results confirm Rank 1 on [[../project.md]].

## Scope

`src/Server/DocumentPersistPath.fs` `discoverInDirectory` returns `Ok []` for a folder that does not exist. `src/Shared/dotnet/DirectoryReconcile.fs` `planFromEntries` reads that empty listing as "nothing survived" and moves every owned File/Directory child to TRASH. A missing or unreadable folder must be a Load error that reconcile refuses to act on, not an empty listing.

Rule (Alan 2026-12-12): when a folder lists fine but one child's file or folder is absent from the listing, reconcile issues a single delete for that child node, and its subtree goes to TRASH with it. When the folder itself cannot be listed, its own reconcile returns the new `Error` and changes nothing; the missing folder is handled one level up, where its parent's listing lacks it, as that same single delete. The same guard makes name matching against the listing case-sensitive, and reuses the ids already recorded in a folder's own `.amb` instead of minting new ones.

## Done

[ ] `discoverInDirectory` returns a distinct `Error` case for a folder that does not exist or cannot be read, separate from `Ok []` for a folder that exists and is empty.
[ ] `planFromEntries` refuses to trash owned children when given that `Error`, and the Load that triggered it reports a failure instead of reconciling silently.
[ ] A child missing from an existing folder's listing is removed by one delete of that child node, not by trashing its descendants one by one.
[ ] A Directory whose folder is gone is deleted by its parent's reconcile as one delete, while its own reconcile returns the `Error` and acts on nothing.
[ ] The listing-to-`knownNamed` name compare is case-sensitive.
[ ] A folder holding only a `.amb` file reuses the ids recorded in that `.amb` instead of minting new ones.
[ ] A test reconciles a Workspace or Directory whose folder is missing and asserts the owned children survive and the Load reports a failure.

## Stop

[ ] Stop before ticket 01's results confirm this is Rank 1 on `project.md`; this ticket does not start before that confirmation.
[ ] Stop if the fix also changes how a genuinely empty, existing folder reconciles; that case stays `Ok []`.
[ ] Stop if the change reaches outside `DocumentPersistPath.fs` and `DirectoryReconcile.fs` plus their direct callers and tests.
