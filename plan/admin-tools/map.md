# Admin tools

## 1. Problem

On the Ambit machine, a stale git lock file in a Workspace repository blocked every git operation and every Save. The file was `app data/life/.git/index.lock`. The person had to remove it from a console.

## 2. Model

Alan, 2026-12-13: Ambit has one admin tool model. Git status and Clear git lock are its first tools. A later tool expands the Server.

Alan, 2026-12-13: each admin tool runs as an Actor.

The file-touch decision is the Decision section of [Admin tools](project.md).

### Entry

[ ] `GET /ambit/admin-tools` returns the registered tools. Each item has that tool's name and its description.
[ ] `POST /ambit/admin-tool` names a tool and a Node.
[ ] The route finds the named tool in the registry.
[ ] A known tool posts `Order.StartActor` through `MailboxHost.postActorOrder`.
[ ] The order's `actor` is that tool's `ActorFunction`.
[ ] The order's `actorName` is the tool name.
[ ] The order's `actorNodeId` is the named Node.
[ ] `CoreActorPool.startFunction` runs that function off the mailbox queue.
[ ] The route places an actor when the name is in the registry and `MailboxHost.postActorOrder` returns `Ok`.
[ ] The HTTP body is `AdminReport`.
[ ] `ok` true means the actor was placed.
[ ] `detail` is empty when `ok` is true.
[ ] A bad body, an unknown tool name, or a refused place returns `AdminReport` with `ok` false and the sentence.
[ ] `CoreMailboxActors.replyClientRequest` stays the Run path for `test`, `ai`, and a query.

### Registry

[ ] Each admin tool declares its name, a short description, its scope, and its `ActorFunction`.
[ ] The registration list is the place a new tool is added.

### Scope

[ ] A tool's scope is the limit on which Node that tool runs.
[ ] Alan, 2026-12-13: Clear git lock runs only on a Workspace Node.
[ ] The repository is that Node's own directory.
[ ] A named Workspace uses that Workspace's own directory.
[ ] ROOT uses the data directory.
[ ] The ROOT lock scan stays in that directory's `.git`.
[ ] The ROOT lock scan stays out of a named Workspace directory under the data directory.
[ ] A Node whose kind is not Workspace is refused.
[ ] A path that resolves outside that Workspace tree is refused.
[ ] Recorded 2026-12-13: Git status uses the same scope as Clear git lock.
[ ] Git status reports the lock files and whether a git process is live.
[ ] Git status deletes nothing.
[ ] A later tool declares its own scope.
[ ] The actor checks the scope.
[ ] A scope refusal is `ActorFailed` of the refusal sentence.
[ ] A scope refusal leaves every lock file in place.
[ ] A scope refusal leaves every graph node in place.

### Report

[ ] A handler result with `ok` true is `ActorReport` of that sentence.
[ ] A handler result with `ok` false is `ActorFailed` of that sentence.
[ ] `CoreActorPool.postStopUnlessCancelled` posts `Notice.ActorStopped` of that result.
[ ] `CoreEventDispatch.actorStop` stores that notice.
[ ] `ActorLive.lastCmdResult` shows `ActorReport` as `CmdLastResult.Detail`.
[ ] `ActorLive.lastCmdResult` shows `ActorFailed` as `CmdLastResult.Error`.
[ ] The chip is the event `commandName` when the focused node's text has no runnable label.
[ ] The place sets `commandName` to the tool name.
[ ] Alan, 2026-12-13: a live git process is a git call in flight for that Workspace directory, or, on Linux, an OS process whose name is `git` and whose current directory is that Workspace directory or is under that directory's `.git`.
[ ] Clear git lock leaves every lock file when a git process is live.
[ ] The Clear git lock report says the process is live.
[ ] Clear git lock removes the lock files when no git process is live.
[ ] Each deleted lock appends one log line that the lock was cleared as stale.
[ ] One `ActorFunction` call runs the live check and the delete.
[ ] `GitRun.withCallGate` in that call holds the in-flight read and the delete.
[ ] A live `/proc` git process ends that call with the live sentence, before `GitRun.withCallGate`.

### Browser

[ ] One Browser command path loads the tool list from the Server.
[ ] The person chooses a tool by the name the Server sent.
[ ] The Browser places that tool's Actor on the focused Node.
[ ] The Browser sends the focused Node.
[ ] A place reply with `ok` false shows as the command error.
[ ] A place reply with `ok` true leaves the command result unchanged.
[ ] The person reads the tool report from the `ActorStopped` notice the poll already applies.

### Names

[ ] Alan, 2026-12-13: the tool names are `Git status` and `Clear git lock`.

## 3. These stay as they are

[ ] Git Save, pull, push, and the daily data-directory commit.
[ ] Desktop git.
