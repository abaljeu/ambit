# 05 — A top-level heading takes no children refactor

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

Review: [05 — A top-level heading takes no children](05-review.md)

Check: pass

## 1. What changed

[x] Alan accepted the review Miss on 2026-12-18. The first heading of a markdown file is `#`. Md that starts with `##` stays outside special-case write code. The write rule stays: the first depth-1 heading writes `#`, every later depth-1 heading writes `##`, and a heading at depth d > 1 writes d+1 hashes.
[x] `outlineOf` in [Md outline](src/Shared/documents/MdOutline.fs) is gone. `outlineLine` builds an `OutlineLine` with `tableHeader` false and `hashCount` 0. A heading sets `hashCount`. A table header sets `tableHeader`. That drops the five positional arguments.
[x] `takesNoChildren` in Md outline names a `#` heading line. `classifyContent` sets `active` to 0 from that predicate. `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) pops the stack from the same predicate.
[x] `isDepth1Heading` in [Md write](src/Shared/documents/MdWrite.fs) names a substantive depth-1 heading. `headingHashCount` uses that predicate for the first such heading and for the current line.
[x] `tailsForWrite` in Md write leaves heading children on their own file lines and calls `plainTails` for every other kind.
[x] `mdParseRows` in [Document format](src/Shared/documents/DocumentFormat.fs) expands one flatten row into parse rows. `parseMdText` collects those rows.
[x] [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) call `assertWriteReadWriteStable` from ``write read write of a first-line heading sentence tail keeps the input`` and from ``write of intro then two top-level headings uses one hash then two``. ``parse of a heading sentence line stays one span node`` checks Document format parse and Md reconcile parse with one local assertion. ``round trip of the Hierarchy example writes the same text`` calls `warmText`.
[x] Behavior is unchanged. **Tables** in [Workspace .md text format](plan/document-formats/workspace-format-md.md) is unchanged.

## 2. Net line count

[x] Md outline: 249 lines to 250 lines (`+1`).
[x] Md read: 366 lines to 366 lines (`0`).
[x] Md write: 415 lines to 419 lines (`+4`).
[x] Document format: 278 lines to 277 lines (`-1`).
[x] Md document tests: 1019 lines to 1003 lines (`-16`).
[x] Source and tests together: `-12` lines.

## 3. Tests

[x] `scripts/agent-test.sh --filter "FullyQualifiedName~MdDocumentTests|FullyQualifiedName~ImportDocumentTests|FullyQualifiedName~DocumentColdParseTests|FullyQualifiedName~ImportTextTests|FullyQualifiedName~OutlineReconcileTests|FullyQualifiedName~DocumentAssemblyTests" shared`
[x] Passed 134, failed 0, skipped 0.
[x] `python3 scripts/standards-scan.py --diff HEAD` exited 0.
