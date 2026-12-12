Check: pass

Delete of a File whose name is already an Owned File under TRASH drops that previous File from TRASH and keeps the incoming name. `validatePathMoves` accepts the destination. The disk path holds the incoming File.

## Tests

- `scripts/agent-test.sh` with no arguments ran `DeleteOpsTests`: passed 24.
- `scripts/agent-test.sh --filter "FullyQualifiedName~DocumentPersistenceTests.Change" server` passed 19, skipped 1.
- The named filters passed inside those runs:
  - ``Delete of an Unparsed File succeeds when TRASH has that File name``
  - ``Delete of a File keeps its name when TRASH has that File name``
  - ``Delete replaces the previous TRASH file on disk``
  - ``planDeleteOps second Directory with same name as one already in TRASH applies``
