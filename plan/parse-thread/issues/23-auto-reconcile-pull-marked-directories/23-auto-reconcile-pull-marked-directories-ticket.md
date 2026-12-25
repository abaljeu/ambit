# 23 — Auto-reconcile pull-marked Directories on a paced background queue
**Status**: defined
One job: After a git pull on Workspace Load or on Save, the Server Directory-reconciles each containing Directory Node that remains Unparsed, on a paced background queue, so that Directory Node's member File Nodes and Directory Nodes match disk, each File stays Unparsed until a user Loads it, and a user Load runs before the next background Directory.

A git pull marks each received File Unparsed and marks the containing Directory Node Unparsed when a File is added, removed, or renamed. Workspace Load then Loads that Workspace Node, and Directory reconcile walks one level. A nested containing Directory Node stays Unparsed, and its members stay unmatched, until a user Loads that Directory Node. [08 — Re-enable recursive update: enqueue on MarkUnparsed](plan/parse-thread/issues/08-re-enable-recursive-update-enqueue-on-markunparsed.md) proposed flipping `requeueOnUnparsed` back to true. That flag no longer enqueues a pull-marked Directory Node, because `Notice.NodeUnparsed` writes Unparsed and leaves the Parse stack untouched. Story path 18 **Pull handoff stays the pull sentence** in [Parse thread spec](plan/parse-thread/spec.md) is the pull mark this ticket drains.

