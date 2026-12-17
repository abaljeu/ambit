# 20 — Timing: Load of a mid-size markdown File times out

Times are milliseconds. The host, the post, and the column meanings match [20 — Investigate](20-investigate.md). This run is the scoped check: `validateOwnershipSemantics` reads `Graph.ownerParentsByChild` for the children in the Change.

The 242-line file is 12 headings, 138 list items, 228 nodes, and 480 ops. The 1,000-node file is 21 headings, 1,000 list items, 1,021 nodes, and 2,565 ops. Each pair is posted onto a fresh graph of the size in the Nodes column. The 1,000-node row is that graph after the 242-line post has landed.

Before is the investigate run. After is this run. History before is the history-apply sentence in that file.

| Nodes | Case | Own before | Own after | Apply before | Apply after | History before | History after | Post before | Post after |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 10008 | 242-line | 86 | 6 | 180 | 31 | 26 | 16 | Ok | Ok |
| 100008 | 242-line | 716 | 6 | 749 | 25 | 17 | 13 | Ok | Ok |
| 1000008 | 242-line | 9864 | 84 | 8001 | 128 | 19 | 14 | change processing timed out | Ok |
| 10236 | 1000-node | 173 | 64 | 319 | 125 | 80 | 37 | Ok | Ok |
| 100236 | 1000-node | 734 | 28 | 800 | 163 | 35 | 102 | Ok | Ok |
| 1000236 | 1000-node | 8278 | 31 | 8040 | 190 | 69 | 72 | change processing timed out | Ok |

The 1,000-node row at one million nodes is 1,000,236 nodes because the 242-line post landed. In the before run that post was discarded, so both one-million rows stayed at 1,000,008.

## After, remaining columns

| Nodes | Case | Ops | Parse | Projection | Event write | Submission read | Total |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 10008 | 242-line | 480 | 128 | 60 | 11 | 5 | 229 |
| 100008 | 242-line | 480 | 1849 | 14 | 6 | 2 | 1885 |
| 1000008 | 242-line | 480 | 24009 | 207 | 6 | 2 | 24157 |
| 10236 | 1000-node | 2565 | 216 | 40 | 21 | 2 | 367 |
| 100236 | 1000-node | 2565 | 1823 | 43 | 11 | 2 | 2001 |
| 1000236 | 1000-node | 2565 | 27480 | 217 | 11 | 2 | 27686 |

Submission read is the sum of two submission lookups in the post. `fromNodes` calls during these posts: 0.

## Index update and a removal rebuild

Index update is the time spent writing `ownerParentsByChild` inside `appendChildren` during that apply. The removal rebuild is `Graph.fromNodes` after one Owner edge is dropped from a child list, measured once on the seed graph before the posts.

| Nodes | 242-line index | 1000-node index | Removal rebuild |
| --- | --- | --- | --- |
| 10008 | 0.8 | 2.7 | 151 |
| 100008 | 0.9 | 4.4 | 1444 |
| 1000008 | 1.2 | 5.8 | 22060 |

Each post returns Ok, including both posts on the 1,000,008-node graph. Ownership on the 242-line file is 6 ms, 6 ms, and 84 ms. Before, that check was 86 ms, 716 ms, and 9,864 ms. Apply at 100,008 nodes is 25 ms and 163 ms. Before, it was 749 ms and 800 ms. At 1,000,008 nodes apply is 128 ms and 190 ms.

The index update stays with the op count: about 1 ms on the 242-line file and 3 ms to 6 ms on the 1,000-node file. The removal rebuild grows with the graph: 151 ms, 1,444 ms, and 22,060 ms. The parse posts use the append path, so that rebuild stays off this post.

Parse stays outside the bound and still grows with the graph. At 1,000,008 nodes parse is 24,009 ms and 27,480 ms, so it is almost all of the total. The 8,000 ms bound wraps the change steps, and those steps return Ok.

The timed tree is 818819d5133265c0a8e82b9c66f7f50f87313fac. The next commit on the branch moves the same `fromNodes` and `appendChildren` folds into helpers. `validateOwnershipSemantics` is unchanged between those commits.
