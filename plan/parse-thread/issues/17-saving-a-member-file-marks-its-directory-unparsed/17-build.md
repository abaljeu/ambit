# 17 — Saving a member file marks its Directory Unparsed build

Ticket: [17 — Saving a member file marks its Directory Unparsed](17-saving-a-member-file-marks-its-directory-unparsed-ticket.md)

## Persist

The persist path posts no `Notice.NodeUnparsed` for the node it wrote or for its containing Directory. This build changes no source file.

[Persist thread](../../../../src/Server/Core/PersistThread.fs) `runRequest` posts only

- `Notice.NodePersisting`
- `Notice.NodePersisted`
- `Notice.PersistFailed`

[Git transport actor](../../../../src/Server/GithubTransportActor.fs) `persistFocus` posts `Notice.NodeUnpersisted` and `Notice.NodeParsed` for the Save focus only. [Document persist change](../../../../src/Server/DocumentPersistChange.fs) `persistNode` and `persistGraphChange` write disk. `persistGraphChange` can rewrite the parent Directory File. The graph it returns keeps that Directory's parse status and its child list. The stamp sets the update time and Persisted. It does not set parse status. [Daily git save](../../../../src/Server/DailyGitSave.fs) posts no parse-status Notice.

[Children indicator](../../../../src/Shared/ViewModelChildrenIndicator.fs) is unchanged.

## Tests

`tests/Server.Tests/DocumentPersistChangeTests.fs`:

- ``persist of an existing member file leaves the Directory parse status`` persists an edited member file with `persistGraphChange` and `persistNode`. Parsed stays Parsed. Unparsed stays Unparsed. The Directory stays Loaded with the same children. The member file's parse status stays put.
- ``persist of a new member file leaves the Directory parse status`` creates the member file with `persistNode`. The same Directory facts hold.

## Check

Check: pass

`scripts/agent-test.sh --filter` for the two new facts passed 2, failed 0.

`scripts/agent-test.sh --filter FullyQualifiedName~DocumentPersistenceTests` passed 57, skipped 1, failed 0.

`scripts/agent-test.sh --filter` for ``rowChildrenIndicator stays SlashedHollowCircle when Unparsed has resident children`` passed 1, failed 0.

`scripts/agent-test.sh` with no arguments selects `DocumentPersistChangeTests` from the file name. That filter matches no test, because the module is `DocumentPersistenceTests.Change`.

Full suite, `AMBIT_FULL_SUITE=1`: Server passed 812, skipped 1, total 813, failed 0. Shared passed 1953, skipped 4, total 1957, failed 0.
