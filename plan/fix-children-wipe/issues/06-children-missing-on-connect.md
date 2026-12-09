# 06 — Children missing on the first connect after idle

**Status**: refactor

One job: The Browser shows the Children under a named Header once the Server is ready and the Server Graph holds those Children. A Header painted Parsed with empty Children is asked for again on Poll.

Alan, 2026-12-08, accepts candidate 2 of [06 — Investigation: children missing on the first connect after idle](06-children-missing-on-connect/06-investigation.md) as the working cause. A cold DbAgent replay drops undecodable rows, seen as `EVENT-DECODE-DROP` count=3286 for event ids 21595 through 24880, and Poll keeps that Parsed-empty Header. The 2026-12-08 event-log results are the evidence on hand: no event emptied the affected Children, and Postgres kept the rows. The serving path sits outside those results, so this fix is defensive.

Type: bug-fixing

Blockers: none

## Inputs

### Working

[x] `Want.compose` in `src/Shared/Want.fs` has type `Graph -> SiteMap -> NodeId -> NodeId list`.
[x] `Want.compose` keeps an id when `Map.tryFind id graph.nodes` is `None`. The kept ids stay in walk order. `List.truncate 100` caps the list.
[x] `headerIsAbsent` in `src/Shared/Want.fs` is the private filter inside `Want.compose`.
[x] `GraphChildren.tryGet` in `src/Shared/Model.fs` has type `Graph -> NodeId -> ChildNode list option`. `Some []` is a Loaded Header with empty Children.
[x] `GraphChildren.isLoaded` in `src/Shared/Model.fs` is true when `graph.childMap` contains the id.
[x] `Node.documentStateEnum` in `src/Shared/Model.fs` has type `Node -> DocumentStateEnum`. `Node.withDocumentState` sets that enum.
[x] `ViewModelChildrenIndicator.rowChildrenIndicator` in `src/Shared/ViewModelChildrenIndicator.fs` returns `RowChildrenIndicator.SolidCircle` when `Node.isParsedWithoutChildren` is true. That predicate is a present Header whose `Node.documentStateEnum` is `Current` or `PullingFile`, and `GraphChildren.tryGet` is `Some []`.
[x] `currentWant` in `src/Client/UpdateHelpers.fs` calls `Want.compose model.graph model.siteMap model.zoomRoot`.
[x] `currentPollRequest` in `src/Client/UpdateHelpers.fs` has type `EventId -> VM -> PollRequest` and stores `currentWant model` on `want`.
[x] `currentChangeRequest` in `src/Client/UpdateHelpers.fs` stores `currentWant model` on `want`.
[x] `finishPaint` in `src/Client/Program.fs` dispatches `SysMsg (StateLoaded response)`, then calls `runBootPoll ()`.
[x] `runBootPoll` in `src/Client/Program.fs` posts `currentPollRequest clientEventId model`.
[x] `stateLoaded` in `src/Client/Update.fs` sets `syncInfo` to `SyncInfo.initial |> SyncInfo.withServerReady response.isReady |> SyncInfo.withGraphAtEvent true`.
[x] `pollDone` in `src/Client/Update.fs` calls `withReceivedReady` before the Poll apply. `withReceivedReady` calls `SyncInfo.withServerReady` when the Poll carries `isReady`.
[x] `bootGraphApplied` in `src/Client/Update.fs` calls `SyncInfo.withServerReady` with its ready argument.
[x] `SyncInfo.isServerReady` in `src/Shared/ViewModelSync.fs` is `bool`. `SyncInfo.initial` sets it false. `SyncInfo.withServerReady` copies the record and sets that field.
[x] `ResidentProjection.wantAnswer` in `src/Shared/ResidentProjection.fs` returns the Header and the Children for each wanted id that has a Header on the Graph it is given.
[x] `ResidentProjection.installWantAnswer` in `src/Shared/ResidentProjection.fs` merges that answer onto the Browser Graph. A present `childMap` key replaces the previous Children.
[x] `SyncLogic.graphAfterWant` in `src/Shared/SyncLogic.fs` calls `installWantAnswer` when the Poll carries `nodes` or `childMap`.
[x] ``compose is empty when Included is Loaded`` in `tests/Shared.Tests/WantTests.fs` calls `Want.compose` on `zoomWithChildren [ "leaf" ]` and expects `[]`.
[x] ``Poll answer chains the next Included residency Want`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `Update.update` on `SysMsg (PollDone (None, response, None, Some EventId.zero))` and expects the next `Want.compose` to ask for an Absent child.
[x] Callers of `Want.compose` besides `currentWant` are `tests/Shared.Tests/WantTests.fs`, `tests/Shared.Tests/SplitOriginTraceTests.fs`, `tests/Server.Tests/StateEndpointTests.fs`, and `tests/Server.Tests/BrowserResidencyClientTests.fs`.

### Reference

[x] [Event-log query results](../evidence/results/README.md) maps the 2026-12-08 `psql` rerun, Q0 through Q18.
[x] [results-2026-12-08.txt](../evidence/results/results-2026-12-08.txt) is that rerun. It is the capture on hand.
[x] [08 — Startup error hides children on first connect](08-startup-error-hides-children-on-first-connect.md) records the 2026-11-23 connect as DB synced, `isReady` true on the first paint, and ordinary named rows with the solid-circle Bullet.
[x] [Size limit](../../context/size-limit.md) allows 8 source files and 4 tests. This ticket changes 2 source files and adds 2 tests.

## Do not load

[x] Closed: `src/Server/Core/DbAgent.fs`, `src/Server/Core/DbAgentHistory.fs`, `src/Server/Core/CoreMailboxLoop.fs`, `src/Shared/EventLog.fs`, and `src/Server/Api.fs`. Replay, decode drops, and `/state` readiness stay as they are.
[x] Closed: `src/Client/Program.fs`. The boot Poll already goes through `currentPollRequest` after `StateLoaded`.
[x] Closed: the `Want.compose` callers besides `currentWant`. Those calls stay on the 3-argument function.
[x] Closed: the capture-first stop on 08 — Startup error hides children on first connect. This ticket starts with the evidence on hand.

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Expand `Want` in `src/Shared/Want.fs` with public `composeWhenServerReady`.
   - `Want.compose` stays `Graph -> SiteMap -> NodeId -> NodeId list`.
   - `composeWhenServerReady` has that same type.
   - Both functions share one private walk: the Included walk, then the three child ranks.
   - `Want.compose` keeps an id only when the Header is absent.
   - `composeWhenServerReady` keeps an absent Header, then a Parsed Header Loaded with no Children. That Header is present, and `Node.isParsedWithoutChildren` is true: `Node.documentStateEnum node` is `Current` or `PullingFile`, and `GraphChildren.tryGet graph id` is `Some []`.
   - Absent ids stay in walk order and come first. Parsed-empty ids follow, in walk order. `List.truncate 100` applies to that joined list.
   - On a walk with no Parsed Header Loaded with no Children, `composeWhenServerReady` returns the same ids as `Want.compose`.
3. [x] Change `currentWant` in `src/Client/UpdateHelpers.fs`.
   - When `model.syncInfo.isServerReady` is true, `currentWant` calls `Want.composeWhenServerReady`.
   - When `model.syncInfo.isServerReady` is false, `currentWant` calls `Want.compose`.
   - `currentPollRequest` and `currentChangeRequest` stay callers of `currentWant`.
4. [x] Expand `tests/Shared.Tests/WantTests.fs` with ``composeWhenServerReady asks for a Parsed Header with no Children``.
5. [x] Expand `tests/Server.Tests/BrowserResidencyClientTests.fs` with ``ready Poll installs Children for a Parsed parent with no Children``.

## Outputs

[x] `src/Shared/Want.fs`
[x] `src/Client/UpdateHelpers.fs`
[x] `tests/Shared.Tests/WantTests.fs` — add ``composeWhenServerReady asks for a Parsed Header with no Children``
[x] ``composeWhenServerReady asks for a Parsed Header with no Children`` uses `zoomWithChildren [ "leaf" ]`. `Want.compose` returns `[]`. `Want.composeWhenServerReady` contains the leaf id.
[x] The same test builds two children under the zoom. The first stays Loaded with empty Children. The second is an absent Header. `composeWhenServerReady` lists the absent id, then the Loaded-empty id.
[x] The same test sets the leaf Header with `Node.withDocumentState Unparsed` and empty Children. `composeWhenServerReady` omits that id.
[x] ``compose is empty when Included is Loaded`` stays a `Want.compose` call and still expects `[]`.
[x] `tests/Server.Tests/BrowserResidencyClientTests.fs` — add ``ready Poll installs Children for a Parsed parent with no Children``
[x] ``ready Poll installs Children for a Parsed parent with no Children`` builds a Browser Graph whose parent Header is on the Included walk, Parsed, and Loaded with `[]`. With `syncInfo.isServerReady = true`, `currentWant` contains that parent id. With `isServerReady = false`, `currentWant` omits that parent id.
[x] The same test calls `Update.update` with `SysMsg (PollDone (None, response, Some true, Some EventId.zero))`. `response.nodes` holds one child Header. `response.childMap` maps the parent id to that Owned child. `response.events` is empty. The resulting Children of the parent contain that child id, and `currentWant` on the result omits the parent id.

## Stop when

[x] Rewrite `06-children-missing-on-connect/06-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs and Outputs.
[ ] Stop when the edit changes the argument list of `Want.compose`.
[ ] Stop when the edit delays `Query.GraphAtEvent` until the DbAgent prelude finishes.
[ ] Stop when the edit changes `EventLog.recover`, a decode drop, or FileAgent startup.

## Check

[x] Run `scripts/agent-test.sh` with no arguments.
[x] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``composeWhenServerReady asks for a Parsed Header with no Children``
  - `tests/Server.Tests`: ``ready Poll installs Children for a Parsed parent with no Children``
[x] All executed tests pass.
[x] Rewrite `06-children-missing-on-connect/06-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[x] A reader who reads only the One job line can say what the ticket builds.
