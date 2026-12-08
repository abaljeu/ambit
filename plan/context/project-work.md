# Project work

Step context for a Project lives here.

This file names the step elements.

This file is the router.

## Elements
These are possible steps that may apply to a project.

map out the objective and scope: [[map-work.md]]
storyboard the user's specification: [[spec-work.md]]
plan the architecture: [[arch-work.md]]
split the work into tickets, aka slicing: [[slicing-work.md]]
write a ticket: [[ticket-work.md]]
build or code: [[build-work.md]]
review the code: [[review-work.md]]
document the program per the change: [[document-work.md]]
refactor the code: [[refactor-work.md]]

## Ticket-folder variants
These run a step inside a ticket folder, `issues/<nn>-<name>/`.

split the work into ticket folders: [[slicing-work2.md]]
make a ticket folder: [[ticket-work2.md]]
the standard steps for a ticket folder: [[ticket-sequence.md]]
build inside a ticket folder: [[build-work2.md]]
review inside a ticket folder: [[review-work2.md]]
refactor inside a ticket folder: [[refactor-work2.md]]
document inside a ticket folder: [[doc-work2.md]]

## Shared references
These are used by the steps above.

rules every ticket work file follows: [[ticket-rules.md]]
the size limit for a ticket and its build: [[size-limit.md]]
the Cursor scope report used by ticket and build: [[cursor-scope.md]]
the code smell baseline used by review: [[SMELLS.md]]
the folder context file: [[CONTEXT.md]]

## Sequence
project.md within a project defines the actual steps of any given project.  If it does not, then this is the default sequence:

map, spec, arch, slicing, ticket, build, refactor, review, document.

## Tickets

Only a ticket carries a status. Read whether a Project is finished, and what comes next, from its tickets' statuses. A Project is finished when every ticket is done. The next ticket is the first ticket in the slices list that is not done and not cancelled.

## project.md

Each Project directory holds a `project.md` that starts:

```
# <name>

Summary: <one line state the goal of the project.  Use [[.agents/skills/wait-what/SKILL.md]]>
Updated: <YYYY-MM-DD>
Started: <YYYY-MM-DD>   # optional until known; set from chat or first build commit
Actual: <Nh>            # optional; sum of issue ## Time under this project
```

## Projects overview

[Projects overview](../index.md) is a title and one table. Each row is one Project, with these columns:

- Project
- Summary, from the Summary line in `project.md`
- Next ticket, as the Tickets section states. Empty when there is none.
- Can start?: yes when that ticket's Blocked-by line names nothing; otherwise what that line records. Empty when there is no next ticket.

Update that Project's row in the same commit, and move it to the top of the table, when a ticket Status changes, a ticket is added, or a ticket lands.

## Archive

`plan/done/` holds archived Projects. Once a Project is finished, move `plan/<slug>/` to `plan/done/<slug>/`.
