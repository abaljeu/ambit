# 19 — Load parse failure is not silent investigate

Ticket: [19 — Load parse failure is not silent](19-load-parse-failure-is-not-silent-ticket.md)

## Cause

[ ] [Parse thread](src/Server/ParseThread.fs) `parseFile` matches `Error` from [Document persist write](src/Server/DocumentPersistWrite.fs) `planParseFile` with `return ()`.
[ ] That arm returns before `postParseOps`.
[ ] The File Node stays Unparsed. Load already set Unparsed in [Core mailbox files axis](src/Server/Core/CoreMailboxFilesAxis.fs) `markUnparsedThenPush`.
[ ] An owned child of that File Node stays in the Graph.
[ ] `parseDirectory` matches `Error` from [Directory reconcile](src/Shared/dotnet/DirectoryReconcile.fs) `planDirectoryReconcile` with `return ()`.
[ ] The Directory Node stays Unparsed.
[ ] `postParseOps` posts `Notice.ParseFailed` when the graph post returns Error.
[ ] [Core mailbox load](src/Server/Core/CoreMailboxLoad.fs) `replyLoad` logs `EventBody.Load` when `dispatchLoad` returns Ok. The parse thread runs after that log.
[ ] [Controller](src/Client/Controller.fs) `withDiagnostic` sets `lastCmdResult` to Load OK when the Load op leaves the result unchanged. The Load command name is `Load`.
[ ] [Sync logic](src/Shared/SyncLogic.fs) `persistFailedMessage` returns the message from `Notice.PersistFailed`.
[ ] A poll of `Notice.ParseFailed` leaves `lastCmdResult` as `Load: OK`.
[ ] [Client update](src/Client/Update.fs) `loadDone` applies the Load payload through `applyLoadPayload`. `attachPersistFailure` runs from `pollDone`.

## Field report

[ ] A plan result of Ok reaches `postOps`. Those ops replace children.
[ ] [04 — Markdown parse handles tables](plan/document-formats/issues/04-markdown-parse-handles-tables/04-markdown-parse-handles-tables-ticket.md) records Ok for the traced table texts. Table parse stays on that ticket.
[ ] A plan result of Error leaves the existing children. The `.png` probe left its child.

## Smallest fix

[ ] `ParseThreadDeps` stays unchanged. `markUnparsed` is absent from `InnerDeps`. A type change on that field edits every test record that builds `ParseThreadDeps`.
[ ] `start` and `startPacedParse` take an optional failure reporter. The default reporter returns unit.
[ ] `bootCore` passes a reporter that posts `Notice.ParseFailed` with the error text.
[ ] The `Error` arm of `parseFile` calls that reporter and returns unit. The File Node stays Unparsed.
[ ] The `Error` arm of `parseDirectory` calls the same reporter and returns unit. The Directory Node or Workspace Node stays Unparsed.
[ ] Add a reader beside `persistFailedMessage`. The reader returns the `Notice.ParseFailed` message. `persistFailedMessage` stays the `Notice.PersistFailed` reader.
[ ] `attachPersistFailure` sets `lastCmdResult` to `CmdLastResult.Error` from the `Notice.ParseFailed` message. A `Notice.PersistFailed` message keeps its current result.
[ ] `loadDone` uses that reader after `applyLoadPayload`. A desktop Load fetch can carry the Notice in the Load payload.
[ ] The new file test uses a `.png` File Node. [Document binary](src/Shared/documents/DocumentBinary.fs) `refuseParse` returns `cannot parse binary file` for that extension.

## Probes

The probe tests ran and were removed. Source files stayed unchanged.

[ ] File plan error text: `cannot parse binary file`. After the parse thread: parse state Unparsed, `NodeParsing` absent, `ParseFailed` absent, `NodeParsed` absent, child present.
[ ] An absent directory makes [Document persist path](src/Server/DocumentPersistPath.fs) `discoverImmediateMembers` return `Ok []`. That plan result is Ok.
[ ] An unreadable directory returns Error `Access to the path '<directory>' is denied.` After the parse thread: parse state Unparsed, `NodeParsing` absent, `ParseFailed` absent, `NodeParsed` absent.
[ ] `persistFailedMessage` on `Notice.ParseFailed` returns None. `PollDone` leaves the display `Load: OK`.
[ ] ``A file parse whose Change fails posts NodeParsing, then ParseFailed, and no NodeParsed`` passed. A graph-post Error already posts `Notice.ParseFailed`.

## Check

Check: pass
