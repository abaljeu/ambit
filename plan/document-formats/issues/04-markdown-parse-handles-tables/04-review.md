# 04 — Markdown parse handles tables

Ticket: [[04-markdown-parse-handles-tables-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [19 and 04: Parse failure on Load is not silent; Markdown parse handles tables](https://github.com/abaljeu/ambit/pull/722) against `origin/staging`.

`mapPreviousLines` in [MdDocument](src/Shared/documents/MdDocument.fs) zips `parseOutlineLines` to the `serializeLines` rows that pass `isSubstantive`. The second `ImportDocument.planParseFile` of the three-line carrier table applies. The header node keeps `| first | second | third |`. The empty carrier stays empty.

## 1. Standards

- **Hard** — [F# source](.agents/rules/fsharp-source.md) limits a file to 800 lines. A file already over that limit is split when a change increases it. The split is three pieces, each under 400 lines, in a later commit that changes no behavior. `MdDocument.fs` is 936 lines. This diff raises it from 933. `isSubstantive` is lines 432–434. `mapPreviousLines` is lines 435–448. `python3 scripts/standards-scan.py --diff origin/staging` prints that file line and exits 1.

## 2. Spec

- No findings.

## 3. Arch

- No findings.

## 4. Tests

- No findings.
- ``second planParseFile of a carrier table applies`` in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) calls `ImportDocument.planParseFile`, then `applyGraphOnly`, then `planParseFile` again. It reads carrier text `""` and header text `| first | second | third |`. After the second apply it reads the same carrier id, the same header id, and those same texts.
- ``three-line table hangs under an empty carrier`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) is present. The full suite runs it.
- ``paste table line uses markdown path`` in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs) is present. The full suite runs it.
- `requireOk` lives in `tests/Shared.Tests/ImportDocumentTests.fs`.
- `applyGraphOnly` lives in `tests/Shared.Tests/ParseApplyHelpers.fs`. It calls `ChangeAmendment.applyForGraphOnly` in `src/Shared/ChangeAmendment.fs`.
- `Graph.create` and `Graph.addDetachedNode` live in `src/Shared/GraphBuild.fs`.
- `Graph.children` lives in `src/Shared/GraphOps.fs`.
- `Node.Create` and `NodeId.New` live in `src/Shared/Model.fs`.
- `Filename.create` lives in `src/Shared/Filename.fs`.
- `ImportDocument.planParseFile` lives in `src/Shared/dotnet/ImportDocument.fs`.
- `scripts/check-test.sh 2691` printed `DONE` and `/tmp/ambit-full-suite-20261212-161656.log`. The log ends `full suite finished`. `tests/Server.Tests` passed 833, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``. `tests/Shared.Tests` passed 1955, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** [19 — Investigate load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-investigate.md) records that the second parse of the three-line pipe table posts `Notice.ParseFailed` with `invalid ownership semantics: expected exactly one owner occurrence`.
- **Fix.** That reject is the bug this build fixes. The second parse of that table applies. [19 — Load parse failure is not silent](plan/parse-thread/issues/19-load-parse-failure-is-not-silent/19-load-parse-failure-is-not-silent-ticket.md) names a `.png` plan error of `cannot parse binary file` as its probe, and it names 04 — Markdown parse handles tables as the owner of the ownership reject.
- Accepted. ``second planParseFile of a carrier table applies`` applies that second parse. This review leaves the 19 — Load parse failure is not silent files as they stand.
