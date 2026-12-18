Check: pass

- `ChangeAmendment.applyPosted` amends a TRASH Replace on `name conflict` or `old span does not match`. It releases every colliding older TRASH Node, keeps non-colliding siblings, and appends the incoming Nodes onto the Server's current TRASH Children.
- `GraphQuery.artifactNameConflict` and `GraphMutate.replace` see File Nodes and Directory Nodes Owned under an introduced Normal Node.
- `ViewModelDeleteOps.claimTrashNodeName` releases every loaded TRASH twin of the deleted Node and of its Normal-owned artifacts.
- `DocumentPersistChange` deletes each released TRASH File or Directory from disk before any move, regardless of case, and writes nothing inside a released Directory.
- Merged [PR 744 — Fix Server build under .NET SDK 10.0.115 (rename land to landFile)](https://github.com/abaljeu/ambit/pull/744) into this branch so the solution compiles cleanly under SDK 10.0.115.

## Tests

- `dotnet build gambol.sln -nodeReuse:false`: 0 warnings, 0 errors.
- `scripts/agent-test.sh` (mapped tests with local PostgreSQL): `tests/Server.Tests` passed 30, failed 0; `tests/Shared.Tests` passed 48, failed 0.
- All 8 tests named in [03 — Delete succeeds when trash has a same-named file](03-delete-when-trash-has-same-name-ticket.md) passed through `scripts/agent-test.sh --filter`.
- `dotnet test tests/CloudAgents.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1`: passed 64, failed 0, skipped 0.
- `scripts/agent-test.sh --full` (`tests/Server.Tests` with local PostgreSQL): passed 848, failed 0, skipped 1 (total 849).
- `scripts/agent-test.sh --full` (`tests/Shared.Tests`): passed 1981, failed 0, skipped 4 (total 1985).
