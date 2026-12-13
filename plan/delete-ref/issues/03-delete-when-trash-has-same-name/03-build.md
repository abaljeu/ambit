Check: pass

`ChangeAmendment.applyPosted` adds ops that permanently delete the older TRASH Node when a posted Replace would put a same-named Node under TRASH. The incoming Node keeps its name. A File and a Directory both take that path. When the occupant Header is already loaded, `claimTrashNodeName` plans the same release.

## Tests

- `scripts/agent-test.sh --filter "FullyQualifiedName~ChangeAmendmentTests|FullyQualifiedName~DeleteOpsTests" shared` passed 37.
- `scripts/agent-test.sh --filter "FullyQualifiedName~Delete replaces the previous TRASH file on disk" server` passed 1.
- Named checks inside those runs:
  - ``applyPosted deletes the older TRASH File and keeps the incoming name``
  - ``applyPosted deletes the older TRASH Directory and keeps the incoming name``
  - ``applyPosted rejects a name conflict outside TRASH``
  - ``planDeleteOps second Directory with same name as one already in TRASH applies``
  - ``Delete of an Unparsed File succeeds when TRASH has that File name``
  - ``Delete of a File keeps its name when TRASH has that File name``
  - ``Delete replaces the previous TRASH file on disk``
