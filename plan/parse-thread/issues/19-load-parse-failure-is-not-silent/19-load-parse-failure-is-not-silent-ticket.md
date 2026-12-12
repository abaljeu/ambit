# 19 — Load parse failure is not silent
**Status**: build
One job: The user sees that Load's Parse failed and reads the reason.

Alan's field report on 2026-12-12 is the reason: the File Node was Unparsed and held table elements, and Load completed after those tables were replaced.

Type: bug-fixing
Blockers: none

## Inputs

### Working

[ ] **Order.Load reply** — `replyLoad` in `src/Server/Core/CoreMailboxLoad.fs` calls `dispatchLoad`, then logs `EventBody.Load` when `dispatchLoad` returns `Ok ()`.
[ ] **Load parse push** — `dispatchLoad` in `src/Server/Core/CoreMailboxLoad.fs` calls `context.parsePush subject` when the subject is a Load subject.
[ ] **Load parse push wiring** — `makeMailBox` in `src/Server/Core/CoreMailboxLoop.fs` sets `parsePush` to `CoreMailboxFilesAxis.markUnparsedThenPush`.
[ ] **Mark Unparsed then push** — `markUnparsedThenPush` in `src/Server/Core/CoreMailboxFilesAxis.fs` posts `Notice.NodeUnparsed`, then calls `rawPush`.
[ ] **ParseFile plan swallow** — `parseFile` in `src/Server/ParseThread.fs` calls `DocumentPersistWrite.planParseFile`. The `Error` arm is `return ()`. The error text is dropped. No Notice is posted.
[ ] **Directory reconcile plan swallow** — `parseDirectory` in `src/Server/ParseThread.fs` calls `reconcileDirectory`. The `Error` arm is `return ()`. The error text is dropped. No Notice is posted.
[ ] **Parse post ops** — `postParseOps` in `src/Server/ParseThread.fs` has type `(Notice -> unit) -> CoreChangesDoor -> NodeId -> Op list -> Async<Result<unit, string>>`. It posts `Notice.NodeParsing`, then posts `Notice.ParseFailed(nodeId, err)` only when `CoreDoor.postGraphOnly` returns `Error err`.
[ ] **Server plan parse file** — `planParseFile` in `src/Server/DocumentPersistWrite.fs` has type `string -> Graph -> NodeId -> string option -> Result<Op list, string>`. It calls `ImportDocument.planParseFile` after reading artifact text.
[ ] **Shared plan parse file** — `planParseFile` in `src/Shared/dotnet/ImportDocument.fs` has type `Graph -> NodeId -> string -> Result<Op list, string>`. It calls `DocumentParseOps.planApplyArtifact` after `DocumentBinary.refuseParse`.
[ ] **Reconcile post ParseFailed** — `postReconcileReport` in `src/Server/LazyLoadReconciliationServer.fs` posts `Notice.ParseFailed(id, err)` when `postChangeOrders` returns `Error err`.
[ ] **Notice ParseFailed graph** — `writeGraph` in `src/Shared/NoticeGraph.fs` matches `Notice.ParseFailed _` and returns `Ok graph` unchanged.
[ ] **Notice ParseFailed apply** — `applyNoticeGraph` in `src/Shared/SyncLogic.fs` calls `NoticeGraph.writeGraph` for every Notice, including `Notice.ParseFailed`.
[ ] **Persist failure message** — `persistFailedMessage` in `src/Shared/SyncLogic.fs` returns the message from `Notice.PersistFailed` only.
[ ] **Poll persist failure UI** — `attachPersistFailure` in `src/Client/Update.fs` sets `lastCmdResult` from `SyncLogic.persistFailedMessage`.
[ ] **Server Notice ParseFailed handler** — `applyNotice` in `src/Server/Core/CoreMailboxLoop.fs` matches `Notice.ParseFailed _` and returns `Ok ()`. `logPostedNotice` still logs the Notice.
[ ] **Notice type** — `ParseFailed of nodeId: NodeId * message: string` in `src/Shared/History.fs`.
[ ] **Parse success event test** — ``planParseFile posts NodeParsing, the Change, then NodeParsed`` in `tests/Server.Tests/NodeEventExpandTests.fs` checks a successful file parse posts `NodeParsing` then `NodeParsed`.
[ ] **Parse post failure test** — ``A file parse whose Change fails posts NodeParsing, then ParseFailed, and no NodeParsed`` in `tests/Server.Tests/NodeEventExpandTests.fs` checks `ParseFailed` when `postGraphOnly` is read-only.
[ ] **Directory parse post failure test** — ``A directory parse whose Change fails posts NodeParsing, then ParseFailed, and no NodeParsed`` in `tests/Server.Tests/NodeEventExpandTests.fs` checks the same for a Directory reconcile post failure.
[ ] **Git reconcile post failure test** — ``A git Load reconcile whose Change fails posts ParseFailed for each parsedDirIds entry`` in `tests/Server.Tests/NodeEventExpandTests.fs` checks reconcile-driven `ParseFailed` notices.
[ ] **Notice JSON test** — ``EventJson round-trips Notice.ParseFailed`` in `tests/Shared.Tests/EventJsonTests.fs` round-trips `Notice.ParseFailed`.
[ ] **PersistFailed SyncLogic test** — ``PersistFailed leaves the graph`` in `tests/Shared.Tests/SyncLogicTests.fs` checks `Notice.PersistFailed` leaves the Graph unchanged.
[ ] **Plan failure test gap** — `tests/Server.Tests/ParseThreadLoadTests.fs` and `tests/Server.Tests/NodeEventExpandTests.fs` have no test that `planParseFile` or `planDirectoryReconcile` returning `Error` posts `Notice.ParseFailed`.
[ ] **Existing ParseFailed poster** — `postParseOps` in `src/Server/ParseThread.fs` posts `Notice.ParseFailed` on a graph post failure. `postReconcileReport` in `src/Server/LazyLoadReconciliationServer.fs` posts `Notice.ParseFailed` on a reconcile Change post failure.
[ ] **Start arguments** — `start` in `src/Server/ParseThread.fs` takes `ParseThreadDeps`. `startPacedParse` takes `ParseThreadDeps` and a pace function.
[ ] **Unused mark** — `markUnparsed` on `ParseThreadDeps` is absent from `InnerDeps`. `startPacedParse` builds `InnerDeps` without that field.
[ ] **Binary plan error** — `refuseParse` in `src/Shared/documents/DocumentBinary.fs` returns Error `cannot parse binary file` for a `.png` path. `planParseFile` in `src/Server/DocumentPersistWrite.fs` returns that Error.
[ ] **Absent directory** — `discoverImmediateMembers` in `src/Server/DocumentPersistPath.fs` returns `Ok []` when the directory is absent.
[ ] **Poll command result** — `persistFailedMessage` returns None for `Notice.ParseFailed`. `pollDone` in `src/Client/Update.fs` leaves `lastCmdResult` unchanged when that reader returns None.
[ ] **Load payload apply** — `loadDone` in `src/Client/Update.fs` calls `applyLoadPayload`. `attachPersistFailure` runs from `pollDone`.
[ ] **Second table parse** — A second parse of the three-line pipe table posts `Notice.NodeParsing`, then `Notice.ParseFailed` with `invalid ownership semantics: expected exactly one owner occurrence`. The File Node stays Unparsed. `planParseFile` returns Ok. The graph post returns the Error.

