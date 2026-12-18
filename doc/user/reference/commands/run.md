# Run

Category: Reference

See Also:

[Commands](doc/user/reference/commands.md)

These commands start a node, stop that work, or check the outline.

## Run

Keys: Ctrl+Enter and Alt+Enter. Any Mode.

What it does: Starts the focused node, or the nearest `?`, `>`, or `=` owner above it in the view.

[x] A `>` at the start of the node (no leading space) starts a command-line [Actor](doc/user/guide/actor.md), with the first word as the program and the rest as arguments. A bare `>`, or `>` followed only by spaces, does nothing.
[x] A `?` at the start of the node starts that Actor.
[x] A node that contains `=` (and does not start with `?` or `>`) starts a query [Actor](doc/user/guide/query-language.md).
[x] A node under an `=` owner, with no `?` or `>` owner above it, runs [Amble](doc/user/reference/amble-language.md).
[x] Run refuses a Workspace (including `ROOT`), `Workspaces`, `SYSTEM`, `TRASH`, and files or folders in `SYSTEM` (`cannot run on a workspace or system folder`).
[x] A second Run on a node that already has a live Actor fails. A change sent with that Run stays in the outline.

Related: [Cancel](#cancel).

## Cancel

Keys: Ctrl+Shift+Enter. Any Mode.

What it does: Stops the live run on the focused node. The command palette hides Cancel when there is no run to stop.

## Check graph

Keys: none. Run it from the [Command palette](search.md#command-palette). Any Mode.

What it does: Checks ownership in the outline. A failing node becomes the selection, and Ambit shows the error.
