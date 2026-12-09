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

[x] `currentWant` calls `Want.compose` when `model.syncInfo.isServerReady` is false.
[x] `currentWant` calls `Want.composeWhenServerReady` when `model.syncInfo.isServerReady` is true.
[x] `Want.compose` in [Want](src/Shared/Want.fs) keeps an Absent Header.
[x] `Want.compose` and `Want.composeWhenServerReady` share one walk: the Included walk, then the three child ranks.
[x] `List.truncate 100` caps the `Want.compose` list.
[x] `Want.composeWhenServerReady` keeps an Absent Header, then a Header where `Node.isParsedWithoutChildren` is true.
[x] `Want.composeWhenServerReady` lists Absent ids first, in walk order.
[x] `Want.composeWhenServerReady` lists Parsed without Children ids after the Absent ids, in walk order.
[x] `List.truncate 100` caps the joined `Want.composeWhenServerReady` list.
[x] `Node.isParsedWithoutChildren` in [Model](src/Shared/Model.fs) is the status Parsed without Children.
[x] `Node.isParsedWithoutChildren` is a Resident Header whose `Node.documentStateEnum` is `Current` or `PullingFile`, and whose `GraphChildren.tryGet` is `Some []`.
[x] On a walk with no Parsed without Children Header, `Want.composeWhenServerReady` returns the same ids as `Want.compose`.
[x] `currentPollRequest` and `currentChangeRequest` store `currentWant` on `want`.
[x] A Poll whose `childMap` lists Children for a Parsed without Children Header installs those Children.
[x] The next `currentWant` omits a Header once its Children are installed.

## Explanation

Learning F# is a core project goal. For this reason, the Browser is authored in F#.

The Browser keeps the architecture benefits of MVU and avoids a heavy UI framework.
