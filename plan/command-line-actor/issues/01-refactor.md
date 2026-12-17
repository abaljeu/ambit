Check: pass

# 01 — Run picks the command-line actor

Ticket: [01 — Run picks the command-line actor](01-run-picks-the-command-line-actor.md)

Spec: [Command-line actor](../spec.md)

Arch: [Command-line actor architecture](../arch.md)

Review: [01 — Run picks the command-line actor](01-review.md)

## 1. Queue

[x] `queueRunOption` in `src/Client/Commands.fs` posts an `ActorStart` when the option holds one.
[x] `submitQuery` calls `CommandRequest.tryQueryStart`, then `queueRunOption`.
[x] `queueCommandLine` calls `CommandRequest.tryCommandLineStart`, then `queueRunOption`.

## 2. Owner scan

[x] The comment on `scanStopOnOwnerPath` names the first `?`, `>`, or `=` owner from Focus toward Zoom.

## 3. Amble scan

[x] `isAmbleScanStop` returns `isQueryText` for the scan-stop text.
[x] `isQueryText` is true for an `=` line, and false for a `?` command and for a `>` line.

## 4. Names

[x] `CommandLine` is the Command line parse from Arch section 2. The fields are `program` and `arguments`.
[x] `isCommandLineText` is the first-character `>` test. It sits beside `isCommandText` and `isQueryText`.
[x] `tryCommandLine` is the command-line parse. `tryCommandLineStart` stays the start the ticket names.
[x] `AmbleRun`, `Commands`, and the parse test call those three. Each stays.

## 5. Tests

[x] `scripts/agent-test.sh --filter` for `CommandRequestTests` and `AmbleRunTests` in `tests/Shared.Tests` passed 50, failed 0, skipped 0. Duration 258 ms.

## 6. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] The new binding `queueRunOption` is 8 lines, lines 108-115 of `src/Client/Commands.fs`.
[x] `origin/staging` has moved past the merge base, so the measure list also names bindings in `FocusView.fs`, `UpdateHelpers.fs`, `ViewModel.fs`, `ViewModelRowState.fs`, and `ViewModelSelection.fs`.

## 7. Next

[x] The ticket Status is `review`.
[x] [Projects overview](../../index.md) keeps 01 — Run picks the command-line actor as the next ticket.
