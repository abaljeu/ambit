# Run

Category: Reference

See Also:

[Commands](doc/user/reference/commands.md)

These commands start a node, stop that work, or check the outline.

## Run

Keys: Ctrl+Enter and Alt+Enter. Any Mode.

What it does: A line whose first character is `>` (with no leading whitespace) posts a command-line [Actor](doc/user/guide/actor.md) run, taking the first word after optional whitespace as the program and the rest as arguments, winning over `=`. A bare `>`, or a `>` followed only by whitespace, does nothing. A line that starts with `?` starts that Actor. A line that contains `=` (including `= expr` and `name = expr`) starts a query [Actor](doc/user/guide/query-language.md). The [Amble](doc/user/reference/amble-language.md) evaluator runs on a line under an `=` owner when no `?` or `>` owner sits above it.

[x] Run on a first-character `>` line with a program (on focus or reached by an owner scan, on any node kind) posts the command-line run; a bare `>` or `>` followed only by whitespace does nothing.
[x] A second query Run on a line that already has a live Actor fails. A change sent with that Run stays in the outline.

Related: [Cancel](#cancel).

## Cancel

Keys: Ctrl+Shift+Enter. Any Mode.

What it does: Stops the live run on the focused node. The command palette hides Cancel when there is no run to stop.

## Check graph

Keys: none. Run it from the [Command palette](search.md#command-palette). Any Mode.

What it does: Checks ownership in the outline. A failing node becomes the selection, and Ambit shows the error.
