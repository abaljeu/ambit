## Project stage upkeep

Whenever any skill starts or advances a **project** (a `plan/<slug>/` effort), set that project's `Stage:` on its `project.md` per [[doc/agents/project-status.md]]. Create `project.md` if the effort lacks one.

When that Stage changes, or a ticket's Status changes, refresh [Projects overview](../../plan/index.md) in the same change. Stage and Summary in that catalog come from `project.md`. The next-ticket row comes from that ticket's Status line and its Blocked-by line.

Starting or advancing a project follows [[.agents/skills/project-work/SKILL.md]]. Git: [[.agents/skills/git-protocol/SKILL.md]].

Grilling is a method, not a Stage. Do not write `Stage: grilling` on a Project. Do not write Status or Stage `grilling` on a ticket. If the user invokes a grill skill, follow it. Grilling does not write Stage; `/wayfinder` writes `chart`. An agent already working a different issue of the same Project does not stop.

Who writes Stage (skill → Stage): [[doc/agents/project-status.md]].
