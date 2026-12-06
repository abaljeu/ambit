# Projects overview

This file lists every feature-set Project under `plan/`.

## How this is kept current

Update this file in the same commit as any Project Stage change, any ticket Status change, a new ticket, or a landed ticket.

Stage and Summary are copied from that Project's `project.md`. That file stays the record. This index is derived from `project.md` and from ticket Status lines and Blocked-by lines.

The Next ticket row uses those Status and Blocked-by lines. Which ticket is next, and whether it can start, follows the section Ready to build.

Left out of this catalog:

- the Roadmap, `plan/roadmap/`
- `plan/oldplans/`
- `plan/context/`

Row order:

1. build
2. slice
3. spec
4. chart
5. done
6. dead

Stage unclear follows those groups. Its Stage cell keeps the words from that Project's `project.md`.

## Build

| Project | Stage | Summary |
| --- | --- | --- |
| [Actor as client](actor-as-client/project.md) | build | `startFunction` is the one pool start. An Actor is a thread from the .NET thread pool and runs an actor function. `Order.StartActor` of `ActorOrder` carries that function, and the log stores it as-is. |
| [Architecture](architecture/project.md) | build | A browsable description of how Gambol is coded and how it runs. |
| [Auto-download persisted files](auto-download-persisted-files/project.md) | build | Auto-download and filesize peels delivered; four runtime checks are tabled until the user decides to resume HITL verification. |
| [bot-channel](bot-channel/project.md) | build | Ambit is a Slack-like direct-message channel to Grok Bots. The oneshot library ticket 24 — CloudAgents Grok Bot oneshot stream, plus Actor wiring tickets 05 — Run Agent Actor Grok Bot oneshot, 06 — Wake response URL, and 08 — gbot keep-open listening, are `done`. 2026-11-30 spec revision: the outbound wake is a small initial send (focus and context nodes plus poll ids) and invites Poll for the rest, with Query Scripts so the receiver does not hand-assemble raw Poll results. Frontier is that revised spec, then eventual 01 — CoreActorPool sessionId + deliver + commandId exclusivity through 03 — gbot Run Agent: wake + inbox → Focus stream. |
| [Browser residency](browser-residency/project.md) | build | The Browser starts with a small bootstrap Graph and grows from ViewModel-derived Wants: Unloaded Included Nodes, then their Children, then the grandchildren. An Unloaded Node shows a hollow-circle Bullet until its Children arrive. Every post-Event and Poll carries Changes plus the current Want. |
| [Class toggle keys](class-toggle-keys/project.md) | build | Bind keys so a person can toggle cssClasses `b`, `i`, and `check` on the current Selection through the existing SetClasses path. |
| [Client start time](client-start-time/project.md) | build | On App refresh after a prior Session, the Browser shows the Graph from a local IndexedDB snapshot plus stored Changes, then does a Poll, so the user does not wait for `/state` while a blank screen or Loading... is visible. |
| [core-refinement](core-refinement/project.md) | build | Sequel to Core creation: refine Core so that after transport lands files, Core works through disk and Graph changes (Parse stack, Persist stack, state axes) until everything is updated. |
| [Daily git save](daily-git-save/project.md) | build | The Server saves Graph documents in App DataDir. Commit that directory each day so the operator can recover those files from git without a manual commit. |
| [Delete Ref](delete-ref/project.md) | build | A person uses a Ref in Children to link to a Node Owned elsewhere in the Graph; this Project makes Delete unlink that appearance from Children and leave the Node in place, and makes Delete of an Owned Node with a self-Ref finish: the command must not hang and must not promote the self-Ref. |
| [Document formats](document-formats/project.md) | build | Remaining document formats (including XML read/write) after the workspace file model baseline. |
| [Event-sourced ops](event-sourced-ops/project.md) | build | Give one semantic standard for how an Actor's Change enters a Graph so every Actor uses the same path and concurrent work merges instead of being refused. |
| [Expression Language](expression-language/project.md) | build | Specify and implement a Prolog-like Expression language in Amble. The language extends path references with a left-to-right word pipeline over the Graph and yields Node, text, and number Answers for Find. |
| [File node Open](file-node-open/project.md) | build | Extend the existing Open command (which opens links) so that on a File node it opens the server's copy of the file with the browser's native handling. |
| [github-transport](github-transport/project.md) | build | Server Actor pulls from and pushes to a Workspace GitHub remote (round-trip v1: remote-wins pull, fast-forward push). After core-refinement is done, this Project only locks the workspace, receives the files, and informs the revised Core of changes; Core works through the updates. The App stays thin. Skip on that remote is whatever `.gitignore` already says. |
| [Large-node cursor perf](large-node-cursor-perf/project.md) | build | When one Node has a large Children list in the SiteMap, make Selection, Focus, and delete among the Children stay fast in the Browser. |
| [Online search](online-search/project.md) | build | Two specs in one file. Find opens on the residency search. Server evaluation of a run line returns existing Node ids. Inserting Refs under the query line stays a separate ticket. |
| [Owner-edge database repair](owner-edge-db-repair/project.md) | build | Persisted Owned Children can fail to be a tree. After Server restart, every surviving non-ROOT Node has exactly one Owned parent that reaches ROOT, unreachable Nodes are deleted, and a reachable Node with no Owned parent has a Ref promoted to Owned, durable with no History Change. |
| [Parse thread](parse-thread/project.md) | build | A continuous Server parse thread turns file-shaped disk into Graph, takes priority from Browser wants, and emits Changes. A continuous persist thread turns Graph into disk. Both add Notice through the mailbox private function. The core loop sets the axes. |
| [Single event source](single-event-source/project.md) | build | One Event source means one ordered stream, with one event id. Connected Events are queued in order, posted in that order, and processed in that order. A later Event does not pass an earlier connected Event. A posted list is applied in order, as one unit; lists from different clients do not interleave. The only rejection is the credential check. That check refuses the whole list before anything applies. Otherwise every posted list applies whole. Then the Core creation architecture matches what this Project created. |
| [Split-node origin TRACE](split-node-trace/project.md) | build | Name the origin of obscure line deletion on Enter node-split, undo pending so Poll/sync can apply the Server merge, and re-apply leftover trailing pending so the person still sees those edits. |

