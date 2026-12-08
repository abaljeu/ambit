# Slicing work 2

Follow [[plan/context/slicing-work.md]], with three changes:

1. Make the folder `plan/<slug>/issues/` if it is missing.
2. For each slice, the ticket-creator agent follows [[plan/context/ticket-work2.md]] instead of [[plan/context/ticket-work.md]], inside `issues/`.
3. In each new ticket folder, make an empty `reports/` folder with a `.gitkeep` file, so extra reports have a place to go.

[[plan/context/slicing-work.md]] defines the `slices.md` work file.

The handback is the ticket folder that agent made. When that ticket is created, update [Projects overview](../index.md) following [Project work](project-work.md).

## Keep each ticket small

Each ticket changes at most about 10 distinct source files. Planning files do not count: ticket files, `CONTEXT.md` files, and reports. When a slice would change more, split it into smaller slices before writing its ticket. When it cannot be split, stop, report to Alan the slice and its file count, and wait. There is no limit on the Project as a whole.