### Reference

[ ] `plan/context/bug-fix-sequence.md`
[ ] `doc/current/parse-persist.md`
[ ] `doc/current/mailbox.md`
[ ] `GLOSSARY.md` terms Load, Parse, Unparsed, Notice, File Node, user

## Do not load

[ ] Closed: markdown table parse. Home is 04 — Table parse on [Document formats](plan/document-formats/project.md).
[ ] Closed: `src/Shared/documents/MdDocument.fs`.
[ ] Closed: `parseOne` in `src/Server/ParseThread.fs`. A `getGraph` Error returns unit.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Change the `Error` arm of `parseFile` in `src/Server/ParseThread.fs`. A `planParseFile` Error calls the failure reporter with that error text and returns unit. The reporter posts `Notice.ParseFailed`. The File Node stays Unparsed. `start` and `startPacedParse` take the reporter as an optional argument. The default reporter returns unit. `bootCore` passes the poster. `ParseThreadDeps` stays unchanged.
3. [ ] Change the `Error` arm of `parseDirectory` in `src/Server/ParseThread.fs`. A `reconcileDirectory` Error calls the same reporter with that error text and returns unit. The Directory Node or Workspace Node stays Unparsed.
4. [ ] Change `src/Shared/SyncLogic.fs`. Add a reader beside `persistFailedMessage` that returns the `Notice.ParseFailed` message from a poll event list. `persistFailedMessage` stays the `Notice.PersistFailed` reader.
5. [ ] Change `attachPersistFailure` in `src/Client/Update.fs`. A `Notice.ParseFailed` message sets `lastCmdResult` to `CmdLastResult.Error` with that message. A `Notice.PersistFailed` message keeps its current result. `loadDone` uses the same reader after `applyLoadPayload`.
6. [ ] Add the three tests named in Outputs.

## Outputs

[ ] `src/Server/ParseThread.fs`
[ ] `src/Shared/SyncLogic.fs`
[ ] `src/Client/Update.fs`
[ ] `tests/Server.Tests/NodeEventExpandTests.fs` — ``A file plan error posts ParseFailed with the error text and leaves the File Unparsed``. The error text is `cannot parse binary file` from a `.png` File Node.
[ ] `tests/Shared.Tests/SyncLogicTests.fs` — ``ParseFailed leaves the graph``
[ ] `tests/Server.Tests/BrowserResidencyClientTests.fs` — ``a poll ParseFailed sets the command result to that error``

## Stop when

[ ] Rewrite `19-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] The fix needs a file outside Inputs.
[ ] The fix changes markdown table parsing.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Server.Tests`: ``A file parse whose Change fails posts NodeParsing, then ParseFailed, and no NodeParsed``
  - `tests/Server.Tests`: ``A file plan error posts ParseFailed with the error text and leaves the File Unparsed``
  - `tests/Shared.Tests`: ``ParseFailed leaves the graph``
  - `tests/Server.Tests`: ``a poll ParseFailed sets the command result to that error``
[ ] All executed tests pass.
[ ] Rewrite `19-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
