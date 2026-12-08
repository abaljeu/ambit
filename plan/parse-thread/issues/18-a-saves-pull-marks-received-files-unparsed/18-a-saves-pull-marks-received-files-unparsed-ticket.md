# 18 — A Save's pull marks received files Unparsed

**Status:** review
**Type:** coding
**Blocked by:** None — can start immediately

## Context

This ticket specifies what the pull portion of a Save does to parse status. When a repository has a remote, a Save pulls from it. The persist portion of a Save is out of scope; [17 — Saving a member file marks its Directory Unparsed](../17-saving-a-member-file-marks-its-directory-unparsed/17-saving-a-member-file-marks-its-directory-unparsed-ticket.md) covers it.

The marks follow [Parse thread architecture](../../arch.md) story path 18 items 5 and 6, the same rules a git Load pull uses.

## Rules

- **Received file** — Pulling a file always marks that file Unparsed.
- **Added file** — When the pulled file is new, its containing Directory Node is marked Unparsed.
- **Removed file** — When the pull removes a file, its containing Directory Node is marked Unparsed, per item 6.
- **Renamed file** — A renamed file marks the Directory Node it leaves and the Directory Node it enters Unparsed, per item 6.
- **Modified file** — A modified file leaves its containing Directory Node Current, per item 6.
- **Absent Directory** — Per item 6, when the containing Directory Node is absent, the pull marks the nearest ancestor Directory Node that exists. A file at the top of the workspace uses the Workspace Node.
- **Persist out of scope** — Files the Save's own persist wrote are covered by ticket 17.

## What to build

Make the pull portion of a Save follow the rules above.

1. [x] **Received files marked** — A Save's pull marks each file it receives Unparsed.
2. [x] **Added and removed files mark the Directory** — A Save's pull marks the containing Directory Node Unparsed for a file it adds or removes.
3. [x] **Renamed files mark both Directories** — A Save's pull marks the Directory Node a renamed file leaves and the Directory Node it enters Unparsed.
4. [x] **Modified files leave the Directory** — A Save's pull leaves the containing Directory Node Current for a file it modifies.
5. [x] **Notices stay on core** — Any Notice still goes through core. Only core issues Notices.
6. [x] **Test** — The existing test `git Save pull marks a received file Unparsed before push` still passes. Add tests showing that a Save's pull marks the containing Directory Node Unparsed for an added file and for a removed file, that a renamed file marks both the Directory Node it leaves and the one it enters, and that a modified file leaves its containing Directory Node Current.

## See also

- [12 — Git pull marks each received file Unparsed](../12-git-pull-marks-each-received-file-unparsed.md)
- [13 — Git pull marks containing Directories Unparsed](../13-git-pull-marks-containing-directories-unparsed.md)
- [17 — Saving a member file marks its Directory Unparsed](../17-saving-a-member-file-marks-its-directory-unparsed/17-saving-a-member-file-marks-its-directory-unparsed-ticket.md)
