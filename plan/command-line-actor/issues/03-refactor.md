Check: pass

# 03 — The actor builds children from stdout

Ticket: [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md)

## Source

[x] `CommandActor.truncatedLine` in `src/Server/CommandActor.fs` is private; only `outputChildOps` reads it.
[x] `CommandActor.postOps` holds the Actor `Ev` build that `postErrorClass` held before, so both posts share it.

## Tests

[x] `textsOf` in `tests/Server.Tests/CommandActorTests.fs` replaces two copies of the child-text projection.
[x] `createCommandHostWith` holds the host build; `createCommandHost` wraps it with one `TaskCompletionSource`.

## Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0 with no findings.

## Next

[x] The ticket Status is `review`.
