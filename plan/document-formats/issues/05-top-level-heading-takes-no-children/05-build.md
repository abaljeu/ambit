# 05 — A top-level heading takes no children build

Ticket: [05 — A top-level heading takes no children](05-top-level-heading-takes-no-children-ticket.md)

## Edit

`classifyContent` in [Md outline](src/Shared/documents/MdOutline.fs) maps `#` to depth 1 and `##` through `######` to hash count − 1. After `#`, `active` is 0. `parseOutlineLines` still starts `active` at 0 and threads that value.

`placeFileLine` in [Md read](src/Shared/documents/MdRead.fs) pops a `#` heading after its sentence tails, so a later pipe line at depth 2 sits beside that heading.

## Test

The four named reads in [Md document tests](tests/Shared.Tests/MdDocumentTests.fs) call `MdRead.read`. Existing tests that pinned body, list, table, or section order under `#` now expect those lines beside the `#` heading.

## Check

Check: pass
