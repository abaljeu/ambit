# 29 — Undo reverses the Node edits of a parse
**Status**: build
One job: After a user parses a document, Undo reverses the Node edits that the parse made, and the document's parse state stays as it is.

Type: bug-fixing
Blockers: none

This is a bug-fixing ticket. It follows [[plan/context/bug-fix-sequence.md]]: investigate, build, review, refactor, doc.

On 2026-12-12 at 1:20 PM ET Alan reported: "It seems parse is not undoable. Expectation: undo would not revert the parse status, but it would reverse the node edits."

At 1:22 PM ET Alan added: "It may be bigger than a simple bug fix. I wonder if remote changes are recognized as locally undoable. To investigate." The scope of this ticket may therefore grow beyond a simple bug fix. The investigate step reports back before any fix is decided.

This ticket is separate from [28 — Undo succeeds inside an unparsed document](../28-undo-succeeds-in-unparsed-document/28-undo-succeeds-in-unparsed-document-ticket.md) and from [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md), so that each pull request stays one coherent ticket.

## Incident

[ ] On 2026-12-12 Alan found that, after he parsed a document, Undo did not reverse the Node edits the parse made.
[ ] The report is [29 — Investigate](29-investigate.md). A Parse Change reaches the Graph through `foldProjectedEvents` and stays outside `ClientHistory`. The fix is not chosen.

## Rules

1. After a parse, Undo reverses the Node edits that the parse made.
2. Undo does not revert the parse state. This keeps the safety valve of [28 — Undo succeeds inside an unparsed document](../28-undo-succeeds-in-unparsed-document/28-undo-succeeds-in-unparsed-document-ticket.md): undo never modifies parse state.

## Open questions for the investigate step

1. Are changes that arrive from elsewhere treated as locally undoable, and should they be? "From elsewhere" covers Server events from another tab or client, Server-side changes, and the Node edits of a parse if they arrive that way.
2. Which kinds of changes enter the local undo history?
3. Is the parse case one instance of a broader gap?

The investigate step maps these and reports back. It does not decide them for Alan.

## Inputs

### Working

