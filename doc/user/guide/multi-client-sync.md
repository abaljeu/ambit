# Multi-Client Sync

Edits in the browser automatically get sent to the server.
Multiple browsers can operate simultaneously.
The server has a merge protocol so no edits get lost, although some conflicts will be highlighted and need resolution.

[x] A browser shows every server edit made since its last visit.
[x] A header that is Parsed without Children shows its children once the server is ready and the server holds those children.
[x] A poll or a sync update during typing leaves the caret in place.
