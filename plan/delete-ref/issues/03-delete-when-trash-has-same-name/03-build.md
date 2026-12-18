Check: pass

- `ChangeAmendment.applyPosted` amends a TRASH Replace on `name conflict` or `old span does not match`. It releases every colliding older TRASH Node, keeps non-colliding siblings, and appends the incoming Nodes onto the Server's current TRASH Children.
- `GraphQuery.artifactNameConflict` and `GraphMutate.replace` see File Nodes and Directory Nodes Owned under an introduced Normal Node.
- `ViewModelDeleteOps.claimTrashNodeName` releases every loaded TRASH twin of the deleted Node and of its Normal-owned artifacts.
- `DocumentPersistChange` deletes each released TRASH File or Directory from disk before any move, regardless of case, and writes nothing inside a released Directory.

## Tests

- `scripts/agent-test.sh` with no arguments ran `tests/Server.Tests`. Its only failures were the DB failures below.
- Each test the ticket names passed through `scripts/agent-test.sh --filter`.
- `tests/Shared.Tests` full run passed 1980, skipped 4.
- `tests/Server.Tests` full run: 695 passed. 148 failed, each with `DB tests require TEST_DB_CONNECTION_STRING`. This VM has no test database.

## Found elsewhere

- `src/Server` does not compile under SDK 10.0.115: a parameter or record field named `land` raises FS0062 as an error in `WorkspaceUploadLock.fs`, `WorkspaceDavMethods.fs`, `WorkspaceWebDav.fs`, and `RouteRegistration.fs`. Staging fails the same way. The server runs above used a local rename to `landFn` that this build does not commit.
