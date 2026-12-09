Check: pass

# 06 — Children missing on the first connect after idle

Ticket: [[../06-children-missing-on-connect.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [06: Children missing on the first connect after idle](https://github.com/abaljeu/ambit/pull/711). The merge base with `origin/staging` is `4216f50e`. The head is `b230bda6`, [06: Record the Parsed-empty Header refactor](https://github.com/abaljeu/ambit/commit/b230bda6dc87001b7dee3ae8b64a6484f198bfad).

## 1. Standards

- **Scan.** `python3 scripts/standards-scan.py --diff origin/staging` exited 0. Every measured binding is 40 lines or under. The measure step also printed `ancestorIds` and `loop` in `src/Client/UpdatePaste.fs`, 7 lines and 4 lines. Those bindings sit outside the three-dot diff.
- **isParsedWithoutChildren.** `Node.isParsedWithoutChildren` in `src/Shared/Model.fs` is lines 287–291, 5 lines. It is the one status predicate: `Node.documentStateEnum` is `Current` or `PullingFile`, and `GraphChildren.tryGet` is `Some []`.
- **parsedWithoutChildren.** `parsedWithoutChildren` in `src/Shared/Want.fs` is lines 18–22, 5 lines. A present Header is kept when `Node.isParsedWithoutChildren` is true.
- **headerIsAbsent.** `headerIsAbsent` in `src/Shared/Want.fs` is lines 12–16, 5 lines.
- **walkIds.** `walkIds` in `src/Shared/Want.fs` is lines 23–36, 14 lines. It is the Included walk plus the three child ranks.
- **compose.** `compose` in `src/Shared/Want.fs` is lines 39–47, 9 lines.
- **composeWhenServerReady.** `composeWhenServerReady` in `src/Shared/Want.fs` is lines 50–58, 9 lines.
- **rowChildrenIndicator.** `rowChildrenIndicator` in `src/Shared/ViewModelChildrenIndicator.fs` is lines 16–24, 9 lines. It returns `RowChildrenIndicator.SolidCircle` when `Node.isParsedWithoutChildren` is true.
- **currentWant.** `currentWant` in `src/Client/UpdateHelpers.fs` is lines 50–56, 7 lines. The `want` binding is lines 51–55, 5 lines.
- **File.** `src/Shared/Model.fs` is 392 lines.
- **File.** `src/Shared/Want.fs` is 58 lines.
- **File.** `src/Shared/ViewModelChildrenIndicator.fs` is 34 lines.
- **File.** `src/Client/UpdateHelpers.fs` is 513 lines.
- **Names.** `composeWhenServerReady` and `isParsedWithoutChildren` are public and more than one word. `Want` and `Node` have `[<RequireQualifiedAccess>]`. `headerIsAbsent`, `parsedWithoutChildren`, and `walkIds` are `private`.
- **Lines.** Each added source line is 100 characters or under. Added bindings stay immutable. The walk stays on the Included ids.
- **Result.** No Hard finding. No Judgement finding.

## 2. Spec

- **Show the Children.** `currentWant` calls `Want.composeWhenServerReady` when `model.syncInfo.isServerReady` is true. `stateLoaded` sets that flag from `response.isReady`. `dispatch` from `createRuntime` in `src/Client/App.fs` stores the model before it returns. `finishPaint` dispatches `StateLoaded`, then calls `runBootPoll`. `runBootPoll` posts `currentPollRequest`. `pollDone` calls `withReceivedReady` before the Poll apply. `applyUnstatedPoll` calls `SyncLogic.applySyncResponse`. `applySyncResponse` calls `graphAfterWant`. `graphAfterWant` calls `ResidentProjection.installWantAnswer` when the Poll carries `nodes` or `childMap`.
- **Ask again.** A Header painted Parsed with empty Children is present, and `Node.isParsedWithoutChildren` is true. `parsedWithoutChildren` keeps that id. `composeWhenServerReady` places those ids after the absent ids.
- **Bullet.** `rowChildrenIndicator` returns `RowChildrenIndicator.SolidCircle` for that same predicate. An Unparsed Header stays `SlashedHollowCircle`. An Unloaded Header stays `HollowCircle`. A Loaded Header with Children stays `FoldChevron`.
- **compose.** `Want.compose` stays `Graph -> SiteMap -> NodeId -> NodeId list`. It keeps an id when the Header is absent. `List.truncate 100` caps that list.
- **Shared walk.** `walkIds` is the Included walk, then `IncludedDescendantIds.plusChildrenOfEach` three times. `compose` and `composeWhenServerReady` both call it.
- **Order and cap.** Absent ids stay in walk order and come first. Parsed-empty ids follow, in walk order. `List.truncate 100` applies to `absent @ parsedEmpty`.
- **Same ids.** With no Parsed-empty id, the second list is empty, so `composeWhenServerReady` returns the truncated absent list, the same ids as `Want.compose`.
- **currentWant.** When `isServerReady` is false, `currentWant` calls `Want.compose`. `currentPollRequest` and `currentChangeRequest` stay callers of `currentWant`.
- **All history kept.** `Database.clearEvents` in `src/Server/Database.fs` stays the recover clear.
- **No history at startup.** Startup still loads the suffix through `Database.getEventsAfter` on the DbAgent path in section 4 — Flow paths.
- **Old client catches up.** Poll from cursor N stays on `Api.postPoll` and `CoreDoor.getEventsSince`.
- **Read on demand.** `Database.getEventsAfter` stays the read for events past the hot window.

## 3. Arch

- No findings. Section 4 — Flow paths keeps Poll and Load on `Api.postPoll`, `Api.postLoad`, `Api.eventsThroughSnapshot`, and `CoreDoor.getEventsSince`. This diff leaves those paths in place. `Node.isParsedWithoutChildren` stays in `src/Shared/Model.fs`. `Want.composeWhenServerReady` stays in `src/Shared/Want.fs`. `currentWant` stays in `src/Client/UpdateHelpers.fs`. `rowChildrenIndicator` stays in `src/Shared/ViewModelChildrenIndicator.fs`.

## 4. Tests

- **Run.** `scripts/agent-test.sh --full` started pid 2954. `scripts/check-test.sh 2954` printed `DONE` and `/tmp/ambit-full-suite-20261209-012626.log`. The log ends `full suite finished`.
- **Server.** Passed 828, failed 0, skipped 1, total 829. Duration 3 m 55 s.
- **Shared.** Passed 1954, failed 0, skipped 4, total 1958. Duration 26 s.
- **Server skip.** ``Change.upload structure persistence preserves existing file mtime``
- **Shared skip.** ``listForPush without git still returns walk``
- **Shared skip.** ``recover silently drops a stale Replace and freezes the parent's children empty``
- **Shared skip.** ``reuses existing owned path without duplicating``
- **Shared skip.** ``planServerFilePresentOps transitions only matching absent files``
- **Parsed Header.** ``composeWhenServerReady asks for a Parsed Header with no Children`` in `tests/Shared.Tests/WantTests.fs` calls `Want.compose` and `Want.composeWhenServerReady` on `zoomWithChildren [ "leaf" ]`. `Want.compose` is `[]`. `Want.composeWhenServerReady` contains the leaf id. The same test builds `zoomWithChildren [ "kept"; "gone" ]`, unloads the second Header with `absentUnloaded`, and expects `[ absentId; loadedEmpty ]`. The same test sets the leaf with `Node.withDocumentState Unparsed` and expects `composeWhenServerReady` to omit that id.
- **Loaded compose.** ``compose is empty when Included is Loaded`` stays a `Want.compose` call and still expects `[]`.
- **Ready Poll.** ``ready Poll installs Children for a Parsed parent with no Children`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` builds the parent with `parsedEmptyParent`. The parent is the zoom, `Node.Create` leaves the Header `Current`, and `Graph.addDetachedNode` loads `[]`. With `SyncInfo.withServerReady true`, `currentWant` contains the parent id. On `modelFor`, `isServerReady` is false, and `currentWant` omits that id. The same test calls `Update.update` with `SysMsg (PollDone (None, response, Some true, Some EventId.zero))`. `response.nodes` holds one child Header. `response.childMap` maps the parent id to that Owned child. `response.events` is empty. The resulting Children contain that child id, and `currentWant` on the result omits the parent id.
- **Unloaded Bullet.** ``rowChildrenIndicator is HollowCircle when children are Unloaded`` in `tests/Shared.Tests/ViewModelRowStateTests.fs` unloads the Header with `unload` and expects `HollowCircle`.
- **Unparsed Bullet.** ``rowChildrenIndicator is SlashedHollowCircle when document is Unparsed leaf`` in `tests/Shared.Tests/ViewModelRowStateTests.fs` sets `documentState` to `Unparsed` on a Loaded empty Header and expects `SlashedHollowCircle`.
- **Parsed-empty Bullet.** ``rowChildrenIndicator is SolidCircle for Loaded Parsed empty children`` in `tests/Shared.Tests/ViewModelRowStateTests.fs` uses `Node.Create` and `graphWithNode`, and expects `SolidCircle`.
- **Chevron.** ``rowChildrenIndicator is FoldChevron when Loaded with children`` in `tests/Shared.Tests/ViewModelRowStateTests.fs` loads one Owned child with `graphWithKids` and expects `FoldChevron`.
- **Unparsed with Children.** ``rowChildrenIndicator stays SlashedHollowCircle when Unparsed has resident children`` in `tests/Shared.Tests/ViewModelRowStateTests.fs` loads one Owned child under an Unparsed Header and expects `SlashedHollowCircle`.
- **Helper.** `zoomWithChildren` lives in `tests/Shared.Tests/WantTests.fs`.
- **Helper.** `graphWithNode` and `graphWithKids` live in `tests/Shared.Tests/ViewModelRowStateTests.fs`.
- **Helper.** `absentUnloaded`, `unload`, `setChildren`, and `addDetachedMany` live in `tests/Shared.Tests/GraphChildMapHelpers.fs`.
- **Helper.** `modelFor`, `parsedEmptyParent`, and `requireOk` live in `tests/Server.Tests/BrowserResidencyClientTests.fs`.
- **Helper.** `SyncInfo.withServerReady` lives in `src/Shared/ViewModelSync.fs`.
- **Helper.** `Graph.create`, `Graph.addDetachedNode`, and `Graph.fromNodes` live in `src/Shared/GraphBuild.fs`.
- **Helper.** `Graph.replace` lives in `src/Shared/GraphMutate.fs`.
- **Helper.** `Graph.children` lives in `src/Shared/GraphOps.fs`.
- **Helper.** `Node.Create` and `Node.withDocumentState` live in `src/Shared/Model.fs`.
- **Helper.** `ViewModel.buildSiteMapFrom` is `ViewModelSiteMap.buildSiteMapFrom` in `src/Shared/ViewModelSiteMap.fs`.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- No findings.
