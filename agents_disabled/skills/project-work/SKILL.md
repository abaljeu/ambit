---
name: project-work
description: plan project files and Stage. Use before editing a project's files, when starting a plan effort, or when another skill touches plan.
---

# Project work

Stages: [[doc/agents/project-status.md]]. Git: [[.agents/skills/git-protocol/SKILL.md]].

Each `plan/<slug>/` effort is a **Project**. Keep its `project.md` Stage current. Create `project.md` if the effort lacks one.

Do not create `git.md` to record branch names. Existing `git.md` files are history. Plan and arch text do not discuss git branches; record implementation status by ticket, section, or Point.

## 1. Start

Follow [[.agents/skills/git-protocol/SKILL.md]] for where work sits. Then write the project files. Done: `plan/<slug>/` exists with a `project.md`.

Anywhere GLOSSARY.md is found, it asserts rules for how that subdirectory is structured.  Look for GLOSSARY.md.

## 2. Stage

Read `Stage:` before you change it. Vocabulary and Who-writes-Stage: [[doc/agents/project-status.md]]. Grilling is a method, not a Stage. Do not write `Stage: grilling`. If the user invokes a grill skill, follow it; grilling does not write Stage.

Set `Stage:` and `Updated:` in `project.md` when the effort starts or advances. Done: `Stage:` and `Updated:` match the effort's current place.

When that Stage changes, or a ticket's Status changes, refresh [Projects overview](../../../plan/index.md) in the same change.

## 3. Work

Edit the project's files. Placement of files under `plan/` follows [[doc/agents/issue-tracker.md]] conventions.
Status values live in [[doc/agents/triage-labels.md]].

Project files usually describe the program, but this description also represents work items.  Therefore write such as checklists, not paragraphs.
Other statements are expectations of the program, though not steps.  These also need to be checklists.

E.g.
[ ] The module calls this.
[ ] This calculates that and returns.

Don't number these lists.

Done: 
    - every file you edited sits under the Project
    - every touched issue carries Type, Time, Status fields 


## 4. Finish

Finish as **done**. Done: this session's Project edits are written and `Stage:` / `Updated:` are current.
