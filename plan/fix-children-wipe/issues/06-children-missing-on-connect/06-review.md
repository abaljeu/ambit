Check: pass

# 06 — Children missing on the first connect after idle

Ticket: [[../06-children-missing-on-connect.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [06: Children missing on the first connect after idle](https://github.com/abaljeu/ambit/pull/711). The merge base with `origin/staging` is `4216f50e`. The head is `61a2ecf9`. The ticket commit is [06: Rewrite the first-connect children ticket as a defensive Poll fix](https://github.com/abaljeu/ambit/commit/ef7be912). The code commit is [06: Ask for a solid-circle Header once the Server is ready](https://github.com/abaljeu/ambit/commit/61a2ecf9).

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. Every measured binding is 40 lines or under. The measure step also printed `ancestorIds` and `loop` in `src/Client/UpdatePaste.fs`, 7 lines and 4 lines. Those bindings sit outside the three-dot diff.
- **headerIsAbsent.** `headerIsAbsent` in `src/Shared/Want.fs` is lines 11-15, 5 lines.
- **isSolidCircle.** `isSolidCircle` in `src/Shared/Want.fs` is lines 17-24, 8 lines.
- **walkIds.** `walkIds` in `src/Shared/Want.fs` is lines 25-38, 14 lines. It is the existing Included walk plus the three child ranks.
- **compose.** `compose` in `src/Shared/Want.fs` is lines 41-49, 9 lines.
- **composeWhenServerReady.** `composeWhenServerReady` in `src/Shared/Want.fs` is lines 51-59, 9 lines.
- **currentWant.** `currentWant` in `src/Client/UpdateHelpers.fs` is lines 50-56, 7 lines. The `want` binding is lines 51-55, 5 lines.
- **File.** `src/Shared/Want.fs` is 59 lines.
- **File.** `src/Client/UpdateHelpers.fs` is 513 lines.
- **Names.** `composeWhenServerReady` is public and more than one word. `Want` has `[<RequireQualifiedAccess>]`. `headerIsAbsent`, `isSolidCircle`, and `walkIds` are `private`.
- **Lines.** Each added source line is 100 characters or under. The diff adds no mutable binding, no exception, and no full-graph scan.
- **Judgement.** Duplicated Code. `isSolidCircle` keeps a present Header when `Node.documentStateEnum` is `Current` or `PullingFile` and `GraphChildren.tryGet` is `Some []`. `rowChildrenIndicator` in `src/Shared/ViewModelChildrenIndicator.fs` returns `SolidCircle` when that enum is not `Unparsed` and `GraphChildren.tryGet` is `Some []`. `DocumentStateEnum` is `Current`, `Unparsed`, or `PullingFile`, so the two tests match for a present Header.

## 2. Spec

- **Show the Children.** `currentWant` calls `Want.composeWhenServerReady` when `model.syncInfo.isServerReady` is true. `stateLoaded` sets that flag from `response.isReady`. `dispatch` stores the model before it returns. `finishPaint` dispatches `StateLoaded`, then calls `runBootPoll`. `runBootPoll` posts `currentPollRequest`. `pollDone` calls `withReceivedReady` before the Poll apply. `SyncLogic.applySyncResponse` calls `graphAfterWant`, which calls `ResidentProjection.installWantAnswer` when the Poll carries `nodes` or `childMap`.
- **Ask again.** A solid-circle Header is present, `Current` or `PullingFile`, and `GraphChildren.tryGet` is `Some []`. `composeWhenServerReady` keeps that id after the absent ids.
- **compose.** `Want.compose` stays `Graph -> SiteMap -> NodeId -> NodeId list`. It keeps an id when the Header is absent. `List.truncate 100` caps that list.
- **Shared walk.** `walkIds` is the Included walk, then `IncludedDescendantIds.plusChildrenOfEach` three times. `compose` and `composeWhenServerReady` both call it.
- **Order and cap.** Absent ids stay in walk order and come first. Solid-circle ids follow, in walk order. `List.truncate 100` applies to `absent @ solid`.
- **Same ids.** With no solid-circle id, the solid list is empty, so `composeWhenServerReady` returns the truncated absent list, the same ids as `Want.compose`.
- **currentWant.** When `isServerReady` is false, `currentWant` calls `Want.compose`. `currentPollRequest` and `currentChangeRequest` stay callers of `currentWant`.
- **All history kept.** This diff leaves the recover path that calls `Database.clearEvents` in place.
- **No history at startup.** This diff leaves the startup suffix load in place.
- **Old client catches up.** This diff leaves Poll from cursor N on `Api.postPoll` and `CoreDoor.getEventsSince` in place.
- **Read on demand.** This diff leaves `Database.getEventsAfter` in place.

## 3. Arch

- No findings. Section 4 — Flow paths keeps Poll and Load on `Api.postPoll`, `Api.postLoad`, `Api.eventsThroughSnapshot`, and `CoreDoor.getEventsSince`. This diff leaves those paths in place. `Want.composeWhenServerReady` stays in `src/Shared/Want.fs`. `currentWant` stays in `src/Client/UpdateHelpers.fs`.

## 4. Tests

- **Run.** `scripts/agent-test.sh --full` started pid 2884. `scripts/check-test.sh 2884` printed `DONE` and `/tmp/ambit-full-suite-20261209-010253.log`. The log ends `full suite finished`.
- **Server.** Passed 828, failed 0, skipped 1, total 829. Duration 3 m 28 s.
- **Shared.** Passed 1954, failed 0, skipped 4, total 1958. Duration 27 s.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared skip.** ``listForPush without git still returns walk``
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Solid-circle Header.** ``composeWhenServerReady asks for a solid-circle Header`` in `tests/Shared.Tests/WantTests.fs` calls `Want.compose` and `Want.composeWhenServerReady` on `zoomWithChildren [ "leaf" ]`. `Want.compose` is `[]`. `Want.composeWhenServerReady` contains the leaf id. The same test builds `zoomWithChildren [ "kept"; "gone" ]`, unloads the second Header with `absentUnloaded`, and expects `[ absentId; loadedEmpty ]`. The same test sets the leaf with `Node.withDocumentState Unparsed` and expects `composeWhenServerReady` to omit that id.
- **Loaded compose.** ``compose is empty when Included is Loaded`` stays a `Want.compose` call and still expects `[]`.
- **Ready Poll.** ``ready Poll installs Children for a solid-circle parent`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` builds the parent with `solidCircleParent`. The parent is on the zoom, `Node.Create` leaves the Header `Current`, and `Graph.addDetachedNode` loads `[]`. With `SyncInfo.withServerReady true`, `currentWant` contains the parent id. On `modelFor`, `isServerReady` is false, and `currentWant` omits that id. The same test calls `Update.update` with `SysMsg (PollDone (None, response, Some true, Some EventId.zero))`. `response.nodes` holds one child Header. `response.childMap` maps the parent id to that Owned child. `response.events` is empty. The resulting Children contain that child id, and `currentWant` on the result omits the parent id.
- **Helper.** `zoomWithChildren` lives in `tests/Shared.Tests/WantTests.fs`.
- **Helper.** `absentUnloaded` lives in `tests/Shared.Tests/GraphChildMapHelpers.fs`.
- **Helper.** `modelFor`, `solidCircleParent`, and `requireOk` live in `tests/Server.Tests/BrowserResidencyClientTests.fs`.
- **Helper.** `SyncInfo.withServerReady` lives in `src/Shared/ViewModelSync.fs`.
- **Helper.** `Graph.addDetachedNode` and `Graph.newNode` live in `src/Shared/GraphBuild.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

The pull request body has no Found elsewhere list.

- No findings.
