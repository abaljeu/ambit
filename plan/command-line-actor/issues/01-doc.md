# 01 — Run picks the command-line actor

Status is `try`.

## 1. Current

[[../../../doc/current/browser.md]]

[x] Commands: Run (`execRunOp` and `execCommandLine` in `src/Client/Commands.fs`), `CommandRequest` first-character `>` parsing and scan stops (`src/Shared/CommandRequest.fs`), and `AmbleRun` skipping first-character `>` lines (`src/Shared/AmbleRun.fs`).

## 2. User

[[../../../doc/user/reference/commands/run.md]]

[x] Run: first-character `>` posts the command-line Actor run, wins over `=`, applies on any node kind and owner scan, and does nothing for a bare `>` or `>` followed only by whitespace. Amble no longer runs on a `>` line.

## 3. Found elsewhere

[[07-document-the-command-line-actor.md]]

[x] Recorded the Run `>` pick and bare `>` no-op behavior from [01 — Review](01-review.md) in the ticket notes for later command-line actor documentation.
