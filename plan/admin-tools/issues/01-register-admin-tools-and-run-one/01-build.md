# 01 — Register admin tools and run one build

Ticket: [01 — Register admin tools and run one](01-register-admin-tools-and-run-one-ticket.md)

The stop-name table stays for this build. `CoreActorPool` live rows hold the node and no command name. The event log already stores each StartActor name and each ActorStop. A walk of that log, taking the newest StartActor or ActorStop for the node, can replace the table. This build drops the row when ActorStop is stored. The table then holds a NodeId only while a StartActor with a non-empty name is stored and its stop is not stored yet.

- `notePlacedStopName` removes the NodeId when the body is `ActorStop`.
- `appendLifecycle` calls `notePlacedStopName`, so `runCancel` clears the row.
- `actorStop` reads the name, copies it onto the stop event, then calls `notePlacedStopName`.
- A second `actorStop` on that node, with no new StartActor, stores `commandName` `""`.
- ``git status names the lock file and no live git process`` reads `Git status` on the report notice and on the File refusal notice, then stores that second stop as `commandName` `""`.

Check: pass
