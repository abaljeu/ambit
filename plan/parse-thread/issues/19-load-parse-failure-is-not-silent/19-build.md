# 19 — Load parse failure is not silent build

Ticket: [19 — Load parse failure is not silent](19-load-parse-failure-is-not-silent-ticket.md)

## Reporter

[Parse thread](../../../../src/Server/ParseThread.fs) `parseFile` calls `reportPlanFailure` with the error text when [Document persist write](../../../../src/Server/DocumentPersistWrite.fs) `planParseFile` returns Error. `parseDirectory` calls that reporter when directory reconcile returns Error. The node stays Unparsed.

F# optional arguments are members. `ParseThreadStart.start` and `ParseThreadStart.startPacedParse` take `reportPlanFailure`. The default reporter returns unit. `start` and `startPacedParse` call those members with that default, so `ParseThreadDeps` stays unchanged. `bootCore` passes a reporter that posts `Notice.ParseFailed` with the error text.

## Reader

[Sync logic](../../../../src/Shared/SyncLogic.fs) `parseFailedMessage` returns the message from `Notice.ParseFailed`. `persistFailedMessage` remains the reader for `Notice.PersistFailed`.

[Client update](../../../../src/Client/Update.fs) `attachPersistFailure` sets `lastCmdResult` to `CmdLastResult.Error` from `parseFailedMessage`. A `Notice.PersistFailed` message keeps its current result. `loadDone` calls `attachParseFailure` after `applyLoadPayload`.

## Tests

- ``A file plan error posts ParseFailed with the error text and leaves the File Unparsed`` passed. The text is `cannot parse binary file`. The File Node stays Unparsed.
- ``A file parse whose Change fails posts NodeParsing, then ParseFailed, and no NodeParsed`` passed.
- ``ParseFailed leaves the graph`` passed.
- ``a poll ParseFailed sets the command result to that error`` passed.
- ``parse loop paces between two ids`` passed. `startPacedParse` still paces with the default reporter.

Source files under `src/`: 3. Test files changed: 3.

## Check

Check: pass

`scripts/agent-test.sh --filter` for the four named tests passed. The pace filter passed 1. The named filters are the run for this build.
