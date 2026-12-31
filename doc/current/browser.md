# Browser

Category: Capability

See Also:

[View](view.md)
[Operations](operations.md)
[Multi-client sync](sync-mvp.md)
[Desktop local files](desktop-local-files.md)
[Workspace file sync](workspace-file-sync.md)
[Gambol.Client](gambol-client.md)

The Browser is the spoken name for Gambol.Client.

## Job

[x] F# compiled to JavaScript with Fable.
[x] Client-side MVU loop for local-first outline editing, selection, and poll-and-change sync.
[x] Renders lines for visible occurrences and respects folding and opened state.
[x] Captures keys and drives edits through operations.
[x] Maintains selection state as a nodeview plus a span.
[x] Supports undo and redo as client-local history. The client submits inverse changes as normal edits.
[x] Model and update: F# compiled to JavaScript. Files: `src/Client/Update*.fs` and `src/Client/View.fs`, in `src/Client`.
[x] Writes the DOM through `Fable.Browser.Dom`. See `other/fable.browser.dom.fs` when needed.
[x] The update function has the shape `update : VM -> Msg -> VM * Cmd list`, or returns `VM` only when there are no commands.
[x] Keeps dependencies minimal. No React stack.
[x] Server serves the Browser under `/ambit` from `wwwroot`. Fable `--outDir`: `src/Server/wwwroot`.
[x] In the desktop shell, the Browser talks to `localhost` through the local proxy. Graph authority remains the cloud server.
[x] The App adds `/_desktop/*` for capabilities and local file access. Detail: Desktop local files.

## Commands

[x] Jump to Target (`Alt+j`, `j`) is Open. File: [Commands.fs](src/Client/Commands.fs) `jumpTargetOp`.
[x] A File node inside a named Workspace opens `/ambit/dav/{label}/{relative}` in a new tab. `fileOpenUrl` builds that URL from the Workspace node's kind. A Workspace name may contain `.`. File: [NodeDesktopPath.fs](src/Shared/NodeDesktopPath.fs).
[x] A File node outside a named Workspace has no URL. Jump to Target does nothing for that node. The name may contain `.` or no `.`.
[x] A File node does not fall back to link search.
[x] A Workspace node or a Directory node does nothing. A dot in the name is not an extension. A File node inside that Workspace or Directory still opens.
[x] Any other node opens a link from the node text, then the first Child, in a new tab.

## Run

### Sources

[x] `src/Client/Commands.fs`: `execRunOp`, `execCommandLine`, `submitQuery`, `execRunAfterCommand`
[x] `src/Shared/CommandRequest.fs`: `CommandRequest`
[x] `src/Shared/AmbleRun.fs`: `AmbleRun`

### Dispatch

[x] `execRunOp` tries `execCommandLine`, `submitQuery`, then `execRunAfterCommand`.
[x] `scanStopOnOwnerPath` stops on the first `?`, first-character `>`, or `=` from Focus to Zoom.
[x] `commandLineNodeOnOwnerPath` picks a `>` Focus, else a `>` scan-stop.
[x] `tryCommandLine` splits first-character `>` (no leading space) into `program` and `arguments`.
[x] Bare `>` or whitespace-only `>`: `tryCommandLine` returns `None`. `execCommandLine` posts nothing.
[x] `isQueryText` excludes `?` and `>`.
[x] `AmbleRun.shouldExec` and `AmbleRun.runPlan` skip first-character `>`.

### Target guard

[x] `isAllowedRunTarget` negates `GraphQuery.isWorkspaceOrSystemNode` ([Workspace graph](graph.md)).
[x] `runTargetError` returns `Error "cannot run on a workspace or system folder"`.
[x] `tryCommandLineStart`, `tryQueryStart`, and `tryStart` reject disallowed targets.
[x] `execRunOp`, `execCommandLine`, and `execRunAfterCommand` store `CmdLastResult.Error (Some "Run", msg)` on a rejected Focus or scan-stop and post nothing.

## First GraphAtEvent

[x] `SyncInfo.initial` in [View model sync](src/Shared/ViewModelSync.fs) sets `hasGraphAtEvent` false.
[x] `stateLoaded` in [Update](src/Client/Update.fs) sets `eventId` from `response.eventId` and sets `hasGraphAtEvent` true through `SyncInfo.withGraphAtEvent`. The flag is true for event id `EventId.zero` and for `isReady` false.
[x] `stateLoaded` sets `isServerReady` from `response.isReady` through `SyncInfo.withServerReady`.
[x] `pollTick` calls `SyncPlanner.tryStartPoll` with `model.eventId` when [Update helpers](src/Client/UpdateHelpers.fs) `graphAtEventLoaded` is true.
[x] [Update save](src/Client/UpdateSave.fs) `saveOpFor` reads `graphAtEventLoaded` first and sends Save when that flag is true.
[x] Callers of `saveOpFor`:

- Plain Save
- git Save
- desk Save

[x] [Update workspace load](src/Client/UpdateWorkspaceLoad.fs) `loadOpFor` reads `graphAtEventLoaded` first and sends Load when that flag is true.
[x] Callers of `loadOpFor`:

