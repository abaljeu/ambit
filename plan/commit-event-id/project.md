# Commit event id

Stage: slice
Summary: Every git commit Ambit makes records the id of the event that started that Save or Load, written as `rev N`. Scope now is recording only.
Updated: 2026-11-30
Started: 2026-11-30

## Goal

Every git commit Ambit makes records an Ambit event id. That id is a bookmark, so a later checkout of a file, a directory, or a Workspace from a particular commit can be correlated with event history. This Project records the id. Checking out an old version, browsing old versions, and rewinding the graph are later work.

## Future direction

Out of scope for this Project, and recorded so later work has the aim:

- Check out a file, a directory, or a Workspace from a particular commit, and at the same time use event history to rewind the graph locally.
- This is not Undo. It is putting an old version on head.
- Browse old versions before committing to one.

Conceptual issues for that later work remain open. History made before this change has no ids and may stay permanently out of scope.

## Decisions

Alan, 2026-11-30:

1. **Start-event id.** The recorded id is the id of the event that started the Save or Load, not the graph tip at commit time. Edits made after that start event can still be included in the commit, so the id marks when the save began, not exactly what the commit contains.
2. **Every Ambit-made commit carries the id.**
    - Workspace git Save (`GithubTransportActor`)
    - Load's just-in-time commit of dirty files
    - Desk Save (`POST /ambit/save`), which already writes `rev N` through `ClientIdentity.formatCommitMessage`
    - the daily autosave (`DailyGitSave`)
    - the merge commits created by the remote-wins pull (`WorkspaceGit.mergeFetchedBranch`)
    - `WorkspaceGit.jitCommitBeforeWorkspacePush` (`gambol: autosave before workspace-push`), found on staging and covered by this decision
    - the WebDAV finish commit (`gambol: webdav push` in `WorkspaceWebDav`), also found on staging and covered by this decision
3. **Daily autosave start event.** The daily autosave logs its own start event and records that event's id. Today `DailyGitSave.start` never talks to `DbAgent` or `FileAgent`, and `DailyGitSave.register` receives only `AmbitApp` (the data directory).
4. **Format is `rev N`.** The id is written as `rev N`, the same token Desk Save already writes through `ClientIdentity.formatCommitMessage` and `sprintf "rev %d"`. Existing kind labels (`gambol: git Load`, `gambol: git Save`, `gambol: daily autosave`, and the others) stay in the message so `git log` still shows what made the commit.
5. **No database identifier.** There is one database. Known limit: `Database.resetStoredTables` restarts event numbering at 1. The only caller on staging is `ServerTestReset`. Whether production ever calls the reset is unknown.
6. **Merge commits carry the Load start event id.** The merge commits created by `WorkspaceGit.mergeFetchedBranch` carry the id of the Load event that pulled them. Today that merge uses `merge --no-edit` and git's default merge message.
7. **Empty commit when there is nothing to commit.** When a Save or Load has nothing new to stage, Ambit still makes an empty commit that carries the new id. Today `GitSave.commitAll` treats a clean tree as success with no commit (`nothing to commit`), and [29 — git Load commits before pull](plan/github-transport/issues/29-git-load-commits-before-pull.md) accepts that behavior.

The id is a bookmark for correlation. Pull, Poll, and replay do not act on a received id. That use has not been decided yet.

A GitHub squash merge drops the id unless the merged commit message keeps `rev N`.

## Relation

This Project is independent of [11 — Unlimited history on demand](plan/done/fix-children-wipe/issues/11-unlimited-history-on-demand.md). Ticket 11 changes how older events are read from the database. It does not change how commits are written.

Related homes, kept as references rather than this ticket's folder:

- [github-transport](plan/github-transport/project.md)
- [Daily git save](plan/daily-git-save/project.md)

## Tickets

- [01 — Record the start event id on every Ambit-made commit](issues/01-record-start-event-id-on-ambit-commits.md) Status `defined`.
