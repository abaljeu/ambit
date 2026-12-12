# 31 — Split test crashes on the new line

Check: pass

Ticket: [31 — Split test crashes on the new line](31-split-test-crashes-on-the-new-line-ticket.md)

Spec: [Client never fails on server data](../../spec.md)

Arch: [Client never fails on server data architecture](../../arch.md)

Review: [31 — Review](31-review.md)

## Stage

[x] Stage is refactor in [CONTEXT.md](CONTEXT.md).
[x] Status is `doc`.

## 1. Evidence name

[x] The Evidence sentence in [31 — Investigate](31-investigate.md) names 31 — Split test crashes on the new line.
[x] The rule is [Refer by name](.agents/rules/refer-by-name.md): a number carries its name.
[x] The sentence is words only. Product code stays as staging left it.

## 2. One assertion

[x] The open diff is one line in ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs`.
[x] Line 216 is `Assert.Equal(None, Map.tryFind suffixId next.graph.nodes)`.
[x] The child list stays `[helloId; suffixId; sibId]`. The text of `helloId` stays `hel`.
[x] That `Map.tryFind` on `nodes` is the only such call in `tests/Shared.Tests`.
[x] The test is lines 193–217 (25 lines).

## 3. Behavior held

[x] `ResidentProjection.applyOpsForSync` stays as staging left it.
[x] `GraphMutate.replace` keeps an introduced child id when the Header is absent.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 1.
[x] The printed kind is `BARE_ID`. Each printed sentence already names its ticket.
[x] `31-investigate.md` line 42 prints the pull-request number beside 23 — Confirmed-graph baseline.
[x] `31-investigate.md` line 48 prints the pull-request number twice beside 11 — Type while others change.
[x] `31-review.md` line 13 prints those same pull-request numbers. 31 — Review records those sentences as named.

## 5. Tests

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~applyOpsForSync Replace mismatch" shared` passed 1, failed 0.
[x] The filter covers ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge``.
[x] The full suite stayed unrun.

## 6. Overview

[x] [Projects overview](../../../index.md) keeps [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md) as the next ticket. That row stays at the top.
