# 19 — Load parse failure is not silent

Ticket: [[19-load-parse-failure-is-not-silent-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [19 and 04: Parse failure on Load is not silent; Markdown parse handles tables](https://github.com/abaljeu/ambit/pull/722) against `origin/staging`. This review covers 19 — Load parse failure is not silent. 04 — Markdown parse handles tables keeps its own files.

[Parse thread](src/Server/ParseThread.fs) `parseFile` calls `reportPlanFailure` with the error text when [Document persist write](src/Server/DocumentPersistWrite.fs) `planParseFile` returns Error. `parseDirectory` calls that reporter when directory reconcile returns Error. The File Node, Directory Node, or Workspace Node stays Unparsed.

`ParseThreadStart.start` and `ParseThreadStart.startPacedParse` take `reportPlanFailure`. The default reporter returns unit. `start` and `startPacedParse` call those members with that default. `ParseThreadDeps` stays as it is. `bootCore` posts `Notice.ParseFailed` with the error text.

[Sync logic](src/Shared/SyncLogic.fs) `parseFailedMessage` returns the message from `Notice.ParseFailed`. `persistFailedMessage` reads `Notice.PersistFailed`.

[Client update](src/Client/Update.fs) `attachPersistFailure` sets `lastCmdResult` to `CmdLastResult.Error` from `parseFailedMessage`. A `Notice.PersistFailed` message keeps its current result. `loadDone` calls `attachParseFailure` after `applyLoadPayload`.

## 1. Standards

- **Judgement** — Duplicated Code in [Smell baseline](plan/context/SMELLS.md). `parseFailedMessage` in `src/Shared/SyncLogic.fs` repeats the fold in `persistFailedMessage`. The ticket Process asks for a reader beside `persistFailedMessage`. The fold is `events |> List.fold` matching `EventBody.Notice (Notice.ParseFailed (_, message))`.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 1. The FILE line is `src/Shared/documents/MdDocument.fs`. That file belongs to 04 — Markdown parse handles tables. [04 — Review](plan/document-formats/issues/04-markdown-parse-handles-tables/04-review.md) records that Hard finding. The measure lines for this ticket stay under 40 lines. `parseFailedMessage` is lines 73–81. `parseFile` is lines 79–98. `parseDirectory` is lines 113–126. `ParseThreadStart.startPacedParse` is lines 170–185. `ParseThreadStart.start` is lines 187–194. `bootCore` is lines 234–253. `commandError` is lines 429–432. `attachFailureMessage` is lines 433–440. `attachParseFailure` is lines 441–446. `attachPersistFailure` is lines 447–454.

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
- `scripts/check-test.sh 2741` printed `DONE` and `/tmp/ambit-full-suite-20261212-162803.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 835, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1956, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** [19 — Investigate](19-investigate.md) records that the second parse of the three-line pipe table posts `Notice.ParseFailed` with `invalid ownership semantics: expected exactly one owner occurrence`.
- **Fix.** That reject is the bug 04 — Markdown parse handles tables fixes. The second parse of that table applies. This ticket's probe is a `.png` plan error of `cannot parse binary file`. The ticket names 04 — Markdown parse handles tables as the owner of the ownership reject.
- Accepted. ``second planParseFile of a carrier table applies`` applies that second parse. This review leaves the 04 — Markdown parse handles tables files as they stand.