## Slice

| Project | Stage | Summary |
| --- | --- | --- |
| [Command-line actor](command-line-actor/project.md) | slice | Run on a node whose text starts with `>` starts a server actor that runs the program named by the first word with the rest as arguments, in the node's enclosing directory, and turns the output lines into child nodes. |
| [Commit event id](commit-event-id/project.md) | slice | Every git commit Ambit makes records the id of the event that started that Save or Load, written as `rev N`. Scope now is recording only. |
| [Debug reload](debug-reload/project.md) | slice | Tell a person on watch how to load debug modules and how to pick up an esbuild rebuild with a hard-reload of the Browser. |
| [WebView2 Azure origin](webview2-azure-origin/project.md) | slice | After Azure host discovery, the App WebView2 document origin is Azure `/ambit`, so cookie-auth Browser HTTP is same-site on Azure. |

## Spec

| Project | Stage | Summary |
| --- | --- | --- |
| [Amble tools](bot-amble-tools/project.md) | spec | A run line in the `?ai gbot` reply runs in place, and the found nodes' text goes back to the Agent so that reply continues. |
| [Search Amble](search-amble/project.md) | spec | The Find and Move dialog has an AMBLE mode that lists Node Answers on an explicit execute from the focused Node, word search lists Nodes as the person types, and the outline keeps its Nodes and Children. |

## Chart

| Project | Stage | Summary |
| --- | --- | --- |
| [Bullet tip times](bullet-tip-times/project.md) | chart | Which non-obvious time facts a node-marker tooltip should show (update, workspace, server, last-sync) with de-dup, timezone, and availability rules; open questions unresolved. |
| [Download no-parse fix](download-no-parse-fix/project.md) | chart | Download stamp-align must not require Parse; SetUpdateTime is exempt from the unparsed-document gate. |
| [End-user wiki](end-user-wiki/project.md) | chart | A browsable wiki that describes the software for people who use it. |
| [Graph view](graph-view/project.md) | chart | Radial focus-centric tree view with Ref edges as annulus overlay; portals and optional satellite radials for off-subtree links. |
| [Linux server](linux-server/project.md) | chart | Compile the Server for one Linux, and specify that Linux setup (the machine and the setup the Server needs). The two halves stay separate. The main target is a fast-loading Azure server. A docker container is a second target and is not locked. The first research question, before any other ticket, is whether a Docker deploy is useful to these goals. Usefulness is not known. The docker container stays unlocked until that result is in. The destination is a spec to hand off and iterate on. A later pass in this project compiles the Server and does the Linux setup. |
| [Marketing wiki](marketing-wiki/project.md) | chart | A GitLab-level browsable wiki of uses; not a campaign. |
| [Node move and disk](node-move-disk/project.md) | chart | Moving a File Node or Directory Node in the Graph moves its linked file or directory on disk to match. A conflict causes amendment to disambiguate before the change lands. |
| [Planning skills](planning-skills/project.md) | chart | Give agents a planning-code path that keeps plan/ layout and Wayfinder; to-spec refined (front half of Spec only); to-tickets has three Sequence modes and consumes arch.md; arch Stage and arch.md before slice; implement consumes arch when present. to-feature-tickets retired (redirect stub → to-tickets module-build). |
| [RowView / FocusView layout vs behavior](rowview-layout-behavior/project.md) | chart | Separate layout from behavior inside RowView/FocusView; plan complete, waits on the split-view-by-concern refactor landing. |
| [Skills review](skills-review/project.md) | chart | Home for reviews of agent skills; first report is the git skill cluster code review. |
| [transport-layer](transport-layer/project.md) | chart | Cross-cutting transport layer — inbound, outbound, and round-trip patterns for moving information between outside sources and the Graph while Graph stays authority; Parse/Persist as the shared text-processing unit; module contract for connector Actors; `plan` until promoted to `doc/`. |

