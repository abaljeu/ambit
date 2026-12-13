# Editing

Category: Reference

See Also:

[Commands](doc/user/reference/commands.md)

These commands change node text, classes, or the last change.

## Edit node

Keys: Enter. Selection Mode.

What it does: Starts Edit Mode on the focused node's text, with the caret at the end.

## Typing pause

[x] While you edit a row, a one-second pause in typing saves the edit.
[x] Edit Mode stays on.
[x] The caret stays where you were typing.
[x] Selecting another row during an edit keeps Edit Mode.

## Split at cursor

Keys: Enter. Edit Mode.

What it does: Splits the node at the caret. Text after the caret becomes the next node.

## Delete

Keys: Delete and Backspace. Selection Mode.

What it does: Delete removes that link to the node. When the link is the owner and another link exists, that other link becomes the owner. When it is the last link, Trash becomes the owner, and deleting it from Trash removes the node for good.

[x] Delete of a file in an Unparsed folder, when refused, names that folder. A folder named docs shows `Delete: the owning directory docs is unparsed; parse it first`.
[x] Load that folder, then delete the file.
[x] Delete of a node that has a name, when Trash already holds a node of that name, ignoring case, removes that earlier node for good.
[x] Delete removes that earlier Trash node when the node is not on screen.
[x] The earlier folder leaves Trash with the nodes it contains.
[x] The node you delete keeps its name.
[x] The Trash path holds the file you just deleted.
[x] Several nodes in one Delete share that name: the first node keeps the name.
[x] Each later node takes the next unused name. `notes.txt` is followed by `notes1.txt`.

## Join with previous

Keys: Backspace. Edit Mode.

What it does: At the start of the text, appends this text to the previous visible node and removes this node. Elsewhere, Backspace deletes text.

## Join with next

Keys: Delete. Edit Mode.

What it does: At the end of the text, appends the next visible node to this text and removes that node. A node that has children does not join. Elsewhere, Delete deletes text.

## Escape

Keys: Escape. Any Mode.

What it does: In Edit Mode, commits the text and returns to Selection Mode. In Selection Mode, reduces the selection to the focused node.

## Undo

Keys: Ctrl+Z and `z`. Any Mode.

What it does: Reverses the last change. When nothing can be undone, Ambit reports that.

## Redo

Keys: Ctrl+Y and `y`. Any Mode.

What it does: Applies the last undone change again. When nothing can be redone, Ambit reports that.

## Unparsed document

[x] Undo and Redo work inside an Unparsed document.
[x] An ordinary edit inside an Unparsed document stays refused.

## After a restart

[x] After a restart, Undo and Redo reach a change made after that restart.
[x] A change from before that restart: Ambit reports `target Event is from before the restart`.

## Edit classes

Keys: `.` and Alt+`.`. Any Mode.

What it does: Opens a prompt of the classes on the selected nodes, except names that start with `amb-`. Submitting replaces those classes and keeps the `amb-` classes.

## Toggle bold

Keys: Ctrl+B and `b`. Any Mode.

What it does: Turns the class `b` on or off for every selected node.

## Toggle italic

Keys: Ctrl+I and `i`. Any Mode.

What it does: Turns the class `i` on or off for every selected node.

## Toggle check

Keys: Space. Selection Mode.

What it does: Turns the class `check` on or off for every selected node.
