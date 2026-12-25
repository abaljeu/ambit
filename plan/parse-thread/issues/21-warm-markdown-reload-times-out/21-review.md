# 21 — Warm markdown reload times out

Ticket: [[21-warm-markdown-reload-times-out-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [21: Warm markdown reload times out](https://github.com/abaljeu/ambit/pull/749) against `origin/staging`, through `5a5e99c1`.

A non-append `GraphMutate.replace` in [Graph mutate](src/Shared/GraphMutate.fs) calls `GraphBuild.replaceChildren`. An append still calls `GraphBuild.appendChildren`. `replaceChildren` in [Graph build](src/Shared/GraphBuild.fs) writes `childMap` for the edited parent, then rewrites `parentsByChild`, `parentByChild`, `ownerParentByChild`, `ownerParentsByChild`, and `node.owner` for the children named by the old list and the new list. `parentsByChild` maps each child to every structural parent and that parent's first index. A removal reads the lowest remaining parent from that map. `focus` stays. Root owner stays root.

`fromNodes`, `fromExtracted`, `reindex`, and `Graph.create` fill `parentsByChild` in `buildParentMaps`. `addDetachedNode` and `newNode` add a Loaded empty `childMap` key and leave `parentsByChild` unchanged. History undo of `NewNode`, Document assembly, Snapshot, Serialization, Resident projection, Graph span, Database projection, and [Graph child-map helpers](tests/Shared.Tests/GraphChildMapHelpers.fs) rebuild through `fromNodes` or `fromExtracted`. `{ graph with }` copies that change `nodes` or `focus` keep `parentsByChild`.

## 1. Standards

- **Judgement** — Duplicated Code in [Smell baseline](plan/context/SMELLS.md). `addAllStructuralEdges` in Graph build records every structural parent and first index while folding `childMap`. `addParentEdgesFrom` in the same file records that same edge while appending or replacing one parent list.

```
    let private addAllStructuralEdges parentId (kids: ChildNode list) acc =
        kids
        |> List.indexed
        |> List.fold
            (fun a (i, child) ->
                let parents =
                    Map.tryFind child.id a |> Option.defaultValue Map.empty
                if Map.containsKey parentId parents then
                    a
                else
                    Map.add child.id (Map.add parentId i parents) a)
            acc
```

```
    let private addParentEdgesFrom
        (parentId: NodeId)
        (startIndex: int)
        (kids: ChildNode list)
        (parentsByChild: Map<NodeId, Map<NodeId, int>>)
        =
        kids
        |> List.indexed
        |> List.fold
            (fun acc (i, child) ->
                let parents =
                    Map.tryFind child.id acc |> Option.defaultValue Map.empty
                if Map.containsKey parentId parents then
                    acc
                else
                    Map.add child.id (Map.add parentId (startIndex + i) parents) acc)
            parentsByChild
```

- **Judgement** — Argument Count in Smell baseline. `updateChildOwners` in Graph build takes `parentId`, `childId`, `newKids`, `one`, and `many`.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan of the source diff printed no F# size or glossary line.
- `addAllStructuralEdges` is lines 78–90 (13 lines).
- `addParentEdgesFrom` is lines 346–363 (18 lines).
- `dropParentEdges` is lines 364–381 (18 lines).
- `lowestStructuralParent` is lines 382–389 (8 lines).
- `refreshParentByChild` is lines 390–402 (13 lines).
- `appendChildren` is lines 461–491 (31 lines). On `origin/staging` it is lines 385–411 (27 lines).
- `idsOf` is lines 492–494 (3 lines).
- `ownerEdgesTo` is lines 495–504 (10 lines).
- `writeOwnerMaps` is lines 521–532 (12 lines).
- `updateChildOwners` is lines 533–549 (17 lines).
- `setOwnerField` is lines 550–569 (20 lines).
- `setReplacedOwners` is lines 570–580 (11 lines).
- `replaceOwnerMaps` is lines 581–592 (12 lines).
- `replaceChildren` is lines 598–630 (33 lines).
- `GraphBuild.fs` is 650 lines. `origin/staging` holds 431 lines.

## 2. Spec

- No findings.
- One job of [21 — Warm markdown reload times out](21-warm-markdown-reload-times-out-ticket.md) holds on this range. A non-append Replace updates the Graph indexes in place. ``warm nested parse Replace Change stays responsive`` applies a Change whose `Op.Replace` ops carry non-empty old lists, then asserts elapsed time stays under 300 ms.
- The Process line that asks for an incremental update of every derived index holds. `replaceChildren` walks the old list and the new list. Graph build has no `Map.fold` of `childMap` on that path. The result matches `GraphBuild.fromNodes` on `nodes`, `childMap`, `parentByChild`, `parentsByChild`, `ownerParentByChild`, and `ownerParentsByChild`.
- `replaceChildren` keeps `graph.focus`. `fromNodes` writes `focus = None`. Ticket Inputs name both facts.
- Ticket Inputs name `parentsByChild` as the map from each child to every structural parent and that parent's first index.
- After `replaceChildren`, `parentByChild`, `parentsByChild`, `ownerParentByChild`, `ownerParentsByChild`, `node.owner`, `childMap`, and root owner match `Graph.fromNodes` across removal, empty list, reorder, mid-list insert, Owner to Ref, Ref to Owner, a remaining Ref, two Owner parents, removing the last Owner edge, a self-Ref, a duplicate child id, and dropping the lowest of two structural parents.

## 3. Arch

- No findings.
- Story path 17 **Emit Changes** still posts File parse ops through [Parse thread](src/Server/ParseThread.fs) `postParseOps` and the Graph-only Change door. The index update stays in Graph mutate and Graph build.

## 4. Tests

- No findings.
- ``Graph.replace matches fromNodes for non-append child-list edits`` in [Graph replace index tests](tests/Shared.Tests/GraphReplaceIndexTests.fs) calls `Graph.replace` through a removal, an empty child list, a reorder, a mid-list insert, Owner to Ref, Ref to Owner, a remaining Ref under another parent, two Owner parents, removing the last Owner edge, a self-Ref, a duplicate child id, dropping the lowest of two structural parents, and a removal on a Graph whose `childMap` holds 2,000 loaded filler nodes. `assertMatchesFromNodes` compares `nodes`, `childMap`, `parentByChild`, `parentsByChild`, `ownerParentByChild`, `ownerParentsByChild`, `root`, and `focus` with `Graph.fromNodes`.
- ``warm nested parse Replace Change stays responsive`` in Graph replace index tests warms up, then applies a Change whose `Op.Replace` ops carry non-empty old lists on a Graph whose `childMap` holds 20,000 loaded filler nodes. The fact drops a leaf and a branch, keeps the loaded filler keys on `childMap`, matches `Graph.fromNodes`, and asserts elapsed time stays under 300 ms. Outputs of 21 — Warm markdown reload times out name `Change.apply`. The fact calls `Ev.apply`, which applies `EventBody.Change`.
- Both named tests call `Graph.replace`, `Graph.fromNodes`, `Graph.addDetachedNode`, `Graph.children`, `Graph.create`, and `Ev.apply`. Those are the Shared definitions.
- The two-Owner append in ``Graph.replace matches fromNodes for non-append child-list edits`` checks list length 2, then a later `replaceChildren` matches `fromNodes`. An append of a lower Owner parent after a higher Owner parent can leave `ownerParentsByChild` in a different order from `fromNodes`. That order is the Found elsewhere append path.
- `requireReplaced`, `addDetached`, `attach`, `replaceAll`, `reindex`, `assertMatchesFromNodes`, `seedParents`, `graphWithLoadedFiller`, `nestedWarmChange`, and `applied` live in `tests/Shared.Tests/GraphReplaceIndexTests.fs`.
- `Graph.create`, `Graph.addDetachedNode`, `Graph.replace`, `Graph.children`, `Graph.fromNodes`, `Graph.rootId`, and `Graph.workspacesId` live in [Graph ops](src/Shared/GraphOps.fs).
- `Node.Create`, `NodeId.New`, `ChildNode.owner`, and `ChildNode.reference` live in [Model](src/Shared/Model.fs).
- `Ev.apply` lives in [History](src/Shared/History.fs).
- `scripts/check-test.sh 2705` printed `DONE` and `/tmp/ambit-full-suite-20261225-145644.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 853, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1996, skipped 4, failed 0. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``recover silently drops a stale Replace and freezes the parent's children empty``, and ``listForPush without git still returns walk``.
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph.replace matches fromNodes|FullyQualifiedName~warm nested parse Replace" shared` passed 2.
- `scripts/agent-test.sh --filter FullyQualifiedName~LargeChangeApply shared` passed 6.
- `scripts/agent-test.sh --filter FullyQualifiedName~ownerParentsByChild shared` passed 1.
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph parent indexes" shared` passed 1.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `appendChildren` in Graph build prepends each appended Owner parent onto `ownerParentsByChild`. `fromNodes` folds parents in id order, so a second Owner parent whose id is lower than the first can leave that list in a different order from `fromNodes`. A probe that appended the lower parent after the higher parent showed that order difference. `parentsByChild`, `parentByChild`, `ownerParentByChild`, and `node.owner` still matched. A later `replaceChildren` restored the `fromNodes` order.
- **Fix.** Make `addAppendedOwnerParents` insert the parent in the same descending-id order `fromNodes` uses.
- Accepted as a pre-existing append-path order difference. This ticket's `replaceChildren` rebuilds that list through `ownerListFromCounts`.
- **Problem.** Non-append `GraphMutate.replace` used to call `fromNodes`, which also ran `ensureRootKind`, `ensureWorkspacesNode`, `ensureSystemNode`, and `ensureTrashNode`. The append path already skipped those helpers.
- **Fix.** Leave live Replace on the incremental path. Decode and snapshot still call `fromNodes`.
- Accepted. Live append already skipped those helpers. Decode and snapshot still call `fromNodes`.
- **Problem.** [Parse thread spec](plan/parse-thread/spec.md) leaves `parentsByChild` unnamed.
- **Fix.** Name `parentsByChild` in the spec as the map from each child to every structural parent and that parent's first index.
- Accepted as a spec naming gap. Ticket Inputs of 21 — Warm markdown reload times out now name `parentsByChild`. The doc step can name the field on the spec.