## Done

| Project | Stage | Summary |
| --- | --- | --- |
| [Core creation](core-creation/project.md) | done | Establish Core and Core API as the sole Server Graph writer, persistent-state coordinator, and Actor pool. |
| [fix-large-change-apply-budget](fix-large-change-apply-budget/project.md) | done | Nested parse-tail Replace apply stayed on append fast-path; optimized Op.apply / Graph.replace validation so LargeChangeApplyTests stay under 300ms without raising the guard. |
| [fix-settext-system-css-resilience](fix-settext-system-css-resilience/project.md) | done | Cold bootstrap seeds Unparsed File stubs; SetText resilience Parses then edits; DocumentPersistenceTests assert Unparsed File on cold load. |
| [Git protocol](git-protocol/project.md) | done | Give this repo one git procedure: ordinary commits on **dev**, merge to **ready** after **Agent-done**, squash to **master**; other instructions point at the skill and do not copy it. |
| [Glossary: Directory File](glossary-directory-file/project.md) | done | Directory File glossary + isMarker/related API renames toward Directory File language. |
| [llm-connector](llm-connector/project.md) | done | Run an Agent from a Zoom-rooted mixed-format extract and replace Focus Children through ordinary Core Changes. |
| [Load status phases](load-status-phases/project.md) | done | Make Load's three stages visible: Uploading (desktop push), Parsing (disk parse/reconcile), Loading (graph fetch); web skips Uploading. |
| [Login / context restore](login-context-restore/project.md) | done | Auth and cold-reload HITLs passed; owning Workspace and prior Zoom restore after iOS unload. |
| [Node-bullet tooltip](node-bullet-tooltip/project.md) | done | Bullet hover tip (native title) listing self-gated Node facts — Guid tail, residency, workspace path + local desktop path, Update Time (local tz), CSS classes. Shared `bulletTip` + Client `nodeBullet`/CSS rename + local-time formatter + `VM.workspaceRoots` local-path line; delivered, committed, and browser-verified on 2026-08-16. |
| [Relaxed concurrency](relaxed-concurrency/project.md) | done | Build-upon layer — verified Graph/Ops facts, shared rejections, frontier D–F; merge implementation and active standard are the Event-sourced ops overview. |
| [Search zoom select](search-zoom-select/project.md) | done | Restore prior Find zoom framing; on no-children parent fallback, select the search target. |
| [Selective client loading](selective-client-loading/project.md) | done | Give the Browser a Graph that starts with only the Workspace Nodes needed for ROOT and restored navigation, grow residency only through explicit Load, and keep the Server Graph fully Resident and authoritative. |
| [Skill streamlining](skill-streamline/project.md) | done | Leftover junk deleted, writing and design-it-twice pairs collapsed, Stage/Status enums pointed not pasted. |
| [Skills cleanup](skills-cleanup/project.md) | done | Skill home is .agents/skills/. Frontier is canonical Status and Stage lists. Shared ticket-publish core stays out of this Project. |
| [Work board cleanup](work-board-cleanup/project.md) | done | Retire the live WORK.md board; work lives in each plan/ project issues/. Accomplished. |

## Dead

