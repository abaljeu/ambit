Check: pass

Handoff to [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md):

- A second Run while the actor is live stays the existing pool refusal. This ticket posts `ActorStart` and does not start `CommandActor`.
- `isQueryText` is false for a `>` line, including one that contains `=`. The server query branch does not take that `ActorStart`. 02 — The actor runs the command in the node directory starts `CommandActor` for it.
- `>x=y` is an ExprRun name token. `shouldExec` and `runPlan` treat a first-character `>` line as not Amble.
