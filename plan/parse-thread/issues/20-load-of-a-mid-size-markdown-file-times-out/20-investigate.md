# 20 — Investigate: Load of a mid-size markdown File times out

Times are milliseconds. The host is Postgres through `CoreMailbox.createDbWithDataDir`. The post is `ParseThread.postParseOps`, which calls `CoreDoor.postGraphOnly`. Parse time is `DocumentPersistWrite.planParseFile`. Total is parse plus the post return plus the following `Notice.NodeParsed` turn.

Apply, projection, event write, and submission read are the four steps `CoreMailboxEvents.runBounded` wraps. Apply in the table is the time that wrapper waited. Ownership is `validateOwnershipSemantics` in `src/Shared/ChangeValidation.fs` during that apply. childOwnership is the time inside that function spent in `Node.childOwnership`. The call count is one call per parent-child edge on the graph after the ops are applied.

The 242-line file has 12 headings and 138 list items. This parse built 228 nodes and 480 ops: NewNode 228, SetClasses 150, Replace 101, SetUpdateTime 1. The 1,000-node parse has 1,042 lines, 21 headings, and 1,000 list items. It built 1,021 nodes and 2,565 ops: NewNode 1,021, SetClasses 1,021, Replace 522, SetUpdateTime 1.

| Nodes | Case | Ops | Parse | Apply | Projection | Event write | Submission read | Ownership | childOwnership | Total | Post |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 10008 | 242-line | 480 | 194 | 180 | 60 | 26 | 5 | 86 | 0.3 | 502 | Ok |
| 100008 | 242-line | 480 | 1202 | 749 | 74 | 28 | 4 | 716 | 3.4 | 2105 | Ok |
| 1000008 | 242-line | 480 | 14497 | 8001 | 0 | 35 | 3 | 9864 | 33.3 | 22555 | change processing timed out |
| 10236 | 1000-node | 2565 | 264 | 319 | 47 | 26 | 2 | 173 | 0.3 | 660 | Ok |
| 100236 | 1000-node | 2565 | 1201 | 800 | 37 | 21 | 3 | 734 | 3.0 | 2064 | Ok |
| 1000008 | 1000-node | 2565 | 15039 | 8040 | 0 | 5 | 1 | 8278 | 32.1 | 23085 | change processing timed out |

childOwnership calls, in the same row order: 10,669, 104,582, 1,043,713, 11,690, 105,603, 1,044,506.

At 1,000,008 nodes the apply wrapper returned at 8,001 ms and 8,040 ms with `change processing timed out`. The apply body kept running and finished at 9,900 ms and 8,431 ms. The projection column is 0 on those rows because the wrapper had already returned. The 10236-node row is the 1,000-node parse after the 242-line parse had landed on the 10,008-node graph. The 1,000,008-node rows stay at 1,000,008 because the timed-out apply was discarded.

## How the parts grow with N

The graph is a nested outline of fan-out 8 under a Directory named notes, in a Workspace named home. About one node in 23 also has a Ref under its grandparent. The shell around that outline is ROOT, TRASH, WORKSPACES, SYSTEM, the Workspace, the Directory, and two empty Unparsed File nodes.

- Ownership on the same 480-op parse: 86 ms, 716 ms, 9,864 ms. The node count grows by 10, then by 10. The check grows by about 8, then by about 14.
- The owner-index build inside that check: 38 ms, 392 ms, 4,959 ms. This is the part that grows with N. The function walks every parent-child pair in `childMap`, including when `childIdsScope` is set.
- The child-map scan that builds the pair list: 2 ms, 12 ms, 265 ms.
- `Node.childOwnership`: 0.3 ms, 3.4 ms, 33.3 ms. The function returns the edge ref. The call count is the edge count. This part stays small beside the index build.
- History apply on the same 480 ops: 26 ms, 17 ms, 19 ms. On the 2,565-op parse: 80 ms, 35 ms, 69 ms. History follows the op count.
- Projection when the post lands: 60 ms and 74 ms for the 242-line parse, 47 ms and 37 ms for the 1,000-node parse. At 1,000,008 nodes the apply bound returns first.
- Event write for the 242-line parse: 26 ms, 28 ms, 35 ms. The 1,000-node parse writes 26 ms and 21 ms when the post lands. The 5 ms row is the timed-out post, whose Change body stays out of the event log.
- Submission read: 5 ms, 4 ms, 3 ms, and 2 ms, 3 ms, 1 ms.
- Parse, outside the bound: 194 ms, 1,202 ms, 14,497 ms for the 242-line file, and 264 ms, 1,201 ms, 15,039 ms for the 1,000-node file.

