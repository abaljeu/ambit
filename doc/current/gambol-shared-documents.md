# Gambol.Shared.Documents

Category: Building block

See Also:

[Gambol.Shared](gambol-shared.md)
[Gambol.Client](gambol-client.md)
[Gambol.Shared.DotNet](gambol-shared-dotnet.md)
[Gambol.Shared.Tests](gambol-shared-tests.md)

This library selects a codec for one persisted artifact and reads and writes through that codec.

## Role

[x] [Gambol.Client](gambol-client.md), [Gambol.Shared.DotNet](gambol-shared-dotnet.md), and [Gambol.Shared.Tests](gambol-shared-tests.md) reference this project.

## Interface

[x] [Gambol.Shared.Documents.fsproj](src/Shared/documents/Gambol.Shared.Documents.fsproj): class library
[x] `DocumentFormat` classifies a relative path as Amb, Markdown, C-style, or plain text.
[x] Binary extension: not a codec.
[x] Cold handlers do not use Diff.
[x] Warm reconcile needs Diff from outside this project.

## Parts

[x] A re-parse of a table under its empty carrier line keeps the header's id.
[x] `mapPreviousLines` in `src/Shared/documents/MdWrite.fs` matches only substantive lines.
[x] Top-level `# ` heading: outline depth 1 under the File Node, `takesChildren = false`, active heading depth 0.
[x] `##` through `######` headings: target depth `hashCount - 1` (1 through 5), normalized to active + 1 when skipping levels.
[x] Heading lines stay one Node: no sentence split on read and no plain-child join on write.
[x] `MdOutline.spanTree` in `src/Shared/documents/MdOutline.fs`: shared by `DocumentFormat` cold parse and `MdReconcile` warm reconcile.
[x] `MdWrite` heading hash assignment: `##` for depth-1 with substantive descendants; `#` for childless depth-1 when first or followed by a non-heading substantive line, else `##`; `min(6, depth + 1)` for depth greater than 1.
[x] `MdWrite` list indentation: reads `listIndent` recorded during serialization.

## Depends on

[x] References [Gambol.Shared](gambol-shared.md).

## Explanation

Fable can compile cold handlers.
