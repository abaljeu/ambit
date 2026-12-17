# 32 — Cursor and typed text jump to the top on a Server response

Check: pass

An `Editing` selection follows the focused node id when a sibling shifts that index. A non-empty draft does not stay on another row when the edited node is removed. `EditingCaretPreserve.sameFocus` compares the focused instance and node. A newly mounted edit box places the stored caret after `focusPreventScroll`.

## Tests

The three new tests failed before the source change and passed after it.

`scripts/agent-test.sh --filter "FullyQualifiedName~refreshSelection|FullyQualifiedName~retargetEditingSelection|FullyQualifiedName~EditingCaretPreserve|FullyQualifiedName~withSiteMap adapts" shared` passed.

- Passed: 20
- Failed: 0

`scripts/agent-test.sh` with no arguments ran `ViewModelRowStateTests`, `ViewModelSplitOpsTests`, and `ViewModelTests`.

- Passed: 239
- Failed: 0

## Ask

Review is the next step.

[Projects overview](plan/index.md) keeps [11 — Type while others change](plan/client-never-fails/issues/11-type-while-others-change/11-type-while-others-change-ticket.md) as the next ticket. That row is at the top.
