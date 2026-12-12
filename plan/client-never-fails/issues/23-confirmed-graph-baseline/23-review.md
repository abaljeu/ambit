# 23 — Confirmed-graph baseline

Ticket: [[23-confirmed-graph-baseline-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

## 1. Standards

- `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
- The scan prints `src/Shared/History.fs::internal: lines 395-396 (2 lines)`. That binding is under the 40-line limit. The scanner treats `let internal` as the name `internal`, so the line measures `marksOwningPersist`. `Op.withoutCreatedNodes` is 18 lines. `ResidentProjection.undoAllPending` is 23 lines. `SyncLogic.undoPendingGraph` is 21 lines.
- No added F# line is over 100 characters. The scan prints no glossary phrase and no bare id.
- **Hard** — `Op.applyAllowed` in `src/Shared/History.fs` is 84 lines. On `origin/staging` the same function is 79 lines. The limit is 40 lines per function. Rule: [[.agents/rules/fsharp-source.md]], "40 lines or less per function."

## 2. Spec

The ticket names no story in the spec. This score uses the One job and the Design list.

- The echo path holds. `Op.applyAllowed` returns `ApplyResult.Unchanged` when the Graph already holds the id. ``creation echo keeps later edits`` reads that same Header, including text, classes, and name, and it reads both Events in `pending`.
- No second Graph is added. `Op.invertAll` is unchanged.
- **Partial** — A reapplied `Op.NewNode` keeps text, classes, and name, and it stamps a new `updateTime`. `ResidentProjection.undoAllPending` removes the Node. `SyncLogic.reapplyLeftoverPending` applies the creation again. `Op.applyAllowed` calls `Node.Create` with `NodeUpdateTime.now ()` in `src/Shared/Model.fs`. The One job says a reapplied Node creation keeps that Node's Header. A Header is every field of the Node except its Children. `Op.NewNode` carries the id and the text, and it carries no `updateTime`.
- **Wrong** — `Op.withoutCreatedNodes` in `src/Shared/History.fs` removes the Node from `nodes`, `childMap`, `parentByChild`, and `ownerParentByChild`, and the parent's child list still holds that id. `ResidentProjection.undoAllPending` calls it when `ResidentProjection.applyOps` on `Op.invertAll` returns `ApplyResult.Invalid`. That invalid result discards the inverse batch, so the created Node is still a child. `SyncLogic.reapplyLeftoverPending` applies `Op.NewNode` and the attach `Op.Replace` again, and the parent's child list holds the created id twice. `SyncLogic.undoPendingGraph` calls `Op.withoutCreatedNodes` after the same Invalid result. `Op.undo` for `Op.NewNode` removes the Node and then calls `Graph.fromNodes`, which rebuilds `parentByChild` from the child lists.

## 3. Arch

The edits stay in the functions the ticket names. Notice apply in the module map names `src/Shared/SyncLogic.fs` for undo and replay.

- No findings.

## 4. Tests

- ``creation echo keeps later edits`` in `tests/Shared.Tests/SyncLogicTests.fs` calls `SyncLogic.applySyncResponse` through `requireSync`. It reads the created Node's text, classes, name, the whole Header, and `ClientSyncState.pending`.
- ``creation undo in the Poll reconcile`` in `tests/Shared.Tests/SyncLogicTests.fs` calls `SyncLogic.applySyncResponse` and reads the Header and the parent's child list. The expected Header is `{ made with updateTime = header.updateTime }`. That check accepts any `updateTime`.
- ``creation undo in the catch-up baseline`` in `tests/Shared.Tests/AckReconcileTests.fs` calls `SyncLogic.reconcileExternalAck` and reads `catchUp.graph`. The created id is absent from `nodes`. The parent's child list is empty.
- The six existing tests named in Outputs are present and unchanged in what they assert.
- `scripts/agent-test.sh --filter` for those nine tests on `tests/Shared.Tests` printed `Passed!  - Failed:     0, Passed:     9, Skipped:     0, Total:     9`.
- This run used that targeted filter. `scripts/check-test.sh` was not run.

## 5. Miss

- **Partial** — the reapplied Header's `updateTime` in `Op.applyAllowed` (`src/Shared/History.fs`) and `Node.Create` (`src/Shared/Model.fs`). The test belongs in ``creation undo in the Poll reconcile`` in `tests/Shared.Tests/SyncLogicTests.fs`. The assertion compares the Header the client made, including `updateTime`.
- **Wrong** — `Op.withoutCreatedNodes` (`src/Shared/History.fs`) leaves the created id in the parent's child list. `ResidentProjection.undoAllPending` (`src/Shared/ResidentProjection.fs`) and `SyncLogic.undoPendingGraph` (`src/Shared/SyncLogic.fs`) call it after an Invalid inverse. The test belongs in `tests/Shared.Tests/SyncLogicTests.fs`, at `SyncLogic.applySyncResponse`. Pending holds one attached Node creation that is on the Graph and one `Op.SetText` whose old text is absent. A Server `Op.Replace` changes another child of that parent. The parent's child list then holds the created id once.
- **Test** — ``creation undo in the Poll reconcile`` in `tests/Shared.Tests/SyncLogicTests.fs` checks `{ made with updateTime = header.updateTime }`. Outputs say the Header the client made.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

The PR body has no Found elsewhere list.

- No findings.

## Fix brief

Read:

- `Op.undo` in `src/Shared/History.fs`
- `Op.applyAllowed` in `src/Shared/History.fs`
- `Node.Create` and `NodeUpdateTime.now` in `src/Shared/Model.fs`
- `GraphBuild.addDetachedNode` and `GraphBuild.fromNodes` in `src/Shared/GraphBuild.fs`
- `GraphMutate.replace` in `src/Shared/GraphMutate.fs`

Change:

- `Op.withoutCreatedNodes` in `src/Shared/History.fs`
- `ResidentProjection.undoAllPending` in `src/Shared/ResidentProjection.fs`
- `SyncLogic.undoPendingGraph` in `src/Shared/SyncLogic.fs`
- ``creation undo in the Poll reconcile`` in `tests/Shared.Tests/SyncLogicTests.fs`

Test helpers:

- `requireSync`, `graphAfterOps`, and `pendingChange` in `tests/Shared.Tests/SyncLogicTests.fs`
- `ClientSyncState.create` in `src/Shared/ActorLive.fs`
- `Graph.create`, `Graph.newNode`, `Graph.replace`, and `Graph.children` in `src/Shared/GraphOps.fs`
- `EventIdFixtures.storedId` in `tests/Shared.Tests/EventIdFixtures.fs`
- `clientState`, `sending`, and `expectApplied` in `tests/Shared.Tests/AckReconcileTests.fs`
