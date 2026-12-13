# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]
Review: [[03-review.md]]

Check: pass

## 1. Change

[x] `introducedReplaceChildren` in `src/Shared/GraphQuery.fs` holds the full-list versus partial-span rule.
[x] A full list is index 0 and the old span equals the current list.
[x] A full list keeps children whose id and ref are already in the old list.
[x] A partial span treats every new child as introduced.
[x] `GraphMutate.replace` calls `introducedReplaceChildren` with the Replace index and the current child list.
[x] `introducedOwnedNames` in `src/Shared/ChangeAmendment.fs` calls `introducedReplaceChildren` at index 0.
[x] `History.applyReplace` calls `GraphMutate.replace` with index 0.
[x] `ownedLowerNamesOf` in `src/Shared/GraphQuery.fs` lists each owned child as an id and a lowercase Filename.
[x] `siblingOwnedNameConflict` and `introducedOwnedNames` call `ownedLowerNamesOf`.

## 2. Hard finding

[x] No findings.

## 3. Suite

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~ChangeAmendmentTests|FullyQualifiedName~GraphQueryTests|FullyQualifiedName~name conflict" shared` passed 23, failed 0, total 23.
[x] The run includes ``applyPosted deletes the older TRASH File and keeps the incoming name``.
[x] The run includes ``applyPosted deletes the older TRASH Directory and keeps the incoming name``.
[x] The run includes ``applyPosted rejects a name conflict outside TRASH``.
[x] The run includes ``artifactNameConflict ignores foreign-only duplicate names``.
[x] The run includes ``Replace rejects move of nested file onto root when workspace name conflicts``.

## 4. Scan

[x] `python3 scripts/standards-scan.py` printed `introducedReplaceChildren` at 18 lines and `ownedLowerNamesOf` at 16 lines.
[x] `python3 scripts/measure-fs-size.py` measured `siblingOwnedNameConflict` at 33 lines and `introducedOwnedNames` at 11 lines.
[x] Each measured binding is 40 lines or under.
[x] Each new source line is 100 characters or under.
