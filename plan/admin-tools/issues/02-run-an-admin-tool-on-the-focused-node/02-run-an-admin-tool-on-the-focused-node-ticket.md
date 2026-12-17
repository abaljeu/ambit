# 02 — Run an admin tool on the focused Node

**Status**: cancelled

Cancelled: [PR 732](https://github.com/abaljeu/ambit/pull/732) was suspended on 2026-12-17 as overcomplicated (35 files). Admin tools will be redesigned from scratch.

One job: A person chooses a registered admin tool, and the Browser places that tool's Actor on the focused Node. The person reads the report from the notice the poll already applies. The job is the model in [Map section 2](plan/admin-tools/map.md).

Type: coding

Blockers: [01 — Register admin tools and run one](plan/admin-tools/issues/01-register-admin-tools-and-run-one/01-register-admin-tools-and-run-one-ticket.md)

## Inputs

### Working

#### Commands

[x] `CommandId` and `allCommands` live in `src/Shared/CommandEntry.fs`. The last case and the last row are `About`, with `name = "About"`, `keys = []`, `keyScope = SelectionOrEditing`, and `iconId = None`.
[x] ``allCommands has unique ids for every CommandId case`` in `tests/Shared.Tests/CommandEntryTests.fs` requires one `allCommands` row per union case.
[x] `commandRegistry` in `src/Client/Commands.fs` ends with `cmd About (keyAlways aboutOp)`. `commandsForPalette` filters that list by key scope. `filteredCommands` filters the palette list by the query. `CommandEntry2` is `{ id: CommandId; name: string; run: CommandOp }`.
[x] `tryFocusedNodeId` is defined in `src/Shared/ViewModelSelection.fs` and re-exported by `ViewModel` in `src/Shared/ViewModelOps.fs`. `Commands.focusedSelectionId` uses it.
[x] `Controller.withDiagnostic` in `src/Client/Controller.fs` keeps a `lastCmdResult` the op already set, and sets `CmdLastResult.Ok` when the op leaves `lastCmdResult` unchanged.
[x] `CmdLastResult` in `src/Shared/ViewModel.fs` has `Detail of commandName: string option * message: string` and `Error of commandName: string option * message: string`.
[x] The command dock reads `CommandDockLayout`, not every `allCommands` row.

#### Model and effects

[x] `VM` in `src/Shared/ViewModel.fs` includes `serverCapabilities: ServerCapabilities option`. Full VM literals are `initialModel` in `src/Client/Program.fs`, `stateLoaded` in `src/Client/Update.fs`, `emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs`, and `modelFor` in `tests/Server.Tests/BrowserResidencyClientTests.fs`. `beforeFirstState` copies `emptyModel`.
[x] `SystemMsg` is matched in `update` in `src/Client/Update.fs`. `serverCapabilitiesDetected` sets `serverCapabilities` and returns `RequestWorkspaceRemotes`.
[x] `stateLoaded` copies `serverCapabilities` from the model.
[x] `Effect` in `src/Shared/ViewModelSync.fs` is the client effect list. `runEffect` inside `createRuntime` in `src/Client/App.fs` is the match on that list. It posts with `postJson` and `jsonMutatingPostHeaders`.
[x] `Program.fs` fetches `/{currentFile}/capabilities` with `fetchTextNoCacheWithFail` and dispatches `ServerCapabilitiesDetected`. `currentFile` is the first URL segment.
[x] `src/Client/Update.fs` is 751 lines. The file stays at or under 800 lines.

#### Admin tool wire

[x] `AdminToolRequest`, `AdminReport`, and `AdminToolInfo` are in `src/Shared/ServerCapabilities.fs` with their codecs.
[ ] After the blocker, `AdminReport` is the place reply.
[ ] `ok` true means the actor was placed.
[ ] `detail` is empty when `ok` is true.
[ ] `ok` false is the place sentence.
[ ] The tool report is `ActorReport` or `ActorFailed` on the `ActorStopped` notice.
[x] `GET /ambit/admin-tools` and `POST /ambit/admin-tool` are registered in `registerSaveRoutes`. `POST` uses `withAdmittedChanges`.

### Reference

[x] [Ticket rules](plan/context/ticket-rules.md) are the rules for this file.
[x] [Size limit](plan/context/size-limit.md) is 8 source files and 4 tests.
[x] Map section 2 is `plan/admin-tools/map.md`.

## Do not load

[ ] Closed: `src/Server/AdminTool.fs`, `src/Server/AdminRegistry.fs`, `src/Server/GitLock.fs`, `src/Shared/dotnet/GitRun.fs`, `src/Server/Api.fs`, and `src/Server/RouteRegistration.fs`. The blocker owns those files.
[ ] Closed: `src/Shared/CommandDockLayout.fs`. `RunAdminTool` stays off the dock.
[ ] Closed: a Browser check of Node kind. The actor checks the scope.
[ ] Closed: `src/Shared/ActorLive.fs`. The blocker shows the tool report from the notice.
[ ] Closed: `GLOSSARY.md`.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] Expand `CommandId` and `allCommands` in `src/Shared/CommandEntry.fs`. Append `RunAdminTool` after `About`. The row name is `Run admin tool`. `keys = []`. `keyScope = SelectionOrEditing`. `iconId = None`. Leave `commandRegistry` without a `RunAdminTool` row.
3. [ ] Expand `VM` in `src/Shared/ViewModel.fs` with `adminTools: AdminToolInfo list`. Expand `SystemMsg` with `AdminToolsReceived of AdminToolInfo list`.
4. [ ] Expand `initialModel` in `src/Client/Program.fs` with `adminTools = []`. Fetch `/{currentFile}/admin-tools` with `fetchTextNoCacheWithFail`, the same shape as the capabilities fetch. A decoded list dispatches `AdminToolsReceived`. A failed fetch or a failed decode dispatches `AdminToolsReceived []`.
5. [ ] Expand `stateLoaded` in `src/Client/Update.fs` so `adminTools` stays `model.adminTools`. Add `adminToolsReceived`, the same shape as `serverCapabilitiesDetected`, setting `adminTools` and returning no effect. Add the `AdminToolsReceived` arm in `update`. Keep `Update.fs` at or under 800 lines.
6. [ ] Expand `emptyModel` and `emptyModelAt` in `tests/Shared.Tests/VmTestHelpers.fs`, and `modelFor` in `tests/Server.Tests/BrowserResidencyClientTests.fs`, with `adminTools = []`. Leave every assertion as it is.
7. [ ] Expand `Effect` in `src/Shared/ViewModelSync.fs` with `RunAdminTool of toolName: string * nodeId: NodeId`.
8. [ ] Expand `commandsForPalette` in `src/Client/Commands.fs`. After the key-scope filter, append one `CommandEntry2` per `model.adminTools` item, in list order. `id` is `RunAdminTool`. `name` is the tool name. `run` reads `focusedSelectionId`. No focus sets `CmdLastResult.Error (None, "Focus a Node.")` and returns no effect. A focus returns `RunAdminTool` with that tool name and that Node id, and leaves `lastCmdResult` unchanged. The palette shows the name. The description stays on `adminTools`.
9. [ ] Expand `runEffect` inside `createRuntime` in `src/Client/App.fs`. `RunAdminTool` posts JSON to `"/" + currentFile + "/admin-tool"` with `postJson` and `jsonMutatingPostHeaders`. The body is the encoded `AdminToolRequest`. The completion dispatches `ApplyOp`. A decoded place reply with `ok` true leaves `lastCmdResult` unchanged. `ok` false sets `CmdLastResult.Error (Some toolName, detail)`. An HTTP error, a failed post, or a failed decode sets `CmdLastResult.Error (Some toolName, "Admin tool request failed.")`.

