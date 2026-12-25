# 21 — Warm markdown reload times out

Ticket: [[21-warm-markdown-reload-times-out-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [21: Warm markdown reload times out](https://github.com/abaljeu/ambit/pull/749) against `origin/staging`, through `2de9034d`.

A non-append `GraphMutate.replace` in [Graph mutate](../../../../src/Shared/GraphMutate.fs) now calls `GraphBuild.replaceChildren`. An append still calls `GraphBuild.appendChildren`. `replaceChildren` in [Graph build](../../../../src/Shared/GraphBuild.fs) writes `childMap` for the edited parent, then rewrites `parentByChild`, `ownerParentByChild`, `ownerParentsByChild`, and `node.owner` for the children named by the old list and the new list. `focus` stays. Root owner stays root.

When a child leaves the edited parent and `parentByChild` still names that parent, `dropOrphanParents` calls `remainingStructural`. That helper `Map.fold`s every loaded child list in `childMap`. A reorder or a mid-list insert leaves `orphans` empty and skips that walk. A warm markdown reparse that deletes a line, or that replaces a line with a new NodeId, removes children, so that walk runs.

## 1. Standards

- **Hard** — [F# source](../../../../.agents/rules/fsharp-source.md) says hot paths avoid O(nodes) full-graph scans, and a per-op full scan is quadratic across a parse tail. `remainingStructural` in Graph build walks every loaded child list in `childMap` whenever a Replace removes a child whose recorded parent is the edited parent. One such Replace on a 300,366-node loaded tree took 210 ms. Forty such Replaces took 6,089 ms. Forty such Replaces on a 1,000,366-node loaded holder took 28,180 ms.
- **Judgement** — Mysterious Name in [Smell baseline](../../../context/SMELLS.md). `updateChildOwners` in Graph build takes `oldKids` and never reads it. The owner rewrite uses `newKids` and the current `ownerParentsByChild` list.
- `python3 scripts/standards-scan.py --diff origin/staging` printed no lines. Exit code 0.
- `idsOf` is lines 412–414 (3 lines).
- `firstIndexOf` is lines 415–417 (3 lines).
- `ownerEdgesTo` is lines 418–427 (10 lines).
- `countsOfOwners` is lines 428–435 (8 lines).
- `ownerListFromCounts` is lines 438–443 (6 lines).
- `remainingStructural` is lines 444–464 (21 lines).
- `setPresentParents` is lines 465–478 (14 lines).
- `dropOrphanParents` is lines 479–492 (14 lines).
- `updateReplacedParents` is lines 493–509 (17 lines).
- `writeOwnerMaps` is lines 510–521 (12 lines).
- `updateChildOwners` is lines 522–539 (18 lines).
- `setOwnerField` is lines 540–559 (20 lines).
- `setReplacedOwners` is lines 560–570 (11 lines).
- `replaceOwnerMaps` is lines 571–589 (19 lines).
- `replaceChildren` is lines 595–627 (33 lines).
- `GraphBuild.fs` is 647 lines. `origin/staging` holds 431 lines.

## 2. Spec

- **Partial** — One job of [21 — Warm markdown reload times out](21-warm-markdown-reload-times-out-ticket.md): Parse of a File Node whose markdown already has outline children finishes with the Nodes built. `replaceOps` in [Document cold parse](../../../../src/Shared/documents/DocumentColdParse.fs) emits `Op.Replace` with non-empty `remainingOld` when a warm reparse drops or remints outline children. Each such Replace calls `remainingStructural`. Forty removal Replaces on a 300,366-node loaded tree took 6,089 ms, against `ChangeProcessingTimeoutMs` 8000 in [Core mailbox events](../../../../src/Server/Core/CoreMailboxEvents.fs). Forty removal Replaces on a 1,000,366-node loaded holder took 28,180 ms.
- **Partial** — Process item 2 asks for an incremental update of every derived index. `replaceChildren` updates the named children in place on a reorder. A removal still scans `childMap`.
- Equivalence on a small Graph holds. ``Graph.replace matches fromNodes for non-append child-list edits`` and a loaded-graph removal probe both matched `Graph.fromNodes` on `nodes`, `childMap`, `parentByChild`, `ownerParentByChild`, and `ownerParentsByChild`. `node.owner` follows `ownerParentByChild`, a child with no Owner edge keeps its prior owner, and root owner stays root. `replaceChildren` keeps `focus`. `Graph.fromNodes` writes `focus = None`.

## 3. Arch

- No findings.

## 4. Tests

- **Partial** — ``warm nested parse Replace Change stays responsive`` in [Graph replace index tests](../../../../tests/Shared.Tests/GraphReplaceIndexTests.fs) builds `nestedWarmChange` by reversing each branch list and the document-root list. Those Replace ops keep the same child ids, so `orphans` stays empty and `remainingStructural` stays uncalled. `graphWithFiller` adds 20,000 nodes through `Graph.fromNodes` with the create-time `childMap`, so those filler nodes stay off `childMap`. The 300 ms bound therefore measures the reorder path on a small loaded `childMap`.
- ``Graph.replace matches fromNodes for non-append child-list edits`` calls `Graph.replace` through a removal, an empty child list, a reorder, a mid-list insert, Owner to Ref, Ref to Owner, a remaining Ref under another parent, two Owner parents, removing the last Owner edge, a self-Ref, and a duplicate child id. `assertMatchesFromNodes` compares `nodes`, `childMap`, `parentByChild`, `ownerParentByChild`, `ownerParentsByChild`, `root`, and `focus` with `Graph.fromNodes`. The Graph is the seed of two parents and three children.
- Both named tests call `Graph.replace`, `Graph.fromNodes`, `Graph.addDetachedNode`, `Graph.children`, `Graph.create`, and `Ev.apply`. Those are the Shared definitions.
- The 300 ms wall-clock assert matches Outputs of this ticket. [TDD](../../../../.agents/skills/tdd/SKILL.md) keeps a time limit only when the spec names that time. The reorder path finished well under 300 ms on this run. The same bound would miss a removal walk on a large loaded `childMap`.
- `requireReplaced`, `addDetached`, `attach`, `replaceAll`, `reindex`, `assertMatchesFromNodes`, `seedParents`, `graphWithFiller`, `nestedWarmChange`, and `applied` live in `tests/Shared.Tests/GraphReplaceIndexTests.fs`.
- `Graph.create`, `Graph.addDetachedNode`, `Graph.replace`, `Graph.children`, `Graph.fromNodes`, `Graph.rootId`, and `Graph.workspacesId` live in `src/Shared/GraphOps.fs`.
- `Node.Create`, `NodeId.New`, `ChildNode.owner`, and `ChildNode.reference` live in `src/Shared/Model.fs`.
- `Ev.apply` lives in `src/Shared/History.fs`.
- `scripts/check-test.sh 2754` printed `DONE` and `/tmp/ambit-full-suite-20261225-143157.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 853, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1996, skipped 4, failed 0. The skips are ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, ``recover silently drops a stale Replace and freezes the parent's children empty``, and ``listForPush without git still returns walk``.
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph.replace matches fromNodes|FullyQualifiedName~warm nested parse Replace" shared` passed 2.
- `scripts/agent-test.sh --filter FullyQualifiedName~LargeChangeApply shared` passed 6.
- `scripts/agent-test.sh --filter FullyQualifiedName~ownerParentsByChild shared` passed 1.
- `scripts/agent-test.sh --filter "FullyQualifiedName~Graph parent indexes" shared` passed 1.

## 5. Miss

- **Partial** — One job of 21 — Warm markdown reload times out. A warm Replace that removes children still walks `childMap` in `remainingStructural` in `src/Shared/GraphBuild.fs`. The test that belongs here is ``warm nested parse Replace Change stays responsive`` in `tests/Shared.Tests/GraphReplaceIndexTests.fs`, rewritten so the Change removes old children on a Graph whose `childMap` holds the large node set.
- **Partial** — Process item 2 of 21 — Warm markdown reload times out. `replaceChildren` in `src/Shared/GraphBuild.fs` still scans `childMap` on that removal. The test that belongs here is the same warm nested Replace test, plus ``Graph.replace matches fromNodes for non-append child-list edits`` on that loaded Graph.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `appendChildren` in Graph build prepends each appended Owner parent onto `ownerParentsByChild`. `fromNodes` folds parents in id order, so a second Owner parent whose id is lower than the first can leave that list in a different order from `fromNodes`.
- **Fix.** Make `addAppendedOwnerParents` insert the parent in the same descending-id order `fromNodes` uses.
- Accepted as a pre-existing append-path order difference. This ticket's `replaceChildren` rebuilds that list through `ownerListFromCounts`.
- **Problem.** Non-append `GraphMutate.replace` used to call `fromNodes`, which also ran `ensureRootKind`, `ensureWorkspacesNode`, `ensureSystemNode`, and `ensureTrashNode`. The append path already skipped those helpers.
- **Fix.** Leave live Replace on the incremental path. Decode and snapshot still call `fromNodes`.
- Accepted. Live append already skipped those helpers. Decode and snapshot still call `fromNodes`.

## Fix brief

- Read `replaceChildren`, `remainingStructural`, `dropOrphanParents`, `updateReplacedParents`, `setPresentParents`, and `appendChildren` in `src/Shared/GraphBuild.fs`.
- Read `replace` in `src/Shared/GraphMutate.fs`.
- Read `replaceOps` in `src/Shared/documents/DocumentColdParse.fs`.
- Change `remainingStructural` so a removal finds a remaining structural parent without walking every loaded child list.
- Change ``warm nested parse Replace Change stays responsive`` in `tests/Shared.Tests/GraphReplaceIndexTests.fs` so the Change removes old children, and so the large node set is present in `childMap`.
- Keep ``Graph.replace matches fromNodes for non-append child-list edits`` as the equivalence seam, and add the loaded-graph removal case to that file.