| Project | Stage | Summary |
| --- | --- | --- |
| [ChildNode drop ref](childnode-drop-ref/project.md) | dead | Progressive removal of ChildNode.ref; Node.owner + Op.SetOwner sole ownership source. Dead — complicates without sufficient value; will not resume. |
| [Workspace git](workspace-git/project.md) | dead | WorkspaceGit is the Actor that owns this protocol. The Actor receives Git Remote, Git Push, and Git Pull. Git Remote views and edits the remote, and that Command is how DataDir/{label} gets its remote. Git Remote has an option, default exclude, for Directory File / Ambit note paths named `.amb`, the same hard skip class as `.git/`. Most remotes must not receive Ambit notes. Git Push pushes the current Node and its Owned descendants and fails when no remote is set. Git Pull pulls the current Node and its Owned descendants and fails when no remote is set. Pull overwrites the local files it is pulling (the current Node and its Owned descendants that are being updated). On reject, Pull discards persisted bytes on conflicting files and accepts upstream for every conflicting file. That overwrite is how Pull accepts upstream on the conflicting files. Non-conflicting local files stay. Then Pull invokes the warm read. The warm read is DocumentWarm. The warm read overlays and keeps File identity. Pull does not take the cold read. The cold read refuses a text, name, or kind mismatch. WorkspaceGit owns DataDir/{label}. Git Push and Git Pull are the push and pull that DataDir starts toward the remote Git Remote sets. WorkspacePush stays git-receive-pack and WorkspacePull stays git-upload-pack. The Desktop map holds no remote and runs no git. Desktop push into the workspace stays WebDAV. persistGraphOps writes the Graph projection in that directory, and PostgreSQL stays the authority. Parse reconciles one file with the Nodes under that File Node. After a server HEAD move that is not Git Pull, Lazy Load marks the File Node Unparsed and leaves it for a later planParseFile warm read of that one File Node. Push rejects conflicting files (a path both sides changed since the merge-base) and accepts non-overlapping edits. That accept is not a fast-forward. Persist and the local commit remain when the push is rejected. Pull and Persist do not run at the same time. Persist runs only when the Graph is current with the file. When the Graph is not current, Nodes are marked Unparsed the same way as now. |

## Stage unclear

| Project | Stage | Summary |
| --- | --- | --- |
| [Client never fails on server data](client-never-fails/project.md) | slicing | The Browser takes in every Event and answer that the Server sends, and never asks the user to reload because of server data. |
| [Fix children wipe](fix-children-wipe/project.md) | investigation — waiting on a logged occurrence | In the live store, Nodes lost their owned child lists in three kinds of Workspace (graph-only, git-backed, desktop-mapped). Only some Nodes were hit. The UI showed each one as a filled circle: Parsed with an empty child list. The investigation report ranks the candidate causes. The event-log queries confirm which cause fired. |
| [webdav-reloaded](webdav-reloaded/project.md) | map | Holds the WebDAV and desktop upload breakage left by removing desktop-side parse, upload node creation and reconcile in core-refinement. Nothing here is being fixed yet. |

## Ready to build

Each row is that Project's next ticket whose own Status line is `defined`.

Where `project.md` names that ticket, the row uses it. Where `project.md` does not name one, the row is the earliest coding or bug-fixing ticket in the issues list whose Status is `defined`.

Can start is yes when that ticket's Blocked-by line names nothing. Otherwise the cell states what that line records.

| Project | Next ticket | Can start? |
| --- | --- | --- |
| Actor as client | [11 — Move door and case tests](actor-as-client/issues/11-move-door-and-case-tests/11-move-door-and-case-tests-ticket.md) | [07 — Start the test command](actor-as-client/issues/07-dispatch-the-test-command/07-dispatch-the-test-command-ticket.md) |
| Browser residency | [04 — Retire selective hollow-click and resident-only Find assumptions](browser-residency/issues/04-retire-selective-hollow-click-find.md) | yes |
| Command-line actor | [01 — Run picks the command-line actor](command-line-actor/issues/01-run-picks-the-command-line-actor.md) | yes |
| Commit event id | [01 — Record the start event id on every Ambit-made commit](commit-event-id/issues/01-record-start-event-id-on-ambit-commits.md) | yes |
| core-refinement | [22 — Expand Core path control](core-refinement/issues/22-expand-core-path-control.md) | yes |
| Event-sourced ops | [16 — Fix pending+merged-events: undo-then-apply instead of DataOutdated reload](event-sourced-ops/issues/16-fix-pending-merged-events-undo-then-apply.md) | yes |
| File node Open | [02 — SVG served as image/svg+xml can run script](file-node-open/issues/02-svg-served-as-image-can-run-script.md) | yes |
| Fix children wipe | [10 — Fixed history window at startup](fix-children-wipe/issues/10-fixed-history-window-at-startup.md) | Needs re-slicing. Decision 10 replaced the fixed history window. |
| github-transport | [34 — Pace the daily save walk and AI extract pack write](github-transport/issues/34-pace-daily-save-and-ai-extract-pack.md) | yes |
| Linux server | [01 — Docker deploy usefulness](linux-server/issues/01-docker-deploy-usefulness.md) | yes |
| Node move and disk | [10 — Reject an unparsed persist request](node-move-disk/issues/10-reject-an-unparsed-persist-request/10-reject-an-unparsed-persist-request-ticket.md) | yes |
| Online search | [22 — Run sends = lines to Amble](online-search/issues/22-run-sends-equals-lines-to-amble.md) | yes |
| Parse thread | [17 — Saving a member file marks its Directory Unparsed](parse-thread/issues/17-saving-a-member-file-marks-its-directory-unparsed.md) | yes |
| Single event source | [23 — Endpoint switch](single-event-source/issues/23-endpoint-switch-events.md) | The ticket records no Blocked-by line. |
