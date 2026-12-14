# 01 — Register admin tools and run one build

Ticket: [01 — Register admin tools and run one](01-register-admin-tools-and-run-one-ticket.md)

The Server registers Git status and Clear git lock. `GET /ambit/admin-tools` returns that list. `POST /ambit/admin-tool` runs the named tool when that tool's scope admits the Node, and returns the tool's report.

`AdminReport`, `AdminToolInfo`, and `AdminToolRequest` live in `src/Shared/ServerCapabilities.fs` with their codecs. Shared cannot reference Server. `ServerCapabilities.fs` is compiled before `Serialization.fs`, so the node id codec uses the same guid encode as `Serialization.encodeNodeId`.

## Check

[x] `scripts/agent-test.sh --filter` for each named fact in `tests/Server.Tests`: Passed 1, Failed 0
[x] `scripts/agent-test.sh` with no arguments: `GitLockTests` Passed 4, Failed 0; `GitRunTests` Passed 1, Failed 0

Check: pass
