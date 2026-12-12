Check: pass

# 21 — Fill-only Want installs

## 1. Current

[[../../../../doc/current/browser.md]]

[x] `UpdateHelpers.currentWant` calls `Want.compose`.
[x] A Want answer adds a Header only where that id is absent, and a child list only where that parent is absent from the child map.
[x] A held Header stays.
[x] A held child list stays, including `[]`.

[[../../../../doc/current/want-nodes.md]]

[x] The install claim points at Browser Want.

## 2. User

[[../../../../doc/user/guide/multi-client-sync.md]]

[x] A poll or a sync update fills a header the browser does not hold.
[x] A header the browser already holds keeps its text and its children through a poll or a sync update, including a header with no children.
[x] A poll or a sync update during typing leaves the caret in place.

## 3. Found elsewhere

[[../../project.md]]

[x] The 2026-12-11 Notes bullet stays. A held child list is the true one.
