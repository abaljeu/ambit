# 19 — Load parse failure is not silent

Ticket: [19 — Load parse failure is not silent](19-load-parse-failure-is-not-silent-ticket.md)

Spec: [Parse thread spec](../../spec.md)

Arch: [Parse thread architecture](../../arch.md)

Review: [19 — Load parse failure is not silent](19-review.md)

Check: pass

## 1. Shared reader

[x] `latestNoticeMessage` in `src/Shared/SyncLogic.fs` keeps the latest Notice message that `messageOf` accepts.
[x] A later match replaces an earlier match.
[x] `persistFailedMessage` passes `Notice.PersistFailed` to `latestNoticeMessage`.
[x] `parseFailedMessage` passes `Notice.ParseFailed` to `latestNoticeMessage`.
[x] `persistFailedMessage` returns the message from `Notice.PersistFailed`.
[x] `parseFailedMessage` returns the message from `Notice.ParseFailed`.

## 2. Kept

[x] `ParseThreadStart` in `src/Server/ParseThread.fs` stays the type that holds `start` and `startPacedParse`.
[x] `attachPersistFailure` in `src/Client/Update.fs` applies `persistFailedMessage`, then `parseFailedMessage`.
[x] A poll that holds `Notice.PersistFailed` and `Notice.ParseFailed` sets `lastCmdResult` from the parse message.

## 3. Tests

[x] ``ParseFailed leaves the graph`` in `tests/Shared.Tests/SyncLogicTests.fs` passed.
[x] ``PersistFailed leaves the graph`` in `tests/Shared.Tests/SyncLogicTests.fs` passed.
[x] ``client applies Node events for parse state and persist state`` in `tests/Shared.Tests/BrowserNodeEventTests.fs` passed.
[x] ``a poll ParseFailed sets the command result to that error`` in `tests/Server.Tests/BrowserResidencyClientTests.fs` passed.
[x] `scripts/agent-test.sh --filter` for the three Shared tests passed 3, failed 0.
[x] `scripts/agent-test.sh --filter` for the Server test passed 1, failed 0.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exits 0.
[x] `latestNoticeMessage` is lines 63–76 (14 lines).
[x] `persistFailedMessage` is lines 78–84 (7 lines).
[x] `parseFailedMessage` is lines 86–92 (7 lines).

## 5. Overview

[x] Status is `doc`.
[x] [Projects overview](../../../index.md) lists [Parse thread](../../project.md) first.
[x] The next ticket stays [08 — Re-enable recursive update: enqueue on MarkUnparsed](../08-re-enable-recursive-update-enqueue-on-markunparsed.md).
