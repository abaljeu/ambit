# Git admin

## 1. Problem

On the Ambit machine, a stale git lock file in a Workspace repository blocked every git operation and every Save. The file was `app data/life/.git/index.lock`. The person had to remove it from a console.

## 2. Solution

The command palette has Git status and Clear git lock.

Git status, on a git-backed Workspace, shows whether a git lock file is present and whether a git process is live.

Clear git lock removes that lock only when no git process is live, and writes a log line that the lock was cleared as stale. A live git process leaves the lock.

Clear git lock runs only on a Workspace Node. The repository is that node's own directory. A Node that is not a Workspace, and a path that resolves outside that directory, are refused, and the command changes nothing.

A live git process is a git call in flight in Ambit's git runner for that repository, and, on the Linux server, a git process in the OS process list for that repository.

## 3. Scope

This Project is two tickets.

- [01 — Answer git lock status and clear a stale lock](issues/01-answer-git-lock-status-and-clear-a-stale-lock/01-answer-git-lock-status-and-clear-a-stale-lock-ticket.md)
- [02 — Add Git status and Clear git lock](issues/02-add-git-status-and-clear-git-lock/02-add-git-status-and-clear-git-lock-ticket.md)

These stay as they are:

- Git Save, pull, push, and the daily data-directory commit
- A lock held by a live git process
- A repository other than the Workspace Node's own directory
- Desktop git

The command names are a decision in 02 — Add Git status and Clear git lock. The Workspace rule is a decision in 01 — Answer git lock status and clear a stale lock.
