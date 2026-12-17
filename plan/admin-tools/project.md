# Admin tools

Stage: cancelled
Summary: A person runs a registered admin tool on the focused Node and reads its report, starting with Git status and Clear git lock.
Updated: 2026-12-17
Started: 2026-12-13

Cancelled: [PR 732](https://github.com/abaljeu/ambit/pull/732) was suspended on 2026-12-17 as overcomplicated (35 files). Admin tools will be redesigned from scratch.

Map: [map.md](map.md)

## Decision

A new admin tool touches two Server source files: the tool's module and its registration.

[ ] The tool's module is one new file under `src/Server/`. That file holds the tool's `ActorFunction`.
[ ] The registration is one added tool in `src/Server/AdminRegistry.fs`.
[ ] `src/Server/Gambol.Server.fsproj` gains one Compile line for that new file.
[ ] The Browser stays as it is.
[ ] The admin routes stay as they are.
[ ] `AdminToolRequest`, `AdminToolInfo`, `AdminReport`, and `ActorReport` stay as Map section 2 records them.

## Tickets

1. [01 — Register admin tools and run one](issues/01-register-admin-tools-and-run-one/01-register-admin-tools-and-run-one-ticket.md)
2. [02 — Run an admin tool on the focused Node](issues/02-run-an-admin-tool-on-the-focused-node/02-run-an-admin-tool-on-the-focused-node-ticket.md)
