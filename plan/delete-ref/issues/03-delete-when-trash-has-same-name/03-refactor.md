# 03 — Delete succeeds when trash has a same-named file

Ticket: [[03-delete-when-trash-has-same-name-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]
Review: [[03-review.md]]

Check: pass

## 1. Change

[x] `PathMoveDisk` in `src/Server/DocumentPersistChange.fs` holds `dataDir`, `preGraph`, `postGraph`, and `vacated`.
[x] `pathMoveDisk` builds that record from the data directory and the two Graphs. `vacated` is `vacatedTrashFilePaths` for that change.
[x] `executeCoalescedMove` takes `PathMoveDisk` and `DocumentPathMove`.
[x] `validatePathMoves` and `executePathMoves` each build one `PathMoveDisk` and pass that record into the move fold.
[x] `omittedTrashFileIds` is the shared list of Owned Files under TRASH that the post Graph omits. `withoutOmittedTrashFiles` and `vacatedTrashFilePaths` call that list.

## 2. Hard finding

[x] The review names Argument Count on `executeCoalescedMove`. The signature is `executeCoalescedMove (disk: PathMoveDisk) (move: DocumentPathMove)`.

## 3. Suite

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~DocumentPersistenceTests.Change|FullyQualifiedName~DocumentPathMoveExecutionTests" server` passed 29, skipped 1, failed 0, total 30. The skip is ``upload structure persistence preserves existing file mtime``.
[x] `scripts/agent-test.sh --filter "FullyQualifiedName~Delete replaces the previous TRASH file on disk" server` passed 1, failed 0, total 1.

## 4. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` printed the new bindings. Each binding is 40 lines or under. Each new source line is 100 characters or under.