Type: coding
Blockers: [22 — Pace File Parse posts in ownership-complete chunks](https://github.com/abaljeu/ambit/pull/750) is Status `try`. This ticket builds after that pull request lands, so a large Directory reconcile posts through the paced ownership-complete chunks in `postParseOps`.

## Decisions

Alan signed each item on 2026-12-25.

- [x] **Per-pull Directory cap** — Uncapped. After `reconcileFromChanges`, the enqueue pushes every distinct `containingDirectoryIds` id that remains Unparsed. The enqueue uses no `backgroundDirectoryCap`.
- [x] **Background slice pause** — Keep `ServerRunRegistry.sliceMilliseconds`, which is 100. Background drain and user Load drain both use `ServerRunRegistry.afterSlice`. That pause is the one 25 — Pace server functions set for the Azure Free plan short window of under 60% CPU. The build keeps that one timing constant. Field testing may later show a need for a second timing constant.
- [x] **08 — Re-enable recursive update: enqueue on MarkUnparsed** — That ticket is the same job. When this ticket builds, mark 08 — Re-enable recursive update: enqueue on MarkUnparsed Status `superseded`.

## Inputs

### Working

[x] **Parse stack today** — `ParseStack.create` in `src/Server/ParseStack.fs` returns one LIFO `push` and one blocking `consumer`. `push` conses a `NodeId` and pulses the gate. `consumer` waits while the list is empty, then returns the head. There is no second queue.
[x] **Parse stack boot** — `ParseThread.bootCore` in `src/Server/ParseThread.fs` calls `ParseStack.create`, passes that `push` into `CoreRuntime.createPublishing`, and starts the consumer with `ServerRunRegistry.afterSlice`.
[x] **User Load push** — `dispatchLoad` in `src/Server/Core/CoreMailboxLoad.fs` calls `context.parsePush subject`. `parsePush` is `CoreMailboxFilesAxis.markUnparsedThenPush` in `src/Server/Core/CoreMailboxFilesAxis.fs`, which posts `Notice.NodeUnparsed` and then calls `rawPush`.
[x] **Unparsed notice** — `Notice.NodeUnparsed` writes Unparsed only. The comment on `CoreMailboxFilesAxis` states that this write does not enqueue.
[x] **Requeue flag** — `ParseThread.requeueOnUnparsed` is `false`. `enqueueIfRequeue` pushes `planned.push` only when that flag is true. ``requeueOnUnparsed stays false`` in `tests/Server.Tests/ParseThreadLoadTests.fs` asserts the flag.
[x] **Directory push list** — `DirectoryReconcile.planDirectoryReconcile` in `src/Shared/dotnet/DirectoryReconcile.fs` returns `push = []`. Directory reconcile adds a missing member File Node and a missing child Directory Node, both Unparsed, deletes a member node that has no file, and leaves an existing member's parse state unchanged. `discoverImmediateMembers` is the one-level walk.
[x] **Parse one node** — `ParseThread.parseOne` skips a node whose `documentState.parseState` is `Parsed`. A File Node runs `parseFile`. A Directory Node or Workspace Node runs `parseDirectory`, which posts `planned.ops` through `postOps`.
[x] **Parse loop pace** — `ParseThread.loop` runs `parseOne`, then `pace ()`, then the next consumer id. ``parse loop paces between two ids`` in `tests/Server.Tests/ParseThreadLoadTests.fs` records that order.
[x] **Slice pause** — `ServerRunRegistry.sliceMilliseconds` in `src/Server/ServerRunRegistry.fs` is the named pause. `afterSlice` sleeps that many milliseconds.
[x] **Pull mark door** — `GithubTransportActor.markChanged` in `src/Server/GithubTransportActor.fs` calls `LazyLoadReconciliationServer.reconcileFromChanges`. Workspace Load reaches that door from `finishLoadOn` after `pullTracked`. Save reaches that door from `lockMergeAndMark` inside `saveFetched`. After a successful mark, `finishLoadOn` and `pushAfterMark` each call `startParse`, which calls `ActorChanges.loadNode` on the Workspace Node.
[x] **Containing Directory ids** — `LazyLoadReconciliation.containingDirectoryIds` in `src/Shared/dotnet/LazyLoadReconciliation.fs` returns the distinct nearest existing Directory Node or Workspace Node for each added, removed, or renamed File. A modified File adds none. `LazyLoadReconciliationReport.planReceivedFiles` stores that list on `Report.containingDirIds`.
[x] **Pull Unparsed post** — `LazyLoadReconciliationServer.reconcileFromChanges` plans with `planReceivedFiles`, posts the Change, then `postAfterChange` posts `Notice.NodeUnparsed` for each child container in `containingDirIds` that this reconcile does not finish as a loaded directory. `reconcileFromChanges` returns `Ok report.failures`. The caller does not receive `containingDirIds`.
[x] **ActorChanges door** — `ActorChanges` in `src/Shared/History.fs` holds `postChanges`, `graphAtEvent`, `loadNode`, `postNotice`, `eventsSince`, and `postGraphOnly`. `CoreDoor.actorChanges` in `src/Server/Core/CoreDoor.fs` builds that record. The record has no Parse-stack push.
[x] **Parse stop handles** — `ServerRunRegistry.registerParseUnblock` and `registerParseJoin` hold the parse thread stop and join. `ParseStack.create` and `ParseThread.startInner` register those handles.
[x] **Pull mark tests** — ``git Load pull marks a received file and its directory Unparsed`` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` checks the Load pull mark. ``git Save pull marks the containing Directory Unparsed for an added file`` and ``git Save pull marks the containing Directory Unparsed for a removed file`` check the Save pull mark. Those tests stop at the Unparsed mark.
[x] **Parse stack LIFO test** — ``ParseStack push then consumer is LIFO`` in `tests/Server.Tests/ParseThreadLoadTests.fs` checks the foreground stack.
[x] **Azure budget** — [25 — Pace server functions](plan/github-transport/issues/25-pace-server-functions.md) records the Azure Free plan budget: under 60% CPU over a short window, and under 5% CPU as a daily average. `sliceMilliseconds` is the pause that ticket set for that short window. [27 — Field test the Load trial sequence](plan/github-transport/issues/27-field-test-the-load-trial-sequence.md) checks that budget on the deployed app. 08 — Re-enable recursive update: enqueue on MarkUnparsed waits on that same budget and on 27 — Field test the Load trial sequence.
[x] **22 — Pace File Parse posts in ownership-complete chunks** — On that pull request, `ParseThread.postParseOps` chunks with `GraphOnlyChangeChunks.splitOwnershipComplete`, posts each chunk, and paces between accepted chunks. Directory reconcile ops travel through that same `postParseOps`. Staging at `9c7c0d48` still posts one Change from `postParseOps`.

### Reference

[ ] [Ticket sequence](plan/context/ticket-sequence.md)
[ ] Parse thread spec story path 18 **Pull handoff stays the pull sentence**
[ ] [Parse thread architecture](plan/parse-thread/arch.md) story path 18 **Containing Directory** and §2 Module map **Directory reconcile**
[ ] [12 — Git pull marks each received file Unparsed](plan/parse-thread/issues/12-git-pull-marks-each-received-file-unparsed.md)
[ ] [13 — Git pull marks containing Directories Unparsed](plan/parse-thread/issues/13-git-pull-marks-containing-directories-unparsed.md)
[ ] [18 — A Save's pull marks received files Unparsed](plan/parse-thread/issues/18-a-saves-pull-marks-received-files-unparsed/18-a-saves-pull-marks-received-files-unparsed-ticket.md)
[ ] [Size limit](plan/context/size-limit.md)
[ ] `GLOSSARY.md` terms Load, Parse, Directory reconcile, Directory Node, File Node, Workspace Node, Unparsed, Parsed

## Do not load

[ ] Flip `requeueOnUnparsed` to true.
[ ] Parse a received File on the background queue. A File stays Unparsed until a user Loads it.
[ ] Walk more than one level in Directory reconcile, or give `planDirectoryReconcile` a non-empty `push` list.
[ ] Change `DocumentParseLimits`, `GraphOnlyChangeChunks.maxOps`, or the ownership-complete chunker that 22 — Pace File Parse posts in ownership-complete chunks builds.
[ ] Add `backgroundDirectoryCap`.
[ ] Add `backgroundSliceMilliseconds`.
[ ] Edit 08 — Re-enable recursive update: enqueue on MarkUnparsed in this ticket's pull request. That Status change waits until this ticket builds.
[ ] [plan/parse-thread/project.md](plan/parse-thread/project.md) and [plan/index.md](plan/index.md) in this ticket's pull request. Those files stay with 22 — Pace File Parse posts in ownership-complete chunks.

## Process

1. [ ] If an input is missing or does not match this ticket, stop and name that input. Apply this step only to the lines that Checked Inputs in Cursor scope names.
2. [ ] If a Decisions item is unsigned, stop and name that item.
3. [ ] Expand `ParseStack.create` in `src/Server/ParseStack.fs` so user Load still pushes onto the foreground LIFO stack, a background `push` adds a Directory Node id onto a separate background queue, a background id already on that queue is skipped, and the consumer drains the foreground stack first and drains the background queue only when the foreground stack is empty. Stop still returns `None` after both queues are empty.
4. [ ] Change `ParseThread.bootCore` in `src/Server/ParseThread.fs` to start that consumer, keep user Load on the foreground push, and register the background push on `ServerRunRegistry`. After each background Directory drain, keep `ServerRunRegistry.afterSlice`. User Load drain keeps `ServerRunRegistry.afterSlice`.
5. [ ] After `reconcileFromChanges` posts a successful Change, read the Graph, keep each `containingDirectoryIds` id whose parse state is still Unparsed, and push every remaining id onto the background queue. The enqueue has no `backgroundDirectoryCap`. Workspace Load and Save's pull both reach this enqueue through `GithubTransportActor.markChanged`. Directory reconcile stays one-level and directory-only. Received File Nodes stay off the background queue.
6. [ ] Keep `requeueOnUnparsed` false. Keep `planDirectoryReconcile` `push = []`.
7. [ ] Mark 08 — Re-enable recursive update: enqueue on MarkUnparsed Status `superseded`.
8. [ ] Add the four tests named in Outputs. Write `23-build.md`.

## Outputs

[ ] `src/Server/ParseStack.fs` — foreground LIFO stack, background queue, deduplicated background push, consumer that drains foreground first.
[ ] `src/Server/ParseThread.fs` — boot wires both pushes and the consumer. Background drain uses `ServerRunRegistry.afterSlice`.
[ ] `src/Server/ServerRunRegistry.fs` — background push handle. `sliceMilliseconds` stays the pause.
[ ] `src/Server/LazyLoadReconciliationServer.fs` — after a successful `reconcileFromChanges`, push every remaining Unparsed containing Directory Node id onto the background queue.
[ ] 08 — Re-enable recursive update: enqueue on MarkUnparsed — Status `superseded` when this ticket builds.
[ ] `tests/Server.Tests/ParseThreadLoadTests.fs` — the Parse stack tests named below.
[ ] `tests/Server.Tests/GithubTransportLoadPullTests.fs` — the pull tests named below.
[ ] ``background Parse queue drains after the foreground Load stack`` — push one background Directory Node id, then push one user Load id; the consumer returns the user Load id first, then the background id.
[ ] ``background Parse queue skips an id already queued`` — push the same Directory Node id twice onto the background queue; the consumer returns that id once.
[ ] ``git Load pull Directory-reconciles a nested containing Directory on the background queue`` — after git Load pull of an added nested File, that containing Directory Node is Parsed, the new File Node is present and Unparsed, and the File text is unread.
[ ] ``git Save pull Directory-reconciles a nested containing Directory on the background queue`` — after Save's pull of an added nested File, that containing Directory Node is Parsed, the new File Node is present and Unparsed, and the File text is unread.
[ ] `23-build.md` with the targeted test counts.

## Stop when

[ ] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. Then ask.

## Check

[ ] Run `scripts/agent-test.sh` with no arguments.
[ ] Run `scripts/agent-test.sh --filter` for each test the ticket names:
  - `server`: ``background Parse queue drains after the foreground Load stack``
  - `server`: ``background Parse queue skips an id already queued``
  - `server`: ``git Load pull Directory-reconciles a nested containing Directory on the background queue``
  - `server`: ``git Save pull Directory-reconciles a nested containing Directory on the background queue``
  - `server`: ``requeueOnUnparsed stays false``
  - `server`: ``ParseStack push then consumer is LIFO``
  - `server`: ``git Load pull marks a received file and its directory Unparsed``
  - `server`: ``git Save pull marks the containing Directory Unparsed for an added file``
[ ] All executed tests pass.
[ ] Rewrite `23-build.md` with the present line. The line is `STOP: <fact>.` or `Check: pass` or `Check: fail: <why>`. A fail stops the run.
[ ] A reader who reads only the One job line can say what the ticket builds.