[x] The user's parse of a File Node is the contextual Load. `CommandEntry.contextualTarget` in `src/Shared/CommandEntry.fs` (lines 77 and 106) gives `ParseFile rootId` for an owned Node inside a File Node. `WorkspaceUpload.plan` in `src/Shared/WorkspaceUpload.fs` (line 82) turns `ParseFile` into `ParseServerDisk` when there is no desktop push. The client then submits a mailbox Load for that subject (`stackLoad` in `src/Client/UpdateWorkspaceSync.fs`, line 217). The browser client builds no parse ops of its own.
[x] `DocumentPersistWrite.planParseFile` in `src/Server/DocumentPersistWrite.fs` (line 120) calls `ImportDocument.planParseFile` in `src/Shared/dotnet/ImportDocument.fs` (line 23), which calls `DocumentParseOps.planApplyArtifact`. The result is ordinary ops. `DocumentColdParse` in `src/Shared/documents/DocumentColdParse.fs` (lines 30–64 and 214) writes `Op.NewSpecialNode`, `Op.NewNode`, `Op.SetText`, `Op.SetName`, `Op.SetClasses`, and `Op.Replace`. The plan can also add `Op.SetUpdateTime` for the file's modification time.
[x] `ParseThread.postParseOps` in `src/Server/ParseThread.fs` (line 178) posts `Notice.NodeParsing`, then posts the parse ops as an Event with `commandName` `"Parse"` and `authority` `"Parse"` through `GraphOnlyChangePost.mint` in `src/Server/GraphOnlyChangePost.fs` (line 9) and `CoreDoor.postGraphOnly`. `LazyLoadReconciliationServer.fs` (line 204) also posts parse chunks with `commandName` `"Parse"`.
[x] Parse state changes through Notices. `NoticeGraph.writeGraph` in `src/Shared/NoticeGraph.fs` (line 84) sets `ParseState.Parsed` for `Notice.NodeParsed`. No `Op` case carries parse state, as [28 — Investigate](../28-undo-succeeds-in-unparsed-document/28-investigate.md) confirmed.
[x] The browser client records an Event in its undo history only in `SyncLogic.applyLocalEvent` in `src/Shared/SyncLogic.fs` (lines 317–331), which calls `ClientHistory.record` (line 326). The callers of `applyLocalEvent` are `applyAndPost` in `src/Client/UpdateHelpers.fs` (line 216), `applyAndPostSync` in `src/Client/UpdateWorkspaceSync.fs` (line 85), and `applyStructureLocally` in that same file (line 128). These are the client's own posted edits.
[x] Server Events reach the client through `SyncLogic.applyServerTail` and `SyncLogic.applySyncResponse`, which call `foldProjectedEvents` (`src/Shared/SyncLogic.fs`, line 149). `foldProjectedEvents` applies the ops and the Notices and does not call `ClientHistory.record`. So a Parse Event from the Server reaches the client's Nodes without being recorded in the client's undo history. Whether any other path records it is for the investigate step.
[x] `ClientHistory.approve` in `src/Shared/ClientHistory.fs` is called from catch-up and acknowledgement code (`src/Shared/SyncLogic.fs`, lines 501 and 571). It stamps Server ids onto Events already in the history. It adds no Event.
[x] `ClientHistory.undoEvent` in `src/Shared/ClientHistory.fs` (line 55) takes the latest action from `eventPast` with `tryTakeAction`. `Ev.isAction` in `src/Shared/History.fs` (line 596) is true when `Ev.ops` returns `Some`. `ClientHistory.undo` returns `None` when the history holds no action.
[x] `UpdateOps.undoOp` in `src/Client/UpdateOps.fs` (line 731) calls `SyncLogic.applyLocalUndo`. When that returns `None`, it sets `lastCmdResult` to `CmdLastResult.undoResult None`, which `src/Shared/ViewModel.fs` (line 280) displays as `Undo: nothing to undo`.

### Reference

- [[plan/context/bug-fix-sequence.md]]
- [[plan/context/ticket-rules.md]]
- [28 — Undo succeeds inside an unparsed document](../28-undo-succeeds-in-unparsed-document/28-undo-succeeds-in-unparsed-document-ticket.md), for the safety valve that undo never modifies parse state.
- [28 — Investigate](../28-undo-succeeds-in-unparsed-document/28-investigate.md), for the undo paths and the parse-state facts.

## Do not load

- Other Projects under `plan/`.

## Out of scope

- The confirmed-graph baseline and the failed-undo catch-up behavior of [23 — Confirmed-graph baseline](../23-confirmed-graph-baseline/23-confirmed-graph-baseline-ticket.md).
- The parse-state representation of [25 — One parse-state representation](../25-one-parse-state-representation/25-one-parse-state-representation-ticket.md).

## Process

1. [x] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [x] Investigate: reproduce Undo after a parse, or name the evidence that shows what Undo does then. Trace how the parse's Node edits reach the browser client and whether they enter the client's undo history.
3. [x] Investigate: answer open question 1. Map whether changes that arrive from elsewhere (Server events from another tab or client, Server-side changes, and the parse's Node edits if they arrive that way) are treated as locally undoable, and list the options for whether they should be.
4. [x] Investigate: answer open question 2. Map which kinds of changes enter the local undo history.
5. [x] Investigate: answer open question 3. Say whether the parse case is one instance of a broader gap.
6. [x] Investigate: write `29-investigate.md` with the cause, the files and functions, the answers to the open questions, and the smallest fix that meets rules 1 and 2, and say if the fix would grow the scope beyond a simple bug fix. Report back before any fix is decided. Change no source code.

## Outputs

- To be filled after the investigate step reports back and the fix is decided.

## Stop when

[ ] Rewrite `29-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names.
[ ] All executed tests pass.
[ ] Rewrite `29-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
