# 31 — Split test crashes on the new line

Ticket: [[31-split-test-crashes-on-the-new-line-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` calls `ResidentProjection.applyOpsForSync`. `Map.tryFind suffixId next.graph.nodes` is `None`. The child list is `[helloId; suffixId; sibId]`. The text of `helloId` is `hel`. Product code is the same. Miss is empty, so the next step is refactor.

Projects overview keeps 11 — Type while others change as the next ticket. That row stays at the top.

## 1. Standards

1. **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 1. It printed four bare-id lines in `31-investigate.md`. Line 42 names [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) beside `(#715)`. Line 48 names [11 — Type while others change](../11-type-while-others-change/11-type-while-others-change-ticket.md) beside `(#726)` twice. Each of those sentences includes the ticket name. The Evidence sentence is the finding below. The scan printed no glossary phrase, no long source line, and no file-size hit. The F# change is the one assertion in `tests/Shared.Tests/SplitOriginTraceTests.fs`.
2. **Ticket number.** **Hard.** The Evidence section of `31-investigate.md` says `Ticket 31 is later in the list`. That sentence names 31 — Split test crashes on the new line by number only. Rule: [[.agents/rules/refer-by-name.md]], "Never identify anything only by number. Always include a name." The file has no function. The refactor step adds the name. The change is words only.

## 2. Spec

1. **One job.** No findings. The ticket names no story in `spec.md`. The shared test of a server merge after a pending split passes. `suffixId` is absent from `nodes`. The child list holds that id. The Catch-up section of [Multi-client sync](../../../../doc/current/sync-mvp.md) records the reason: `ResidentProjection.undoOnePendingEvent` removes a Node created by `Op.NewNode`, and `GraphMutate.replace` keeps an introduced child id when the Header is absent.

## 3. Arch

1. No findings. The diff adds no module and moves no story path in `arch.md`. The F# edit is the assertion in ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs`. Arch section 2 lists other test files for the Graph model path. This ticket sits outside that list.

## 4. Tests

1. **Full suite.** `scripts/check-test.sh 2729` printed `DONE` and `/tmp/ambit-full-suite-20261212-222814.log`. `tests/Server.Tests`: Failed 0, Passed 840, Skipped 1. `tests/Shared.Tests`: Failed 0, Passed 1966, Skipped 4.
2. **Named test.** ``applyOpsForSync Replace mismatch undoes all pending then applies the Server merge`` in `tests/Shared.Tests/SplitOriginTraceTests.fs` calls `ResidentProjection.applyOpsForSync`. It expects the child list `[helloId; suffixId; sibId]`, the text `hel` on `helloId`, and `Map.tryFind suffixId next.graph.nodes` equal to `None`.
3. **Helpers.** The test uses these helpers.
   - `zoomHelloSib` and `middleSplitOps` in `tests/Shared.Tests/SplitOriginFixtures.fs`
   - `expectChanged`, `pendingSplit`, and `owned` in `tests/Shared.Tests/SplitOriginTraceTests.fs`
   - `ModelBuilder.createNodes` in `src/Shared/ModelBuilder.fs`
   - `ChildNode.owners` in `src/Shared/Model.fs`
   - `ChildListWire.replace` in `src/Shared/ChildListWire.fs`
   - `ChangeValidation.applyOps` in `src/Shared/ChangeValidation.fs`
   - `ResidentProjection.emptyPending` and `ResidentProjection.applyOpsForSync` in `src/Shared/ResidentProjection.fs`
   - `Graph.create`, `Graph.replace`, and `Graph.children` in `src/Shared/GraphOps.fs`
   - `buildSiteMapFrom` in `src/Shared/ViewModelSiteMap.fs`

## 5. Miss

1. No findings.

## 6. Found elsewhere

1. No findings. The pull request body lists Summary and Tests.
