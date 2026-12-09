Check: pass

# 06 — Children missing on the first connect after idle

## 1. Current

[[../../../../doc/current/browser.md]]

[x] `currentWant` calls `Want.composeWhenServerReady` when `SyncInfo.isServerReady` is true.
[x] That call keeps a Header whose status is Parsed without Children. The predicate is `Node.isParsedWithoutChildren`.
[x] `currentWant` calls `Want.compose` when `SyncInfo.isServerReady` is false.
[x] A Poll whose `childMap` lists Children for that Header installs those Children.
[x] The next `currentWant` omits that Header.

## 2. User

[[../../../../doc/user/guide/multi-client-sync.md]]

[x] A header that is Parsed without Children shows its children once the server is ready and the server holds those children.

## 3. Found elsewhere

[06 — Children missing on the first connect after idle](06-review.md) has no fix to apply.
