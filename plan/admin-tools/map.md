# Admin tools

## 1. Problem

On the Ambit machine, a stale git lock file in a Workspace repository blocked every git operation and every Save. The file was `app data/life/.git/index.lock`. The person had to remove it from a console.

## 2. Model

Alan, 2026-12-13: Ambit has one admin tool model. Git status and Clear git lock are its first tools. A later tool expands the Server.

The file-touch decision is the Decision section of [Admin tools](project.md).

### Entry

[ ] `GET /ambit/admin-tools` returns the registered tools. Each item has that tool's name and its description.
[ ] `POST /ambit/admin-tool` names a tool and a Node.
[ ] The Server finds the named tool in the registry.
[ ] The Server checks that tool's scope.
[ ] The Server runs the handler when the scope admits the Node.
[ ] The Server returns the tool's report.
[ ] A scope refusal returns the report and changes nothing.
[ ] An unknown tool name returns a report and changes nothing.

### Registry

[ ] Each admin tool declares its name, a short description, its scope, and its handler.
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

### Report

[ ] Alan, 2026-12-13: a live git process is a git call in flight for that Workspace directory, or, on Linux, an OS process whose name is `git` and whose current directory is that Workspace directory or is under that directory's `.git`.
[ ] Clear git lock leaves every lock file when a git process is live.
[ ] The Clear git lock report says the process is live.
[ ] Clear git lock removes the lock files when no git process is live.
[ ] Each deleted lock appends one log line that the lock was cleared as stale.

### Browser

[ ] One Browser command path loads the tool list from the Server.
[ ] The person chooses a tool by the name the Server sent.
[ ] The Browser runs that tool on the focused Node.
[ ] The Browser shows that tool's report.
[ ] The Browser sends the focused Node.
[ ] The Server scope admits or refuses that Node.

### Names

[ ] Alan, 2026-12-13: the tool names are `Git status` and `Clear git lock`.

## 3. These stay as they are

[ ] Git Save, pull, push, and the daily data-directory commit.
[ ] Desktop git.
