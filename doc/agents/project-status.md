# Stage

This file is the single source of truth for the **Stage** list. Glossary names: [[GLOSSARY.md]]. Ticket **Status** is [[triage-labels.md]].

## Who carries Stage

| Entity | `Stage:` | `Status:` | May be `slice` |
| --- | --- | --- | --- |
| Feature-set Project | yes | no | yes |
| Epic | yes | no | no |
| Chapter | yes | no | no |
| Ticket | no | yes | — |
| Roadmap | no | no | — |

Record Project Stage on `plan/<slug>/project.md`. Record Epic Stage on the Epic file. Record Chapter Stage on the Chapter file. The Roadmap map groups Epics by Stage.

**Grilling** is a method, not a Stage. Use it when a concept is already clear. **Archive** is an action from `done` ([[.agents/skills/to-archive/SKILL.md]]), not a Stage. **Rework** is a move back to a live Stage, not a value. Forced skill gates wait; skills write Stage and do not refuse work by Stage yet.

## project.md

Each feature-set Project directory holds a `project.md`:

```
# <name>

Stage: <stage>
Summary: <one line state the goal of the project.  Use [[.agents/skills/wait-what/SKILL.md]]>
Updated: <YYYY-MM-DD>
Started: <YYYY-MM-DD>   # optional until known; set from chat or first build commit
Finished: <YYYY-MM-DD>  # when Stage is done; omit while live; omit on dead
Actual: <Nh>            # optional; sum of issue ## Time under this project
```

Fill `Started` / `Finished` / `Actual` from conversation handoffs and commits when missing.

## Stage list

| Stage | Meaning |
| --- | --- |
| `chart` | Scope the effort. Wayfinder writes the charter (scope and explore). |
| `spec` | Tight spec. On an Epic or Chapter: fill Context, Goal, and pointers to Projects or tickets. |
| `arch` | Whole-feature architecture. Module map and seams before implementation tickets. Writes `arch.md`. |
| `slice` | Project only. Sequence implementation increments after spec. |
| `build` | Implementing. On an Epic or Chapter: stamp when a pointed Project enters `slice` or `build`. |
| `done` | Delivered. |
| `dead` | Abandoned. Replaces the live Stage. Revive by setting a live Stage (`chart`, `spec`, `arch`, `slice`, or `build`). |

## Who writes Stage

Set `Stage:` and `Updated:` when a feature-set Project Stage changes. Create `project.md` if the effort lacks one. In that same commit, update [Projects overview](../../plan/index.md): that Project's Stage and Summary cells, and its Next ticket row (which ticket is next, and whether it can start). How that catalog stays current is the section How this is kept current at the top of that file.

| Skill or act | Stage |
| --- | --- |
| `/wayfinder` on a bounded effort | `chart` |
| `/to-spec` | `spec` |
| `/to-arch` | `arch` |
| `/to-tickets` | `slice` |
| First implement | `build` |
| Delivered | `done` |
| Abandon | `dead` |

Epic and Chapter never run `/to-tickets`. Stamp `build` when a pointed Project enters `slice` or `build`. The Roadmap writes neither field.

## Archive

`plan/done/` holds archived projects and is not itself a project. Once a project reaches `done`, [[.agents/skills/to-archive/SKILL.md]] moves `plan/<slug>/` to `plan/done/<slug>/`.
