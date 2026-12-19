# 05 — A top-level heading takes no children

## 1. Current

[[../../../../doc/current/gambol-shared-documents.md]]

[x] Parts: top-level `# ` heading at depth 1 under the File Node with `takesChildren = false` and active heading depth 0; `##` through `######` map to `hashCount - 1`.
[x] Parts: heading lines stay one Node with no sentence split on read and no plain-child join on write.
[x] Parts: `MdOutline.spanTree` in `src/Shared/documents/MdOutline.fs` is shared by `DocumentFormat` cold parse and `MdReconcile` warm reconcile.
[x] Parts: `MdWrite` heading hash assignment and direct `listIndent`.

## 2. User

[[../../../../doc/user/guide/file-mapping.md]]

[x] Fixed the `"a a markdown heading"` typo.
[x] Added claims for top-level `#` headings directly under the File Node, `##` through `######` nesting, and single-Node headings.

## 3. Found elsewhere

[[../../arch-md-parse-write.md]]

[x] Updated story paths and section 3 Module map for `MdOutline`, `MdWrite`, `MdRead`, `MdReconcile`, and `DocumentFormat`.

[[../../workspace-format-md.md]]

[x] Updated **Line breaks**, **Hierarchy**, **Sentences**, **Tables**, **Identity**, and **Text to outline / outline to text**.

[[../../../../doc/reference/formats/code-shape.md]]

[x] Added `MdOutline.spanTree` to the markdown module summary.
