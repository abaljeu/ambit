# 28 — Search installs each hit's ancestors

Ticket: [28 — Search installs each hit's ancestors](28-search-installs-each-hits-ancestors.md)

Check: pass

`GraphQuery.ancestorIds` walks `tryFindParentAndIndex` from a node id and returns each structural parent. The start id stays off that list.

`Api.searchReply` builds the Want answer `nodes` list from the hit ids plus `GraphQuery.ancestorIds` of each hit. One id once. `answer.ids` stays the hit ids.

## Tests

- ``search reply nodes list includes a non-hit ancestor Header`` failed before the reply change. The Want answer `nodes` list had 0 middle parent Headers. Expected 1.
- The same test passed after `Api.searchReply` carried the ancestor Headers.
- `scripts/agent-test.sh --filter` for the four Server tests this ticket names passed 4, failed 0, skipped 0.
- `scripts/agent-test.sh --filter` for ``searchPickSetRoot leaf fallback zooms parent and selects target`` in `tests/Shared.Tests` passed 1, failed 0, skipped 0.
- The request for this build named those filters.

## Present

The source list is `src/Shared/GraphQuery.fs` and `src/Server/Api.fs`. The test list is 3 tests. [Size limit](../../context/size-limit.md) names 8 source files and 4 tests.

[Projects overview](../../index.md) still names [22 — Run sends = lines to Amble](22-run-sends-equals-lines-to-amble.md) as the next ticket. That row stays.
