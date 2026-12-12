# 20 — Investigate: Load of a mid-size markdown File times out

Times are milliseconds. The host is Postgres through `CoreMailbox.createDbWithDataDir`, and the post is `ParseThread.postParseOps` in `src/Server/ParseThread.fs` (line 241), which calls `CoreDoor.postGraphOnly`. Parse time is `DocumentPersistWrite.planParseFile`. Total is parse plus the post return plus the following `Notice.NodeParsed` turn, which is when the projection runs.

| Case | Lines | Headings | List items | Nodes | Ops | Parse | Apply | Projection | Event write | Submission read | Total |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Cold, about 100 | 108 | 5 | 60 | 119 | 233 | 34 | 10 | 5 | 4 | 1 | 64 |
| Cold, about 230 | 242 | 12 | 138 | 267 | 523 | 11 | 19 | 8 | 5 | 0 | 47 |
| Cold, about 400 | 417 | 21 | 240 | 461 | 904 | 14 | 26 | 14 | 7 | 0 | 66 |
| Warm, about 100 | 108 | 5 | 60 | 5 | 224 | 53 | 9 | 5 | 3 | 0 | 75 |
| Warm, about 230 | 242 | 12 | 138 | 5 | 507 | 42 | 32 | 8 | 4 | 1 | 91 |
| Warm, about 400 | 417 | 21 | 240 | 5 | 879 | 84 | 26 | 13 | 8 | 0 | 135 |

The cold rows are the first Parse of an empty File Node. The text is generated to the shape of `decluttering.md`: the 242-line file has 12 headings and 138 nested list items, and it builds 267 Nodes. The life file itself was not in this checkout. An earlier run of the same three cold files measured apply at 10, 20, and 37 ms.

Apply is most of the time that grows with the file. On the 242-line cold file the bounded steps are apply 19, projection 8, event write 5, and submission read 0. On the 417-line cold file they are 26, 14, 7, and 0. The 108-line parse time of 34 ms is the first call and includes the parser startup. The later cold parses are 11 and 14 ms.

The growth is linear. Ops go 233, 523, 904, which is about 1 to 2.2 to 3.9. Apply goes 10, 19, 26, which is about 1 to 1.9 to 2.6. The earlier apply series 10, 20, 37 is about 1 to 2 to 3.7. A quadratic curve on those sizes would be about 1 to 5 to 15. Projection stays between 5 and 17 ms across both runs. Event write of the Change itself is the non-zero sample inside the event-write column: 3, 5, and 7 ms as the JSON grows from 31,959 to 71,462 to 123,432 characters. The submission read stays at 0 or 1 ms.

Each post records three event writes and two submission reads. The writes are `Notice.NodeParsing`, the Change, and `Notice.NodeParsed`. The reads are the duplicate check before apply and the duplicate check before the Change append. The columns above are the sums. The longest single `runBounded` call in the table is the 417-line apply, at 26 ms. The bound in `CoreMailboxEvents.runBounded` (`src/Server/Core/CoreMailboxEvents.fs`, line 18 and lines 26 to 36) is 8000 ms.

The 242-line cold ops are NewNode 267, Replace 105, SetClasses 150, and SetUpdateTime 1.

The warm rows are a second Parse of the same File Node after every heading word, plain line, and list line was rewritten. Warm parse is the slowest warm step, at 84 ms for 417 lines, and that step sits outside `runBounded`. Warm apply stays in the same band as cold apply. The warm descendant count under the File Node was 5 after each rewrite, while the op list still held hundreds of NewNode ops. The post returned Ok. Those rows time that op list. They are not a claim that the rewritten outline stayed attached.

## Inside apply

Apply is `processPostEvents` in `src/Server/Core/DbAgentPost.fs` (line 248), and the bound is the `runBounded` call at line 253 around `applyBatch`. On the 242-line cold file that call was 19 ms. `applyOneEvent` (line 35) spent 18 ms in `ChangeAmendment.applyPosted` (`src/Shared/ChangeAmendment.fs`, line 274) and 1 ms in `Database.stampPosted`. On the 417-line file the split was 25 ms and 1 ms.

`applyPosted` splits again in `ChangeValidation.applyOpsAllowing` (`src/Shared/ChangeValidation.fs`, line 273). History apply was 8 ms and the ownership check was 10 ms on the 242-line file. On the 417-line file they were 11 ms and 13 ms. The check is `validateOwnershipForOps` (line 231), which calls `validateOwnershipSemantics` (line 6). Lines 10 to 27 build `allChildren` from the whole `childMap` and group an owner index, once per Change.

That index is the repeated whole-graph work inside the dominant step. Skipping it would save about 10 ms on the 242-line file, which is about half of apply. An order of magnitude on a 19 ms step would leave about 2 ms. Half of the step is short of that. History apply is the other half and scales in line with the ops, at about 30 to 40 microseconds per op. Projection is one connection and a handful of UNNEST statements in `DatabaseProjection.commands`. The event write is one insert. The submission read is one lookup. None of those has a second factor of ten available on this file.

## Smallest fix

None. A cold Parse post of the 417-line file finished in 66 ms, and the longest bounded step was 26 ms. The message "change processing timed out" did not occur. Splitting the 523-op Change into chunks of 80 would save milliseconds on a post that already returns in tens of milliseconds.
