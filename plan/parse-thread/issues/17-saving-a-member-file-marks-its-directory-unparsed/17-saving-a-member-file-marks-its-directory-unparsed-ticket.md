# 17 — Saving a member file marks its Directory Unparsed

**Status:** review
**Type:** coding
**Blocked by:** None — can start immediately

## Context

This ticket specifies what a persist operation does to parse status. Its scope is persist only.

Residency and parse status are two distinct fields on a Directory Node. Residency is whether the Graph holds the child list (Loaded when the child list is present, including an empty list; Unloaded when it is absent). Parse status is the document state Parsed or Unparsed. The slashed circle is parse status Unparsed. The hollow circle is Unloaded residency. An existing test, `rowChildrenIndicator stays SlashedHollowCircle when Unparsed has resident children` in [ViewModel row state tests](../../../../tests/Shared.Tests/ViewModelRowStateTests.fs), requires the slash to remain when children are already present. [Children indicator](../../../../src/Shared/ViewModelChildrenIndicator.fs) is correct by that design and stays unchanged.

## Rules

- **Persist marks nothing** — Persist operations do not mark anything Unparsed. This holds for a persist of an existing file and of a new file. A new file changes the Directory, but its persist still marks nothing.
- **Directory unchanged by persist** — A persist leaves its containing Directory's parse status unchanged.
- **When a Directory becomes Unparsed** — A Directory becomes Unparsed only if files in it are created or deleted, other than by the Save's own persist. Apart from that, its parse status changes only through an explicit parse or Load of that Directory.
- **Residency** — A persist leaves the Directory's residency unchanged.
- **Out of scope** — Making a Directory Parsed merely because its members are listed is not this ticket.

A Load of a Directory does not restore Parsed by itself. Load marks its subject Unparsed at the entry point ([15 — Load marks its subject Unparsed at the entry point](../15-load-marks-its-subject-unparsed-at-the-entry-point.md)). [131 — Reconcile parent drops its SetDocumentState](../../../core-refinement/issues/131-reconcile-parent-drops-setdocumentstate.md) is context: after stubs attach, a container Directory that was marked Unparsed is left without `Notice.NodeParsed`.

## Where the code is

1. **Indicator** — The slashed circle reads parse status Unparsed. It does not mean "no children loaded." Children can be present while the Directory stays Unparsed.
2. **Persist** — [Persist thread](../../../../src/Server/Core/PersistThread.fs) posts `Notice.NodePersisting`, `Notice.NodePersisted`, or `Notice.PersistFailed` for the node it writes. [Git transport actor](../../../../src/Server/GithubTransportActor.fs) `persistFocus` posts `Notice.NodeUnpersisted` and `Notice.NodeParsed` for the Save focus only, and only when that focus is not an ordinary node. Neither posts `Notice.NodeUnparsed` for a containing Directory. [Daily git save](../../../../src/Server/DailyGitSave.fs) commits repositories and posts no parse-status Notice.
3. **Persist may rewrite the parent Directory File** — [Document partition](../../../../src/Shared/DocumentPartition.fs) `containingDocumentRootIds` includes the enclosing Directory when the touched node is itself a document root, such as a File. [Document persist change](../../../../src/Server/DocumentPersistChange.fs) `persistGraphOps` and `persistGraphChange` can therefore rewrite that Directory's `.amb` when a child File is saved. That is a disk write. It is not a parse-status write.

The build confirms that no `Notice.NodeUnparsed` is posted for a node a persist wrote or for its containing Directory.

## What to build

Make the persist operation follow the rules above.

1. [x] **Parent parse status stays put** — A persist of a member File leaves its containing Directory's parse status unchanged. Parsed stays Parsed. Unparsed stays Unparsed.
2. [x] **Notices stay on core** — Any Notice still goes through core. Only core issues Notices.
3. [x] **Client marker unchanged** — Do not change [Children indicator](../../../../src/Shared/ViewModelChildrenIndicator.fs) or the slashed-circle test named above.
4. [x] **Out of scope** — Do not add a rule that a Directory whose members are listed is marked Parsed. That is not this ticket.
5. [x] **Test** — A persist of a member File, existing or new, leaves the containing Directory's parse status unchanged. The client indicator tests still pass.

## See also

- [131 — Reconcile parent drops its SetDocumentState](../../../core-refinement/issues/131-reconcile-parent-drops-setdocumentstate.md)
- [15 — Load marks its subject Unparsed at the entry point](../15-load-marks-its-subject-unparsed-at-the-entry-point.md)
