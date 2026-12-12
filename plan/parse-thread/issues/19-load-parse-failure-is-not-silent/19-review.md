# 19 — Load parse failure is not silent

Ticket: [[19-load-parse-failure-is-not-silent-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [19 and 04: Parse failure on Load is not silent; Markdown parse handles tables](https://github.com/abaljeu/ambit/pull/722) against `origin/staging`. This review covers 19 — Load parse failure is not silent after `persistFailedMessage` and `parseFailedMessage` share `latestNoticeMessage`. 04 — Markdown parse handles tables keeps its own files.

[Parse thread](src/Server/ParseThread.fs) `parseFile` calls `reportPlanFailure` with the error text when [Document persist write](src/Server/DocumentPersistWrite.fs) `planParseFile` returns Error. `parseDirectory` calls that reporter when directory reconcile returns Error. The File Node, Directory Node, or Workspace Node stays Unparsed.

`ParseThreadStart.start` and `ParseThreadStart.startPacedParse` take `reportPlanFailure`. The default reporter returns unit. `start` and `startPacedParse` call those members with that default. `ParseThreadDeps` stays as it is. `bootCore` posts `Notice.ParseFailed` with the error text.

[Sync logic](src/Shared/SyncLogic.fs) `latestNoticeMessage` keeps the latest Notice message that `messageOf` accepts. A later match replaces an earlier match. A Notice that `messageOf` rejects leaves the kept message. `persistFailedMessage` passes `Notice.PersistFailed` to `latestNoticeMessage` and returns that message. `parseFailedMessage` passes `Notice.ParseFailed` to `latestNoticeMessage` and returns that message.

[Client update](src/Client/Update.fs) `attachPersistFailure` sets `lastCmdResult` to `CmdLastResult.Error` from `parseFailedMessage`. A `Notice.PersistFailed` message keeps its current result. `loadDone` calls `attachParseFailure` after `applyLoadPayload`.

## 1. Standards

- No findings.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
- `commandError` is lines 429–432 (4 lines).
- `attachFailureMessage` is lines 433–440 (8 lines).
- `attachParseFailure` is lines 441–446 (6 lines).
- `attachPersistFailure` is lines 447–454 (8 lines).
- `latestNoticeMessage` is lines 63–76 (14 lines).
- `persistFailedMessage` is lines 78–84 (7 lines).
- `parseFailedMessage` is lines 86–92 (7 lines).

## 2. Spec

- **Unnamed** — `ParseThreadStart` in `src/Server/ParseThread.fs`. The ticket names `start` and `startPacedParse`. F# optional arguments are members, so the reporter is an argument of `ParseThreadStart.start` and `ParseThreadStart.startPacedParse`.
- **Extra** — `attachPersistFailure` in `src/Client/Update.fs` applies `persistFailedMessage`, then `parseFailedMessage`. When one poll holds `Notice.PersistFailed` and `Notice.ParseFailed`, `lastCmdResult` becomes the parse message.

## 3. Arch

- No findings.

## 4. Tests

- No findings.
- ``A file plan error posts ParseFailed with the error text and leaves the File Unparsed`` in [Node event expand tests](tests/Server.Tests/NodeEventExpandTests.fs) pushes a `.png` File Node through `ParseThreadStart.start`. `hasCase` reads `CoreMailboxApi.eventsSince`. The notice text is `cannot parse binary file`. `documentState` reads `Node.documentStateEnum` and expects Unparsed.
- ``ParseFailed leaves the graph`` in [Sync logic tests](tests/Shared.Tests/SyncLogicTests.fs) calls `SyncLogic.applyServerTail` on `Notice.ParseFailed`. It expects the same `updateTime`, parse state, and persist state. `parseFailedMessage` returns `cannot parse binary file`. `persistFailedMessage` returns None.
- ``a poll ParseFailed sets the command result to that error`` in [Browser residency client tests](tests/Server.Tests/BrowserResidencyClientTests.fs) calls `Update.update` on `SysMsg (PollDone …)`. The model sync state is Polling. `lastCmdResult` becomes `CmdLastResult.Error (None, "cannot parse binary file")`.
- `withHome`, `startParse`, `addFile`, `setState`, `placeFile`, `waitUntil`, `hasCase`, `orderedEvents`, `documentState`, and `parsedMsg` live in `tests/Server.Tests/NodeEventExpandTests.fs`.
- `createAdmittedFile` and `newTempDir` live in `tests/Server.Tests/TestBackend.fs`.
- `FileNodeOps.planCreateOwnedFile` and `FileNodeOps.planCreateWorkspace` live in `src/Shared/FileNodeOps.fs`.
- `CoreMailboxApi.eventsSince` lives in `src/Server/Core/CoreMailboxApi.fs`.
- `stateWithNode` lives in `tests/Shared.Tests/SyncLogicTests.fs`.
- `EventIdFixtures.storedId` lives in `tests/Shared.Tests/EventIdFixtures.fs`.
- `pollingRootModel`, `loggedNotice`, `modelFor`, and `residencyFixture` live in `tests/Server.Tests/BrowserResidencyClientTests.fs`.
- `Graph.create`, `Graph.newNode`, and `Graph.addDetachedNode` live in `src/Shared/GraphBuild.fs`.
- `Graph.replace` lives in `src/Shared/GraphOps.fs`.
- `Node.documentStateEnum`, `Node.Create`, and `NodeId.New` live in `src/Shared/Model.fs`.
- `ViewModel.buildSiteMapFrom` lives in `src/Shared/ViewModelSiteMap.fs`.
- `dotnet build src/Server/Gambol.Server.fsproj -c Debug` succeeded. 0 warnings. 0 errors. `dotnet build src/Client/Gambol.Client.fsproj -c Debug` succeeded. 0 warnings. 0 errors.
- `scripts/check-test.sh 2806` printed `DONE` and `/tmp/ambit-full-suite-20261212-165543.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 835, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1956, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** [19 — Investigate](19-investigate.md) records that the second parse of the three-line pipe table posts `Notice.ParseFailed` with `invalid ownership semantics: expected exactly one owner occurrence`.
- **Fix.** That reject is the bug 04 — Markdown parse handles tables fixes. The second parse of that table applies. This ticket's probe is a `.png` plan error of `cannot parse binary file`. The ticket names 04 — Markdown parse handles tables as the owner of the ownership reject.
- Accepted. ``second planParseFile of a carrier table applies`` applies that second parse. This review leaves the 04 — Markdown parse handles tables files as they stand.
