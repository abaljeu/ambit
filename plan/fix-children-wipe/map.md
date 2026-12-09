# Fix children wipe

## 1. Problem

In the live store, Nodes lost their owned child lists in three kinds of Workspace (graph-only, git-backed, desktop-mapped). Only some Nodes were hit. The UI showed each one as a filled circle: Parsed with an empty child list.

## 2. Solution

Find why Nodes lost their owned children, then fix the code path that caused it. Recovery was agreed unnecessary (Alan, 2026-11-25): the data was intact, and a startup error hid the children. [project.md](project.md) holds the findings and decisions.

## 3. Scope

The display and load fix for children missing on first connect, the Save and Upload guards, the persistent server error log and its uses, event history at startup, and the server write order. Each piece is one ticket in [[slices.md]].
