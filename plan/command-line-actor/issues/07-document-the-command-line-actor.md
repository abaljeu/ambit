# 07 — Document the command-line actor

**Status**: defined

One job: Document the command-line actor across `doc/current` and `doc/user` once the actor executes commands, captures output, handles errors, cancels, and appends on re-run. The job comes from [Command-line actor](../spec.md).

Type: docs
Blockers: [06 — The actor re-runs on a node that has children](06-actor-re-run-with-existing-children.md)

## Notes from earlier tickets

- From [01 — Run picks the command-line actor](01-run-picks-the-command-line-actor.md): [Run](doc/user/reference/commands/run.md) states that Run posts the command-line actor for a first-character `>` line (with optional whitespace after `>`) and that a bare `>`, or a `>` followed only by whitespace, does nothing. Update the remaining command execution, working directory, output cap, exit status, cancel, and re-run behavior after [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md) through 06 — The actor re-runs on a node that has children land.
