# Slicing work 2

Follow [[plan/context/slicing-work.md]], with three changes:

1. Make the folder `plan/<slug>/issues/` if it is missing.
2. For each slice, the ticket-creator agent follows [[plan/context/ticket-work2.md]] instead of [[plan/context/ticket-work.md]], inside `issues/`.
3. In each new ticket folder, make an empty `reports/` folder with a `.gitkeep` file, so extra reports have a place to go.

The work file is still `plan/<slug>/slices.md`, as in [[plan/context/slicing-work.md]]; older Projects may call it `sequence.md`.

The handback is the ticket folder that agent made. When that ticket is created, update [Projects overview](../index.md) following [Stage](../../doc/agents/project-status.md).

## Stop before it gets big

Count the distinct source files the Project's tickets will change. Planning files do not count: ticket files, `CONTEXT.md` files, and reports. Before a ticket would take that count past about 30 source files, stop. Write no more tickets. Report to Alan the count so far and the change that spreads across the most tickets, and wait.
