# Run

Category: Reference

See Also:

[Commands](doc/user/reference/commands.md)

These commands start a node, stop that work, or check the outline.

## Run

Keys: Ctrl+Enter and Alt+Enter. Any Mode.

What it does: Starts the focused node, or the nearest `?`, `>`, or `=` owner above it in the view.

[x] First character `>` (no leading space): command-line [Actor](doc/user/guide/actor.md), with the first word as program and the rest as arguments.
[x] Bare `>` or `>` with only spaces: does nothing.
[x] Runs in the node's enclosing folder (`ROOT` uses the data directory) with no shell.
[x] When the command ends, each output line becomes one child, replacing the node's children.
[x] After 1000 lines the last child reads `output truncated`.
[x] A missing folder or launch error marks the node `error` (red) and keeps existing children.
[x] An unparsed document fails without running the command or changing the node.
[x] First character `?`: named Actor.
[x] Contains `=`: query [Actor](doc/user/guide/query-language.md).
[x] Under an `=` owner: [Amble](doc/user/reference/amble-language.md).
[x] A live Actor on the node refuses a second Run. An edit sent with that Run stays.

### Refused nodes

[x] Workspace, including `ROOT`
[x] `Workspaces`
[x] `SYSTEM` and files or folders in `SYSTEM`
[x] `TRASH`

Related: [Cancel](#cancel).

## Cancel

Keys: Ctrl+Shift+Enter. Any Mode.

What it does: Stops the live run on the focused node. The command palette hides Cancel when there is no run to stop.

## Check graph

Keys: none. Run it from the [Command palette](search.md#command-palette). Any Mode.

What it does: Checks ownership in the outline. A failing node becomes the selection, and Ambit shows the error.
