Check: pass

# 02 — The actor runs the command in the node directory

Ticket: [02 — The actor runs the command in the node directory](02-actor-runs-the-command-in-the-node-directory.md)

Tests added in `tests/Server.Tests/CommandActorTests.fs` (4 passed, 0 failed):

- ``CommandActor resolves directory for ROOT Workspace Directory File Normal and runs``
- ``CommandActor sets error class and returns ActorFailed on missing directory``
- ``CommandActor sets error class and returns ActorFailed when process launch fails``
- ``CommandActor fails with no launch and no SetClasses on an Unparsed document``

Handoff to [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md):

- `CommandActor.productionRunner` currently calls `ProcessExec.runCapture` and returns `{ lines = []; truncated = false; exitCode = exitCode }` without replacing child nodes. 03 — The actor builds children from stdout promotes `ExprRun.materialise` in `src/Shared/ExprRun.fs` to public, collects up to 1000 lines plus `output truncated`, and posts child-replacement ops on process exit.
- Exit-code handling (`ActorFailed $"exit code {exitCode}"`, interleaved stderr, and clearing `.error` on exit code 0) remains on [04 — The actor handles stderr and the exit code](04-actor-handles-stderr-and-exit-code.md), and process-tree kill remains on [05 — The actor stops on Cancel](05-actor-stops-on-cancel.md).
