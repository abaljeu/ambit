# About command

## 1. Problem

A person using Ambit has no command that shows the product name, the purpose, the program version, the build date, and the server start time.

## 2. Solution

The command palette has About. About reads those facts from the HTML the Browser already fetched for `GET /ambit`, and shows them in `#cmd-last-result`.

## 3. Scope

This Project is one ticket, [01 — Add an About command](issues/01-add-an-about-command/01-add-an-about-command-ticket.md).

About is its own Project.

- [13 — Program version in the error log](../fix-children-wipe/issues/13-program-version-in-error-log/13-program-version-in-error-log-ticket.md) owns the `START` line in the error log.
- [End-user wiki](../end-user-wiki/project.md) owns the wiki.
- [File node Open](../file-node-open/project.md) owns Open on a File node.

The version, the build date, and the server start time stay in the served HTML for the life of the server run. The decisions are in the ticket.
