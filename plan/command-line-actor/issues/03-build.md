Check: pass

# 03 — The actor builds children from stdout

Ticket: [03 — The actor builds children from stdout](03-actor-builds-children-from-stdout.md)

## Tests

[x] `scripts/agent-test.sh` ran `CommandActorTests` (8 passed) and `ExprRunTests` (12 passed).
[x] ``CommandActor replaces prior children with one plain owned child per stdout line``
[x] ``CommandActor clears prior children when stdout has no lines``
[x] ``CommandActor re-run replaces the children of the first run``
[x] ``CommandActor keeps 1000 stdout lines then output truncated and drains to exit``
[x] Each of the four tests failed with the `src/` change stashed.

## Second round

[x] `CommandActor.postOps` returns the post `Result`; a refused child Change ends `ActorFailed` (Refused children in [spec](../spec.md)).
[x] `CommandActor.captureOutput` awaits `WaitForExitAsync` and blocks no thread.
[x] No test covers the refused child Change. A Server refusal of edits inside an Unparsed document is not a lasting behavior to test against (Alan, 2026-12-17).

## Handoff

[x] [04 — The actor handles stderr and the exit code](04-actor-handles-stderr-and-exit-code.md) owns stderr lines and the exit code; `CommandActor.captureOutput` drains stderr and drops it.
[x] [05 — The actor stops on Cancel](05-actor-stops-on-cancel.md) owns the process kill; `CommandRunSpec.cancelToken` stays unread.