Host ready, including the startup projection sweep, was 1 s, 9 s, and 96 s. That cost is once per process.

On a graph of about 100,000 nodes, adding the 1,021-node parse costs 734 ms in the ownership check and 800 ms in apply. Adding the 228-node parse costs 716 ms in the check and 749 ms in apply. The 8,000 ms bound stays above those posts. On a graph of about 1,000,000 nodes the same posts cross the bound inside the check.

## Scoped check with a maintained owner index

The prototype keeps a map from child id to every Owner parent. A Replace updates that map for the Owner edges it adds and the Owner edges it removes. The check then looks up the child ids in the Change. The full rebuild column is the cost of building that map from the whole `childMap` once. That rebuild is the maintenance cost of a fresh index, and it is the cost to avoid on each Change.

| Nodes | Case | Ownership | Index update | Scoped check | Full rebuild |
| --- | --- | --- | --- | --- | --- |
| 10008 | 242-line | 86 | 3 | 5 | 30 |
| 100008 | 242-line | 716 | 1 | 2 | 509 |
| 1000008 | 242-line | 9864 | 2 | 2 | 5181 |
| 10236 | 1000-node | 173 | 5 | 9 | 30 |
| 100236 | 1000-node | 734 | 3 | 4 | 381 |
| 1000008 | 1000-node | 8278 | 4 | 5 | 5148 |

The 30 ms rebuild is one build of the 10,008-node index, shared by both cases on that graph.

At 100,008 nodes the 242-line check goes from 716 ms to about 3 ms. That is about 200 times. The 1,021-node check goes from 734 ms to about 7 ms. That is about 100 times. At 1,000,008 nodes the check goes from about 10 s to about 4 ms. The saving is an order of magnitude at 10,000 nodes, and it widens as N grows.

Apply at 100,008 nodes is 749 ms, and 716 ms of that is the ownership check. A scoped lookup in place of that check leaves apply near the history time, about 20 ms, plus a few milliseconds for the lookup. That is more than ten times on the apply step. At 1,000,008 nodes the same replacement takes the step from the 8,000 ms bound down to a few tens of milliseconds.

`ownerParentByChild` stores one Owner parent per child. The prototype stores every Owner parent. A second Owner edge stays visible to the check.

## Other work on each Change

- `GraphBuild.appendChildren` ran 101 times on the 242-line parse and 522 times on the 1,000-node parse. `GraphBuild.fromNodes` ran 0 times. A Replace onto an empty child list takes the append path. That path updates `parentByChild` and `ownerParentByChild` for the new children. The measured history time stays with the op count.
- The parse path calls `validateOwnershipSemantics` with `childIdsScope` set. The function still builds the pair list from the whole `childMap` before it uses that scope.
- `GraphQuery.tryFindArtifactNameDuplicate` walks every node, and the full File and Directory placement scan walks every child edge. Both run when `childIdsScope` is absent. The parse post passes a scope, so those scans stay off this path.
- The projection plan reads the nodes named by the event. The event write stores the Change JSON. The submission read is one lookup by submission id. Those three stay in the bands above while the post lands.

## Empty graph

An earlier run used the same post on an empty graph. Those rows show how the post grows with the file. They hide the growth with N. The 242-line cold ops there were NewNode 267, Replace 105, SetClasses 150, and SetUpdateTime 1. The life file was not in that checkout. The generator in this run is a new stand-in with the same line, heading, and list counts, and a smaller node count.

| Case | Lines | Headings | List items | Nodes | Ops | Parse | Apply | Projection | Event write | Submission read | Total |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Cold, about 100 | 108 | 5 | 60 | 119 | 233 | 34 | 10 | 5 | 4 | 1 | 64 |
| Cold, about 230 | 242 | 12 | 138 | 267 | 523 | 11 | 19 | 8 | 5 | 0 | 47 |
| Cold, about 400 | 417 | 21 | 240 | 461 | 904 | 14 | 26 | 14 | 7 | 0 | 66 |
| Warm, about 100 | 108 | 5 | 60 | 5 | 224 | 53 | 9 | 5 | 3 | 0 | 75 |
| Warm, about 230 | 242 | 12 | 138 | 5 | 507 | 42 | 32 | 8 | 4 | 1 | 91 |
| Warm, about 400 | 417 | 21 | 240 | 5 | 879 | 84 | 26 | 13 | 8 | 0 | 135 |

On that empty graph, history apply and the ownership check split the 19 ms apply about in half. The ownership check was about 10 ms. An order of magnitude on a 19 ms step was out of reach. The large-graph table is the one that shows the check growing with N.
