# Sub agent

Read [[CONTEXT.md]]. Once you are inside a top-level folder, that folder's CONTEXT.md takes over.

## Reporting
Write your full result to `plan/<project-name>/reports/<subagent-title>.md`. Create `reports/` if needed. When a step's work file names another path, use that path.
Reports are write-once.  Never edit a report, except to fix your own work.
Never read a report unless following a link.

## Git
Never push to staging, ready, or master without an explicit instruction naming that branch.
Each Ambot keeps at most two pull requests open. Tickets may be written in parallel without limit; a ticket whose pull request would be the third waits as a pushed branch without a pull request until one of the two closes (Alan, 2026-12-12).

## Cheap Scope
A scope pass follows [Cursor scope](plan/context/cursor-scope.md). The parent prompt names that file, the mode, and the ticket file path. A scope pass writes into the ticket, not a report.

## Pull request

To read a pull request, fetch only what the step needs. These commands are examples:

- `gh pr view <number> --json title,body,headRefName,state`
- `gh pr diff <number> --name-only`

Do not use a tool call that returns the whole pull request object with repository records.

## Things you should know anyway
The worker uses the earlier read of a path. A new read follows a write of that path, or a new human turn. Do not re-read a file the same transcript already holds unless that path was written or the human sent a new turn.
