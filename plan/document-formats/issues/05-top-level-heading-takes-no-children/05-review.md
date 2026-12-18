# 05 — A top-level heading takes no children

Ticket: [[05-top-level-heading-takes-no-children-ticket.md]]
Spec: [[../../spec.md]]
Arch: [[../../arch.md]]

The range is pull request [05: A top-level heading takes no children](https://github.com/abaljeu/ambit/pull/746) against `origin/staging`. This round also scores commit `07a004ae` Adjust Shared tests so a top-level # heading takes no children.

[Document formats](plan/document-formats/project.md) has no `spec.md` and no `arch.md`. This review scores Spec against [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md) and [Workspace .md text format](plan/document-formats/workspace-format-md.md). This review scores Arch against [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md).

The net source diff is `classifyContent` in [Md outline](src/Shared/documents/MdOutline.fs) and `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs). Commit `07a004ae` changes only [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) and [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs). `parseAtxHeading` is unchanged. `MdWrite.fs` is unchanged. Re-parse files are unchanged.

`#` sits at outline depth 1. After `#`, `active` is 0. `##` through `######` sit at hash count − 1. A later depth-1 line pops the `#` frame in `popStack`. A later depth-2 line, such as a table header or an indented list item, still sees an open depth-1 frame. `##` now shares depth 1 with `#`, so the fold needs a marker that `#` takes no children. `hashCount` is that marker. The extra `popStack` after a `#` heading is the fold step that keeps a depth-2 line beside `#`.

Sentence tails of `#` still sit under that heading. This round leaves that parentage to Alan.

## 1. Standards

- **Judgement** — Argument Count. `outlineOf` in [Md outline](src/Shared/documents/MdOutline.fs) takes five positional arguments: `depth`, `text`, `kind`, `tableHeader`, and `hashCount`.
- `python3 scripts/standards-scan.py --diff origin/staging` exits 0. The scan printed `headingOutlineDepth` at 3 lines.
- [Md outline](src/Shared/documents/MdOutline.fs) is 258 lines. [Md read](src/Shared/documents/MdRead.fs) is 365 lines. [Md write](src/Shared/documents/MdWrite.fs) is 388 lines.
- `classifyContent` in [Md outline](src/Shared/documents/MdOutline.fs) is 34 lines. `placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) is 27 lines.
- [F# source](.agents/rules/fsharp-source.md) sets a function at 40 lines or under, a file at 800 lines or under, and a source line at 100 characters or under.

## 2. Spec

- **Extra** — `MdWrite.lineDepth` and `formatLine` in [Md write](src/Shared/documents/MdWrite.fs) still write `#` repeated to tree depth. A cold write of File-level `## Section` emits `# Section`. A cold write of `### Deep` under that heading emits `## Deep`. The ticket closes write. The parse depth change still changes those bytes.
- **Unnamed** — `OutlineLine.hashCount` in [Md outline](src/Shared/documents/MdOutline.fs) is a new field on the outline row. `placeFileLine` reads `line.hashCount = 1`. The ticket and the format spec leave that field unnamed.
- `classifyContent` maps `#` to depth 1 and sets `active` to 0. `##` through `######` map to hash count − 1. ``read of a top-level heading keeps following lines beside it`` reads the Hierarchy example and finds `# level 1`, the following plain line, and both `##` headings as File children.
- ``read of a level-2 heading keeps deeper lines as its children`` finds the first `##` holding the `level 2` lines, the list, and `### level 2`.
- ``read of a file that starts at level 2 keeps body under that heading`` finds `body` under `title` from `## title`.
- `hashCount` and the extra `popStack` in `placeFileLine` are the fold marker and close for a `#` heading that shares depth 1 with `##`. They keep a later table header at depth 2 beside `#`. ``heading with no paragraph inserts a table carrier`` places that carrier as a File child.

## 3. Arch

- No findings.
- Cold read still runs `MdOutline.parseOutlineLines` and `MdRead.read`.
- [Md reconcile](src/Shared/documents/MdReconcile.fs) still calls `MdRead.read` and `MdRead.rebuildFromAligned`.
- [Document format](src/Shared/documents/DocumentFormat.fs) cold parse still calls `MdRead.read`.
- [Markdown parse and write design](plan/document-formats/arch-md-parse-write.md) section 1 story path 1 still names flatten rows, then the depth fold, then classes.

## 4. Tests

- ``read of a top-level heading keeps following lines beside it`` in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) calls `MdRead.read` on the Hierarchy example. It checks four File children and an empty child list on `# level 1`.
- ``read of a level-2 heading keeps deeper lines as its children`` in that file calls `MdRead.read` on the same example. It checks six children of the first `##`, nested list items, and `###`.
- ``read of a heading after a top-level heading starts a new File child`` in that file checks that the second `##` is a File child whose only child text is `level 2`.
- ``read of a file that starts at level 2 keeps body under that heading`` in that file calls `MdRead.read` of `## title` then `body`. It checks `title` as the sole File child and `body` under `title`.
- The ticket Outputs list of existing tests lives in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs). Those tests now expect body, list, table, and section lines beside `#`.
- ``atx heading whose title starts with a number stays md-head`` in that file dropped the cold-write check that `## 1. What the role is` stays `##`.
- ``planParseFile md heading nests sections under the file`` in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) reads `# Agent Instructions`, `## Workspace Purpose`, and `- item`. File children length 2 replaces the old length 1. `Assert.NotEmpty` now reads children of the second File child. That second child is `## Workspace Purpose`, and its children include `- item`. The dropped `Assert.NotEmpty(Graph.children after h2.Head.id)` checked that same nested list under `##`. The nested-children check moved with the `##` node. The remaining assertions are File-child length 2 and a non-empty child list on the second File child.
- ``planParseFile md heading applies md-head and md-list classes`` in that file takes `sectionId` as the first File child and `itemId` as the second File child. It still checks `md-head`, `md-list`, and the cold-write bytes of `# section` and `- item`.
- ``planParseFile md reorder updates child order`` in that file takes `alpha` and `beta` as File children after `Title`. After reorder it still checks texts `Title`, `beta`, `alpha` and the same `betaId` and `alphaId`.
- ``planApplyCold md heading emits SetClasses md-head`` in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs) expects two top-level ids for `# Title` then `body`. It still checks `headId` as the first top-level id and `SetClasses` `md-head` on that id.
- ``paste of a heading document marks the heading md-head`` in that file expects three top-level ids for `# Document formats`, `Labels: wayfinder:map`, and `## Destination`. It still checks the first id text `Document formats` and `md-head` on that id.
- `requireOk`, `readDoc`, `kids`, `childTexts`, `hasClass`, `graphWithDocument`, and `withRead` live in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs).
- `requireOk` lives in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs). `applyGraphOnly` lives in [Parse apply helpers](tests/Shared.Tests/ParseApplyHelpers.fs).
- `stubRoot` and `requireOk` live in [Document cold parse tests](tests/Shared.Tests/DocumentColdParseTests.fs). `peelDocumentRootOps` lives in [Document cold parse](src/Shared/documents/DocumentColdParse.fs).
- `scripts/agent-test.sh --full` started pid 2733. `scripts/check-test.sh 2733` printed `DONE` and `/tmp/ambit-full-suite-20261218-183443.log`.
- `tests/Server.Tests` passed 852, skipped 1, failed 0. The skip is ``Change.upload structure persistence preserves existing file mtime``.
- `tests/Shared.Tests` passed 1985, skipped 4, failed 0. The skips are ``recover silently drops a stale Replace and freezes the parent's children empty``, ``reuses existing owned path without duplicating``, ``planServerFilePresentOps transitions only matching absent files``, and ``listForPush without git still returns walk``.
- `dotnet test tests/CloudAgents.Tests -nodeReuse:false -p:AMBIT_FULL_SUITE=1` passed 64, skipped 0, failed 0. `scripts/agent-test.sh --full` runs Server.Tests and Shared.Tests.

## 5. Miss

- No findings.

## 6. Found elsewhere

"The following issues were found beyond the ticket scope.  The fixes are suggested."

- **Problem.** `formatLine` in [Md write](src/Shared/documents/MdWrite.fs) writes `#` repeated to tree depth. A `##` heading that now sits at File depth 1 writes as `#`.
- **Fix.** A later write ticket should emit the stored hash count, or depth + 1 for `md-head` at File level that was `##` or deeper.
- Accepted. A cold write of `# Title`, `## Section`, and `### Deep` emitted `# Title`, `# Section`, and `## Deep`.

- **Problem.** [Workspace .md text format](plan/document-formats/workspace-format-md.md) **Tables** still says the carrier under `# H` is a child of that heading.
- **Fix.** Update those table examples so a table after `#` sits at the File level.
- Accepted. ``heading with no paragraph inserts a table carrier`` places the carrier beside `# H`.

- **Problem.** ``planParseFile md heading nests sections under the file`` in [Import document tests](tests/Shared.Tests/ImportDocumentTests.fs) still expects `## Workspace Purpose` under `# Agent Instructions`.
- **Fix.** Expect both headings as File children.
- Rejected. Commit `07a004ae` already expects two File children and a non-empty child list on the second File child.
