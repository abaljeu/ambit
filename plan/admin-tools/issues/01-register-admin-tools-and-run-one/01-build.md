# 01 — Register admin tools and run one build

Ticket: [01 — Register admin tools and run one](01-register-admin-tools-and-run-one-ticket.md)

- `Api.postAdminTool` passes `Some request.toolName` to `MailboxHost.postActorOrder`.
- `CoreMailboxApi.coreMailboxStartActorFromFunction` passes `None`.
- `CoreMailboxActors.postBuiltOrder` sets `PlacedOrder.commandName` to `None`.
- `CoreMailboxLoop.replyAffirmedStart` stores that placed name on the StartActor event.
- An empty placed name stores `commandName` `""`.
- `CoreEventDispatch.appendLifecycle` records a StartActor name for that Node.
- `CoreEventDispatch.actorStop` copies the recorded name.
- ``git status names the lock file and no live git process`` stores each StartActor with `commandName` `Git status`.
- That fact reads `Git status` on the report notice and on the File refusal notice.

Check: pass
