# Browser

Category: Capability

See Also:

[View](view.md)
[Operations](operations.md)
[Multi-client sync](sync-mvp.md)
[Desktop local files](desktop-local-files.md)
[Workspace file sync](workspace-file-sync.md)
[Workspace graph](graph.md)
[Gambol.Client](gambol-client.md)

The Browser is the spoken name for Gambol.Client.

## Sources

- [Program.fs](src/Client/Program.fs) — boot and MVU wiring
- [Update.fs](src/Client/Update.fs) — MVU update and Sync transitions
- [View.fs](src/Client/View.fs) — DOM rendering
- [Commands.fs](src/Client/Commands.fs) — user Commands and Run dispatch
- [Want.fs](src/Shared/Want.fs) — Want-list composition
- [ResidentProjection.fs](src/Shared/ResidentProjection.fs) — Want-answer install into the resident Graph

## Job

[x] F# compiled to JavaScript with Fable.
[x] Client-side MVU loop (`update : VM -> Msg -> VM * Cmd list`) for local-first outline editing, Selection, and Poll-and-Change Sync.
[x] Renders visible occurrences from SiteMap while honoring Fold and Zoom.
[x] Captures input and applies edits through Ops.
[x] Maintains Selection as a focused occurrence plus a span.
[x] Supports Undo and Redo as client-local ClientHistory by submitting inverse Changes as normal edits.
[x] Writes the DOM directly through `Fable.Browser.Dom` with no React stack.
[x] Server serves the Fable bundle under `/ambit` from `wwwroot`.
[x] Inside the App, Browser talks to `localhost` through the local proxy while cloud Server keeps Graph authority; App adds `/_desktop/*` for capabilities and local file access.

## Editing

[x] While editing a Node, Browser commits pending text changes as normal Change requests after an edit pause or when moving Focus or Selection to another Node, while keeping editing mode active.

## Commands

[x] Open resolves a File Node inside a named Workspace to `/ambit/dav/{label}/{relative}` in a new tab; Normal Nodes open a link from their text or first Child.
[x] File Nodes outside a named Workspace, Workspace Nodes, and Directory Nodes do not fall back to link search.
[x] About formats the product name, purpose, program version, build date, and Server start time from the `GET /ambit` HTML shell into `#cmd-last-result`.

## Run

[x] Run dispatches from Focus by walking up the Owned chain toward Zoom to find a command stop: `>` starts a command-line Actor, `?` submits a query, and `=` or Amble syntax runs through Amble.

### Target guard

[x] Run rejects Workspace Nodes and system Nodes using the shared Workspace graph target guard that Server Mailbox also enforces.
[x] A rejected target records an error without posting an Order.

## First GraphAtEvent

[x] Browser holds Poll, Load, and Save requests until the initial GraphAtEvent has loaded, including when its event id is zero or Server is not yet ready.
[x] Once loaded, every Poll, Load, and Save carries the Browser's current event pointer, and boot starts polling immediately with the current Want list.

## Want

[x] Poll and Change requests carry a capped Want list of Absent Nodes ordered by priority: Included context Nodes, transitive Zoom-root owners toward ROOT, and four breadth-first child levels below Included context Nodes.
[x] Unanswered Want ids are excluded on subsequent rounds until a non-Notice Server Event arrives, so multi-round paging advances past missing Nodes.
[x] View changes and progressive Want replies trigger immediate follow-up Polls while idle; fill-only Want answers still install while busy without changing Sync state.
[x] Installing a Want answer fills Absent Headers and Absent child lists only; held Headers and held child lists, including empty lists on Parsed Nodes, stay untouched.
[x] As owner ancestors arrive, Browser completes the Zoom-root ingress path toward ROOT while preserving any Ref ingress prefix.

## Explanation

Learning F# is a core project goal. For this reason, the Browser is authored in F#.

The Browser keeps the architecture benefits of MVU and avoids a heavy UI framework.
