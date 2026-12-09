Check: pass

# 06 — Children missing on the first connect after idle

Ticket: [06 — Children missing on the first connect after idle](../06-children-missing-on-connect.md)

Spec: [Unlimited event history](../../spec.md)

Arch: [Unlimited event history architecture](../../arch.md)

Review: [06 — Children missing on the first connect after idle](06-review.md)

## 1. Status

[x] `Node.isParsedWithoutChildren` in `src/Shared/Model.fs` is the Parsed or PullingFile Header that is Loaded with no Children.
[x] The predicate is `Node.documentStateEnum` of `Current` or `PullingFile`, and `GraphChildren.tryGet` of `Some []`.
[x] `Node.isParsedWithoutChildren` is lines 287–291, 5 lines.
[x] `src/Shared/Model.fs` is 392 lines.

## 2. Callers

[x] `parsedWithoutChildren` in `src/Shared/Want.fs` keeps a present Header when `Node.isParsedWithoutChildren` is true.
[x] `composeWhenServerReady` lists those ids after the absent ids.
[x] `rowChildrenIndicator` in `src/Shared/ViewModelChildrenIndicator.fs` returns `RowChildrenIndicator.SolidCircle` when `Node.isParsedWithoutChildren` is true.
[x] `rowChildrenIndicator` is lines 16–24, 9 lines.
[x] `src/Shared/Want.fs` is 58 lines.
[x] `src/Shared/ViewModelChildrenIndicator.fs` is 34 lines.

## 3. Names

[x] ``composeWhenServerReady asks for a Parsed Header with no Children`` is the Want test name.
[x] ``ready Poll installs Children for a Parsed parent with no Children`` is the Poll test name.
[x] `parsedEmptyParent` in `tests/Server.Tests/BrowserResidencyClientTests.fs` builds that parent.

## 4. Suite

[x] `scripts/agent-test.sh --filter` on `tests/Shared.Tests` for `composeWhenServerReady` and `rowChildrenIndicator` passed 6, failed 0, skipped 0. Duration 47 ms.
[x] `scripts/agent-test.sh --filter` on `tests/Shared.Tests` for ``compose is empty when Included is Loaded`` passed 1, failed 0, skipped 0. Duration 55 ms.
[x] `scripts/agent-test.sh --filter` on `tests/Server.Tests` for `ready Poll installs Children` passed 1, failed 0, skipped 0. Duration 60 ms.

The shared filter for the indicator and the ready Want names

- ``composeWhenServerReady asks for a Parsed Header with no Children``
- ``rowChildrenIndicator is HollowCircle when children are Unloaded``
- ``rowChildrenIndicator is SlashedHollowCircle when document is Unparsed leaf``
- ``rowChildrenIndicator is SolidCircle for Loaded Parsed empty children``
- ``rowChildrenIndicator is FoldChevron when Loaded with children``
- ``rowChildrenIndicator stays SlashedHollowCircle when Unparsed has resident children``

## 5. Scan

[x] `python3 scripts/standards-scan.py --diff origin/staging` exited 0.
[x] Each binding in the measure block is 40 lines or under.
[x] The measure block lists `ancestorIds` and `loop` in `src/Client/UpdatePaste.fs`. Those bindings sit outside this diff.
