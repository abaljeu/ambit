# 06 — Children missing on the first connect after idle build

Ticket: [06 — Children missing on the first connect after idle](../06-children-missing-on-connect.md)

## Want

`Want.compose` in `src/Shared/Want.fs` stays `Graph -> SiteMap -> NodeId -> NodeId list`. It keeps an id when the Header is absent.

`Want.composeWhenServerReady` has that same type. Both functions share one private walk. The walk is the Included walk, then the three child ranks.

`composeWhenServerReady` keeps an absent Header, then a Parsed Header Loaded with no Children. That Header is present, and `Node.isParsedWithoutChildren` is true. `Node.documentStateEnum` is `Current` or `PullingFile`, and `GraphChildren.tryGet` is `Some []`.

- Absent ids stay in walk order and come first.
- Parsed-empty ids follow, in walk order.
- `List.truncate 100` applies to that joined list.

On a walk with no Parsed Header Loaded with no Children, `composeWhenServerReady` returns the same ids as `Want.compose`.

## Poll

`currentWant` in `src/Client/UpdateHelpers.fs` calls `Want.composeWhenServerReady` when `model.syncInfo.isServerReady` is true. It calls `Want.compose` when `model.syncInfo.isServerReady` is false.

`currentPollRequest` and `currentChangeRequest` stay callers of `currentWant`.

## Tests

``composeWhenServerReady asks for a Parsed Header with no Children`` in `tests/Shared.Tests/WantTests.fs` calls `Want.compose` and `Want.composeWhenServerReady` on `zoomWithChildren [ "leaf" ]`.

- `Want.compose` returns `[]`.
- `Want.composeWhenServerReady` contains the leaf id.
- The same test builds two children under the zoom. The first stays Loaded with empty Children. The second is an absent Header. `composeWhenServerReady` lists the absent id, then the Loaded-empty id.
- The same test sets the leaf Header with `Node.withDocumentState Unparsed` and empty Children. `composeWhenServerReady` omits that id.

``compose is empty when Included is Loaded`` stays a `Want.compose` call and still expects `[]`.

``ready Poll installs Children for a Parsed parent with no Children`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` calls `UpdateHelpers.currentWant` on a Browser Graph whose parent Header is on the Included walk, Parsed, and Loaded with `[]`.

- With `syncInfo.isServerReady = true`, `currentWant` contains that parent id.
- With `isServerReady = false`, `currentWant` omits that parent id.
- The same test calls `Update.update` with `SysMsg (PollDone (None, response, Some true, Some EventId.zero))`. `response.nodes` holds one child Header. `response.childMap` maps the parent id to that Owned child. `response.events` is empty. The resulting Children of the parent contain that child id, and `currentWant` on the result omits the parent id.

## Check

`scripts/agent-test.sh` with no arguments mapped the diff to `WantTests` and `BrowserResidencyClientTests`.

- `WantTests` passed 18, failed 0, skipped 0.
- `BrowserResidencyClientTests` passed 6, failed 0, skipped 0.

`scripts/agent-test.sh --filter` for the tests the ticket names:

- ``composeWhenServerReady asks for a Parsed Header with no Children`` passed 1, failed 0. The same filter included ``compose is empty when Included is Loaded``, which passed.
- ``ready Poll installs Children for a Parsed parent with no Children`` passed 1, failed 0.

Check: pass