## Outputs

### Source

[ ] `src/Shared/CommandEntry.fs`
[ ] `src/Shared/ViewModel.fs`
[ ] `src/Client/Program.fs`
[ ] `src/Client/Update.fs`
[ ] `src/Shared/ViewModelSync.fs`
[ ] `src/Client/Commands.fs`
[ ] `src/Client/App.fs`

### Tests

[ ] `tests/Shared.Tests/VmTestHelpers.fs` — add `adminTools = []` on `emptyModel` and `emptyModelAt`. Assertions stay as they are.
[ ] `tests/Server.Tests/BrowserResidencyClientTests.fs` — add `adminTools = []` on `modelFor`. Assertions stay as they are.
[ ] `tests/Shared.Tests/CommandEntryTests.fs` — ``allCommands has unique ids for every CommandId case``
[ ] ``allCommands has unique ids for every CommandId case`` reflects `CommandId` union cases and asserts `allCommands` has the same count, distinct `id` values, and the same case set as the union. This ticket leaves that fact as it is. The new `RunAdminTool` row keeps it passing.

## Stop when

[ ] Rewrite `02-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.
[ ] Stop when the edit needs a file outside Inputs.
[ ] Stop when the Browser admits or refuses a Node by kind.
[ ] Stop when this ticket sets `lastCmdResult` from a tool report sentence.
[ ] Stop when `src/Client/Update.fs` would pass 800 lines.
[ ] Stop when a new test would be added, or a source file beyond the Outputs list would change.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `tests/Shared.Tests`: ``allCommands has unique ids for every CommandId case``
[ ] All executed tests pass.
[ ] Rewrite `02-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
