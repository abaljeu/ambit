# Multi-Client Sync

Edits in the browser automatically get sent to the server.
Multiple browsers can operate simultaneously.
The server has a merge protocol so no edits get lost, although some conflicts will be highlighted and need resolution.

[x] A browser shows every server edit made since its last visit.
[x] A poll or a sync update fills a header the browser does not hold.
[x] A header the browser already holds keeps its text and its children through a poll or a sync update, including a header with no children.
[x] A poll or a sync update during typing leaves the caret in place.
[x] A failed undo of one unsent edit during catch-up stops sync.
[x] The error names that edit.
[x] The error tells you to reload the page.
[x] The error says your unsaved changes will be lost.
