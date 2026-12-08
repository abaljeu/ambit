# 14 — Store the event before the projection

Ticket: [14 — Store the event before the projection](14-store-the-event-before-the-projection-ticket.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [14 — Store the event before the projection](14-review.md)

Check: pass

## 1. Change

[x] `CoreEventDispatch.persist` returns the stored event from `applyEvent` with the acceptance.
[x] `DbAgent.storeThenPublish` pairs that event with the acceptance from `DbAgent.publishStoredChange`.
[x] `FileAgent.processPostEvents` returns that pair after it assigns the new graph.
[x] `cannedHandlers` in `tests/Server.Tests/TestBackend.fs` returns that pair.
[x] `Ev.withLiveIdWhenNoOps` sets the live event id when the event has no ops.
[x] `DbAgent.appendPersistedEvent` and the `appendEvent` field in `FileAgent.coreMailboxAccess` call `Ev.withLiveIdWhenNoOps`.
[x] `LoadedPersist.rememberQueue` holds the remember list for that agent.
[x] `MailboxContext.laterSteps` holds the file-step queue. `MailboxContext.laterArmed` marks the store turn.
[x] `orderGuardInstall`, `orderGuardDrop`, `projectionFailInstall`, and `projectionFailDrop` read SQL files in `tests/Server.Tests/fixtures`.
[x] `DbAgent.persistGraphProjection` keeps the `Map.toList` emptiness test. The review keeps that line for a later ticket.
[x] One `applyEvent` call still runs the effect, applies the graph in a local value, stores the event, then stores the graph.

## 2. Hard finding

[x] The order-guard scripts and the projection-failure scripts live in `tests/Server.Tests/fixtures`.
[x] ``a failed projection after a stored event advances the graph and the next edit writes both projections`` is the Outputs name. That name is 101 characters. The `let` line in `tests/Server.Tests/PersistApplyTests.fs` is 114 characters.

## 3. Suite

[x] `scripts/agent-test.sh --filter FullyQualifiedName~PersistApplyTests|FullyQualifiedName~CoreLoopNoticeTests|FullyQualifiedName~PersistThreadTests|FullyQualifiedName~CoreMailboxDoorTests|FullyQualifiedName~Issue41CoreMailboxTests server` passed 88, failed 0, skipped 0.
[x] `scripts/check-test.sh 4352` printed `DONE` and `/tmp/ambit-full-suite-20261208-123819.log`.
[x] Server passed 815, failed 0, skipped 1, total 816.
[x] The Server skip is ``Change.upload structure persistence preserves existing file mtime``.
[x] Shared passed 1952, failed 0, skipped 4, total 1956.

The Shared skips are

- ``reuses existing owned path without duplicating``
- ``planServerFilePresentOps transitions only matching absent files``
- ``listForPush without git still returns walk``
- ``recover silently drops a stale Replace and freezes the parent's children empty``

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 1.
[x] The scan printed `tests/Server.Tests/PersistApplyTests.fs:641 LONG (114)`.
[x] That line is the Outputs name in section 2.
[x] `Ev.withLiveIdWhenNoOps` is 5 lines.
[x] `CoreEventDispatch.persist` is 10 lines.
[x] `DbAgent.storeThenPublish` is 7 lines.
[x] `DbAgent.publishStoredChange` is 19 lines.
[x] `DbAgent.processPostEvents` is 22 lines.
[x] `FileAgent.processPostEvents` is 30 lines.
[x] `src/Server/Core/DbAgent.fs` is 792 lines.
