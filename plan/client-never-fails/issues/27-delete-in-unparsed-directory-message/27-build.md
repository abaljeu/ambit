# 27 — Name the unparsed owning Directory Node when a delete is refused

Check: pass

`Op.applyAllowing` names the unparsed owning Directory Node or Workspace Node. For Directory Node `docs`, the apply message is `the owning directory docs is unparsed; parse it first`. A blocking File Node keeps `operation cannot modify an unparsed document; parse it first`.

`Op.undo` keeps `unparsedDocumentError`. A later ticket removes the unparsed-document prohibition from `Op.undo`.

The build changed one test the ticket Check does not name:

- `unparsed invariant also applies to directory and workspace documents`

`scripts/agent-test.sh --filter` for that test, the two Delete tests, and the unparsed File Node apply tests passed: 7 tests.

`scripts/agent-test.sh` with no arguments ran `FullyQualifiedName~HistoryTests`. 63 tests passed.
