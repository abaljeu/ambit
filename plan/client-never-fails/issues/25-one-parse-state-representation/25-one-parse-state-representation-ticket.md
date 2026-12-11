# 25 — One parse-state representation
**Status**: 
One job: The outliner never sees a Node shown as unparsed when the Server says it is parsed. The residency audit of 2026-12-11, recorded in the Notes of [Client never fails on server data](plan/client-never-fails/project.md), suspects that the Browser keeps parse state in several representations and writes it from three Notice appliers, so they can disagree.

Type: bug-fixing
Blockers: [23 — Confirmed-graph baseline](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md)

## Incident

[ ] Incident C: sometimes a Node shows as unparsed, though a refresh shows it parsed.
[ ] Suspected cause, by inference only: several representations of parse state and three Notice appliers can disagree. This cause needs a scope pass to confirm it before the build.

## Inputs

### Working

[x] `DocumentStateEnum` in `src/Shared/Model.fs` (lines 70–73) is `Current | Unparsed | PullingFile`.
[x] `ParseState` in `src/Shared/Model.fs` (lines 77–79) is `Parsed | Unparsed`.
[x] `DocumentState` in `src/Shared/Model.fs` (lines 87–92) holds `parseState`, `persistState`, `pullingFile`, `persistedVersion`, and `changedVersion`.
[x] `DocumentState.fromParts` and `DocumentState.toLegacy` in `src/Shared/Model.fs` (lines 96–115) convert between the record and `DocumentStateEnum`. `Node.documentStateEnum` (line 283) returns the legacy enum.
[x] `Node.Create` in `src/Shared/Model.fs` accepts both `documentState: DocumentStateEnum` and `parseState: ParseState` as optional arguments.
[x] `NoticeGraph.writeGraph` in `src/Shared/NoticeGraph.fs` (lines 82–87) writes parse state from a Notice. `SyncLogic.applyNoticeGraph` in `src/Shared/SyncLogic.fs` calls it for logged Notices, and `ChangeAmendment` calls it with `Notice.NodeUnparsed`.
[x] `Ev.applyNotice` in `src/Shared/History.fs` (lines 585–591) writes parse state through `documentStateFromNotice` and `Graph.setDocumentState`.
[x] `ResidentProjection.applyDocumentNotice` in `src/Shared/ResidentProjection.fs` (lines 41–50) writes parse state through `Ev.documentStateFromNotice` and `Graph.setDocumentState`. `BootCache` in `src/Shared/BootCache.fs` calls it.
[x] `Ev.documentStateFromNotice` in `src/Shared/History.fs` (lines 572–583) maps `NodeParsed` to `Current`, `NodeReceived` and `NodeUnparsed` to `Unparsed`, and `NodeUploading` to `PullingFile`.
[x] `GraphMutate.setDocumentState` in `src/Shared/GraphMutate.fs` (lines 192–206) takes a `DocumentStateEnum`.
[x] Readers of the legacy enum include `ViewModelChildrenIndicator`, `ViewModelRowState`, `DocumentPartition`, and `GraphProjection`.
[ ] To confirm in the scope pass: which applier writes which representation on each client path, and which disagreement produces incident C.

### Reference

[x] [Size limit](plan/context/size-limit.md) caps a ticket at 8 source files and 4 tests. Collapsing the representations may touch more files. If it does, stop and report the count to Alan before building.

## Do not load

[x] Closed: the confirmed Graph. [23 — Confirmed-graph baseline](plan/client-never-fails/issues/23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md) builds it.
[x] Closed: persist state, except where it shares the `DocumentState` record with parse state.
[x] Closed: Server parse scheduling.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Run the scope pass. Confirm or correct the cause of incident C and record it in Inputs.
3. [ ] Change the Browser so one representation holds parse state, and the readers read that one.
4. [ ] Change the three Notice appliers so one function writes parse state from a Notice.
5. [ ] Add the tests named in Outputs.

## Outputs

[ ] The one parse-state representation and the one Notice applier, in the files the scope pass names.
[ ] Test — a `Notice.NodeParsed` for a Node the Browser shows as unparsed makes the Node show as parsed, on each client path that applies Notices.
[ ] Test — a Want answer or Load that carries a parsed Header for an Absent id shows that Node as parsed.
[ ] `plan/client-never-fails/issues/25-one-parse-state-representation/25-one-parse-state-representation-ticket.md`

## Stop when

[ ] Rewrite `25-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the scope pass finds a cause other than the parse-state representations, and report it.
[ ] Stop when the change needs more than 8 source files, and report the count.
[ ] Stop when the change needs a wire change.

## Check

[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names in Outputs. The builder runs targeted tests only.
[ ] All executed tests pass.
[ ] Rewrite `25-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
