# 05 — A top-level heading takes no children

## 1. Current

[[../../../../doc/current/gambol-shared-documents.md]]

[x] Parts keeps the table header id on a re-parse and `mapPreviousLines` matching substantive lines.

## 2. User

[[../../../../doc/user/reference/commands/files.md]]

[[../../../../doc/user/guide/file-mapping.md]]

[x] Files keeps the Load command.
[x] File mapping keeps a markdown heading as a structural css class.

## 3. Found elsewhere

[[../../arch-md-parse-write.md]]

[x] Story path 1.2 records `#` at depth 1 with no children, `##` through `######` at hash count − 1, flexible read, and a heading line as one Node.
[x] Story path 2.2 records that write never joins a line onto a heading.
[x] Story path 2.3 records the file's first depth-1 heading as `#`, every later depth-1 heading as `##`, and depth d > 1 as d+1 hashes.

[[../../issues/03-parse-and-write-markdown-lists-sentences-and-tables.md]]

[x] Sentences records that a heading line stays one Node.
[x] Write round-trip points heading hashes at **Heading** in Workspace .md text format.

[x] **Tables** in [Workspace .md text format](plan/document-formats/workspace-format-md.md) stays unread.

## 4. Stage

[x] Status is `try`.
[x] [Document formats](../../project.md) Stage stays `build`.
[x] [Projects overview](../../../index.md) keeps this ticket as the next ticket.
