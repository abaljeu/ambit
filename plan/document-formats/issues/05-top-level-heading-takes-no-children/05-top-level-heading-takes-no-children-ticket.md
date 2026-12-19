# 05 — A top-level heading takes no children

**Status:** refactor
**Type:** coding
**Blocked by:** None — can start immediately.

## Goal

Prior to this change, expanding a markdown File Node placed the rest of the file under a single `#` heading Node. Everything that was previously added under that `#` heading now attaches directly to the File Node.

## Rules

- Read and span trees
  - [x] `# ` (one hash) sits at outline depth 1 under the File Node, sets active heading depth to 0, and takes no children (`takesChildren = false`).
  - [x] `##` through `######` map to target depth `hashCount - 1` (1 through 5), normalized to active + 1 when skipping levels, and nest children as before.
  - [x] Heading lines stay one Node with no sentence split on read.
  - [x] `MdOutline.spanTree` builds the span tree shared by `DocumentFormat` cold parse and `MdReconcile` warm reconcile so tables after `# ` match `MdRead` without changing preorder row counts.
  - [x] `MdReconcile.readWarm` compares full `parseOutlineLines` instead of `flattenText`.
- Write
  - [x] A heading at depth greater than 1 emits `min(6, depth + 1)` hashes (clamped at 6).
  - [x] A depth-1 heading with substantive descendants emits `##` so write-read-write keeps ownership and hierarchy.
  - [x] A childless depth-1 heading emits `#` when it is the first depth-1 heading in the file or is followed by a non-heading substantive line, and `##` otherwise.
  - [x] Write never joins plain children onto an `md-head` line.
  - [x] List indentation reads `listIndent` recorded during serialization so nested lists after `# ` keep two-space steps per level.
- Spec
  - [x] [Workspace .md text format](../../workspace-format-md.md) matches these rules across **Line breaks**, **Hierarchy**, **Sentences**, **Tables**, **Identity**, and **Text to outline / outline to text**.

## Check

[x] Targeted tests (`MdDocumentTests`, `ImportDocumentTests`, `DocumentColdParseTests`): 95 passed, 0 failed.
[x] Mapped tests (`scripts/agent-test.sh`): 97 passed, 0 failed.
[x] Full suite (`scripts/agent-test.sh --full`): `Server.Tests` 853 passed, 1 skipped, 0 failed; `Shared.Tests` 1994 passed, 4 skipped, 0 failed.
[x] Fable client compile and esbuild bundle exited 0.
[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
