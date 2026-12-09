Check: pass

# 28 — Search installs each hit's ancestors

Ticket: [28 — Search installs each hit's ancestors](28-search-installs-each-hits-ancestors.md)

Spec: [Search spec](../spec.md)

Arch: [Online search architecture](../arch.md)

Review: [28 — Search installs each hit's ancestors](28-review.md)

## 1. One walk

[x] `GraphQuery.ancestorIds` in `src/Shared/GraphQuery.fs` walks `tryFindParentAndIndex` and returns each structural parent id.
[x] The start id stays off that list.
[x] The first id is the root.
[x] The last id is the parent of the start id.
[x] `revealCreatedNode` in `src/Client/UpdatePaste.fs` calls `GraphQuery.ancestorIds nodeId model.graph`.
[x] `expandCollapsed` still opens each ancestor from the root toward the created node.
[x] `Graph.tryFindParentAndIndex` calls `GraphQuery.tryFindParentAndIndex`.

## 2. Reply

[x] `Api.searchReply` in `src/Server/Api.fs` builds the Want answer `nodes` list from each hit id plus `GraphQuery.ancestorIds`.
[x] `List.distinct` keeps one id once.
[x] `answer.ids` stays the hit ids.
[x] **Want-fulfillment** keeps those Headers on the Want answer `nodes` list.

## 3. Review

[x] Section 5 **Miss** is `No findings.`
[x] The review section 1 **Standards** names Duplicated Code.
[x] The review's paste fix is the call in section 1 **One walk**.

## 4. Tests

The Server filter names

- ``search reply nodes list includes a non-hit ancestor Header``
- ``applyServerReply installs ancestor Headers on the residency Graph``
- ``pick after server hit keeps ancestor Headers Resident when dialog closes``
- ``server search returns the hits and their Want nodes``

[x] `scripts/agent-test.sh --filter` for that Server filter passed 4, failed 0, skipped 0. Duration 1 s.
[x] `scripts/agent-test.sh --filter` for ``searchPickSetRoot leaf fallback zooms parent and selects target`` in `tests/Shared.Tests` passed 1, failed 0, skipped 0. Duration 58 ms.
[x] The request for this refactor named those filters.

## 5. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 1.
[x] The printed plan lines are `BARE_ID` on `plan/online-search/issues/28-review.md`.
[x] Those lines name **Want-fulfillment** and **Append**.
[x] The measure line is `GraphQuery.ancestorIds` at 7 lines, lines 344-350 of `src/Shared/GraphQuery.fs`.

## 6. Next ticket

[x] The ticket Status is `doc`.
[x] [Projects overview](../../index.md) names [22 — Run sends = lines to Amble](22-run-sends-equals-lines-to-amble.md) as the next ticket.
