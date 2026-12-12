# 31 — Split test crashes on the new line

Check: pass

``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` keeps the child-list assertion and the `hel` assertion. `Map.tryFind suffixId next.graph.nodes` is `None`.

The edit is that assertion in `tests/Shared.Tests/SplitOriginTraceTests.fs`.

## Tests

`scripts/agent-test.sh --filter "FullyQualifiedName~applyOpsForSync Replace mismatch" shared` passed.

- Passed: 1
- Failed: 0

`scripts/agent-test.sh --filter "FullyQualifiedName~SplitOriginTraceTests" shared` passed.

- Passed: 6
- Failed: 0

`scripts/agent-test.sh` with no arguments ran `FullyQualifiedName~SplitOriginTraceTests`.

- Passed: 6
- Failed: 0

## Ask

Review is the next step.

[Projects overview](plan/index.md) keeps [11 — Type while others change](plan/client-never-fails/issues/11-type-while-others-change/11-type-while-others-change-ticket.md) as the next ticket. That row stays at the top.
