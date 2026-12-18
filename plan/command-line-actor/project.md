# Command-line actor

Stage: build
Summary: Run on a node whose text starts with `>` starts a server actor that runs the program named by the first word with the rest as arguments, in the node's enclosing directory, and turns the output lines into child nodes.
Updated: 2026-12-18
Started: 2026-11-21

## Notes

- Map: [map.md](map.md)
- Spec: [spec.md](spec.md)
- Architecture: [arch.md](arch.md)
- Slices: [slices.md](slices.md)
- The product owner answered every open question on 2026-11-21. The spec has no open questions, the architecture is written, and every ticket is `defined`. Stage moves from `spec` to `slice`. Nothing material stays open.
- The Project sits on Chapter [Act through CLI](../roadmap/epics/chapters/act-through-cli.md), under Epic Agent chat with managed context. The Roadmap is not edited by this Project.
- 2026-12-17: Alan settled the command-line system in a `/grill-me` and gave the go to build. The decisions are in the spec, placed in the architecture. [01 — Run picks the command-line actor](issues/01-run-picks-the-command-line-actor.md) is `try`; [01 — Doc](issues/01-doc.md) records the `doc/current`, `doc/user`, and Found elsewhere updates.
- 2026-12-17 (design survey): Updated the spec, architecture, and remaining slices to add [08 — Run refuses a Workspace Node or system folder](issues/08-run-refuses-workspace-or-system-folder.md), wire `BootActors.command` with `dataDir`, treat missing directories and launch failures as `Result.Error` (with `.error` styled like `.redletter`), fail on `Unparsed` documents without `Op.SetClasses`, replace children on exit via public `ExprRun.materialise` (cancelling [06 — The actor re-runs on a node that has children](issues/06-actor-re-run-with-existing-children.md)), keep stdout/stderr children on non-zero exit with `ActorFailed`, and kill the process tree on Cancel.
- 2026-12-18: 08 — Run refuses a Workspace Node or system folder is `try`; [08 — Doc](issues/08-doc.md) records the `doc/current` and `doc/user` updates.
- [22 — Run sends = lines to Amble](../online-search/issues/22-run-sends-equals-lines-to-amble.md) leaves `>` handling to this Project. The owner scan of that ticket runs a `>` line with the same Run code.