- Plain Load
- git Load
- desk Load

[x] `loadSaveCommandRequest` and `loadRequestFor` store `model.eventId` on the command.
[x] [Program](src/Client/Program.fs) `initialModel` sets `eventId` to `EventId.zero` and `syncInfo` to `SyncInfo.initial`.
[x] `finishPaint` dispatches `StateLoaded`, then calls `ensurePolling`, then `runBootPoll`. `runBootPoll` posts `currentPollRequest`. That request stores `model.eventId` and `currentWant`.

## Want

[x] `UpdateHelpers.currentWant` calls `Want.compose`.
[x] `Want.compose` in [Want](src/Shared/Want.fs) delegates to `Want.composeExcluding Set.empty` and keeps Absent Headers not in `excluded`.
[x] The walk is visible `Included` Nodes, then transitive `zoomRoot` owners toward `ROOT` (following `ownerParentByChild` else `node.owner`, stopping at `ROOT`, `Guid.Empty`, cycle, or an Absent id after emitting it), then four breadth-first child levels below `Included` via `IncludedDescendantIds.breadthFirstChildLevels`.
[x] `List.truncate 100` caps the `Want.composeExcluding` list.
[x] A held Header stays off that list, including a Parsed leaf whose child list is `[]`.
[x] `currentPollRequest` and `currentChangeRequest` store `currentWant` on `want`.
[x] `UpdateHelpers.rebasedSiteMap` calls `completeZoomIngress` when `zoomChanged` is false to complete `zoomIngress` along newly arrived owner ancestors toward `ROOT` while preserving any `Ref` ingress prefix.
[x] `ResidentProjection.installWantAnswer` in [Resident projection](src/Shared/ResidentProjection.fs) adds a Header only where that id is absent.
[x] `ResidentProjection.installWantAnswer` adds a child list only where that parent is absent from `graph.childMap`.
[x] A held Header stays.
[x] A held child list stays, including `[]`.

## Edit pause

[x] `RowView.Behavior.onEditKeyDown` in `src/Client/RowView.fs` calls `AutoDownloadTimer.armEditPause` on each key.
[x] Delay `editPauseDelayMs`: 1000 in `src/Client/RowView.fs`.
[x] `AutoDownloadTimer.armEditPause` in `src/Client/AutoDownloadTimer.fs` calls `armOrRearm`.
[x] Timeout id: `ref` `editPauseTimerId` in `src/Client/AutoDownloadTimer.fs`.
[x] `armOrRearm` clears the previous timeout id, stores the new id, and clears the id when the callback fires.
[x] The callback dispatches `UpdateHelpers.postTextOnEditPause` in `src/Client/UpdateHelpers.fs`.
[x] `postTextOnEditPause`, while `mode` is `Editing` and the edit input can be read, calls `commitTextEdit` with that text.
[x] `commitTextEdit` posts through `applyAndPost` when `tryTextCommitOps` returns ops.
[x] `withPostedEditing` stores the edit text on a new `Editing` value and leaves `mode` as `Editing`.

## Row select during an edit

[x] `UpdateOps.pointerActivateRowAtPos` in `src/Client/UpdateOps.fs`, while `mode` is `Editing`, calls `commitAndStartEditInstanceAtPos`.
[x] `commitAndStartEditInstanceAtPos` posts through `commitIfEditing`, then `ViewModelRowState.startEditInstanceAtPos` in `src/Shared/ViewModelRowState.fs` starts `Editing` on the clicked row at the click caret.
[x] `UpdateOps.selectRow` and `UpdateOps.selectInstance` in `src/Client/UpdateOps.fs`, while `mode` is `Editing`, call `commitTextEdit` and leave `mode` as `Editing`.

## Outline edge

[x] `UpdateHelpers.chooseMoveEditRow` in `src/Client/UpdateHelpers.fs` picks `MoveEditChoice` before any read of `edit-input`.
[x] Arrow up past the first visible row is `MoveEditChoice.Edge` with `EditCaret.Utf16Index 0`.
[x] Arrow down past the last visible row is `MoveEditChoice.Edge` with `EditCaret.EndOfText`.
[x] `UpdateHelpers.caretAtOutlineEdge` keeps `mode` as `Editing`, keeps that text, sets that caret, and returns an empty effect list.
[x] A selection with no focused instance, or a focused instance outside the visible rows, is `MoveEditChoice.Unmoved`. `UpdateHelpers.moveEditImpl` returns that model and an empty effect list.
[x] A neighbouring visible row goes through `UpdateHelpers.commitThenMoveEdit`. That path posts with `commitTextEdit` and opens that row in `Editing`.
[x] `UpdateEdit.moveEditUpAtClientX` and `UpdateEdit.moveEditDownAtClientX` in `src/Client/UpdateEdit.fs` call `moveEditImpl`.

## Explanation

Learning F# is a core project goal. For this reason, the Browser is authored in F#.

The Browser keeps the architecture benefits of MVU and avoids a heavy UI framework.
