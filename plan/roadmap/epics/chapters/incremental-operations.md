# Chapter: Incremental operations

**Blocked by:** [[actors-supported.md]].

The Browser starts small with visible-closure: the Included context and the ancestor path that frames it.

The Browser brings Nodes in and around the view into residency on demand through Wants on Poll and post-Event, with no click and no Load command. Every Resident Unloaded Node in Included context and its next two Children ranks, plus the framing path and view-related targets, receives its Header and Children edges reliably, including Children added later on the Server. An Unloaded Node shows a hollow-circle Bullet until its Children arrive.

When Find picks a hit that is not Resident, the Browser Fetches those Nodes before navigate.

## Projects

- [[plan/browser-residency/project.md]] — reopened: reliable want-driven residency for Nodes in and related to the view
- [[plan/parse-thread/project.md]] — paced Server Parse thread; Directory reconcile emits Changes that Browser residency brings in on demand
- [[plan/transport-layer/project.md]] — file transit
