# Parse and persist

Category: Capability
See Also:
- [Core](core.md)
- [Mailbox](mailbox.md)
- [Actors](actors.md)
- [Persistence model](persistence-model.md)
- [Workspace graph](graph.md)
Parse and persist move text between disk and the graph.
## Job

[x] Server: one long-lived Parse stack and one parse thread. [Parse stack](../../src/Server/ParseStack.fs), [Parse thread](../../src/Server/ParseThread.fs).
[x] Nobody starts an Actor after pull.
[x] Persist thread: a thread. It takes node ids from the persist stack and writes a node that is Unpersisted. The write body is [Document persist change](../../src/Server/DocumentPersistChange.fs). Setup lives in [Core](../../src/Server/Core). The push onto that stack is [Mailbox](mailbox.md).
[o] Parse thread: adds `Notice` `NodeParsed` through the mailbox private function when that File parse finishes. It does not edit the graph axes. The queue puller hands `Notice` to the Notice handler. [Mailbox](mailbox.md)
[ ] Parse thread: adds `Notice.NodeParsed` through the notice function when that File parse finishes. The queue puller hands `Notice` to the Notice handler. [Mailbox](mailbox.md). [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 15 Notice has its own door.
[x] `NodeParsed` sets a File Node Parsed only when `pullingFile` is clear. When `pullingFile` is set, that File Node stays Unparsed.
[x] Persist thread: adds `Notice.NodePersisted` of `nodeId` through the mailbox private function when that work finishes. It does not edit the graph.
[x] A failed document write posts one `Notice.PersistFailed` per submitted node through the notice function. The edit stays in the graph. The order reply is success. The handler does not change the persist state. A poll of that Notice sets the browser command error.
[x] An Edit document write returns before the persist thread finishes. A successful write posts one `Notice.NodePersisted`. The ack has no file time. [Mailbox](mailbox.md)
[ ] Persist thread: adds `Notice.NodePersisted` of `nodeId: NodeId * version: EventId` through the notice function when that work finishes. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 5 SnapshotDone.
## Parse

[x] The parse thread takes a File Node from the stack. [Document persist write](../../src/Server/DocumentPersistWrite.fs) `planParseFile` turns that file's disk text into graph ops.
[x] [Document parse limits](../../src/Shared/DocumentParseLimits.fs) `refuseText` refuses text over 50,000 UTF-16 code units or 100,000 UTF-16 bytes before planning ops. `DocumentPersistWrite.preparedParseText` and [Import document](../../src/Shared/dotnet/ImportDocument.fs) `planParseFile` call `refuseText`.
[x] Import document `planParseFile` marks an Unparsed File Node Current.
[x] A plan Error in `parseFile` or `parseDirectory` posts `Notice.ParseFailed` with that error text. The File Node, Directory Node, or Workspace Node stays Unparsed.
[x] `latestNoticeMessage` in [Sync logic](../../src/Shared/SyncLogic.fs) keeps the latest Notice message a reader accepts. `persistFailedMessage` passes `Notice.PersistFailed`. `parseFailedMessage` passes `Notice.ParseFailed`.
[x] `pollDone` in [Client update](../../src/Client/Update.fs) sets `lastCmdResult` from `persistFailedMessage`, then from `parseFailedMessage`. A poll that holds both notices shows the parse message. `loadDone` sets the Load result from `parseFailedMessage` after the Load payload applies.
[o] File parse posts ops through [Parse thread](../../src/Server/ParseThread.fs) `postParseOps`. That post is the existing graph-only Change door.
[x] `postParseOps` splits File Parse and Directory reconcile ops with [Graph only change chunks](../../src/Shared/GraphOnlyChangeChunks.fs) `splitOwnershipComplete`. The chunk bound is `GraphOnlyChangeChunks.maxOps`.
[x] [Lazy load reconciliation server](../../src/Server/LazyLoadReconciliationServer.fs) `postReconcileReport` splits reconciliation ops with `GraphOnlyChangeChunks.splitOwnershipComplete`.
[x] After each accepted chunk that still has a later chunk, `postParseOps` paces with a stop-cancellable async wait using [Server run registry](../../src/Server/ServerRunRegistry.fs) `sliceMilliseconds`.
[x] Between chunks, `postParseOps` checks the per-thread parse stop signal in `ParseThread`.
[x] `SetUpdateTime` sits on the final chunk. `Notice.NodeParsed` posts after that final chunk accepts.
[x] A chunk Error posts `Notice.ParseFailed`. Committed chunks stay. The File Node, Directory Node, or Workspace Node stays Unparsed.
[x] A parse stop between chunks keeps committed chunks. The File Node, Directory Node, or Workspace Node stays Unparsed. `Notice.NodeParsed` stays off.
[x] A warm retry after a chunk Error or a parse stop converges. The Graph keeps one copy of each child and attaches every created Node.
[ ] `ParseThread.postParseOps` posts ops as a placed `Order.Change` of origin `Parse` through `Mailbox.PlaceOrder`. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 18 ChangeOrigin.
[o] Mailbox Load of a Workspace Node, a Directory Node, or a File Node pushes that node onto the Parse stack. A node inside a File Node uses that File Node. The door is [Core mailbox load](../../src/Server/Core/CoreMailboxLoad.fs) `dispatchLoad`.
[ ] `Order.Load` of a Workspace Node, a Directory Node, or a File Node is logged, then that node is pushed onto the Parse stack. A node inside a File Node uses that File Node. Effects follow as `Notice.NodeParsing`, Changes to that node and descendants, then `Notice.NodeParsed`. [Message shape](../../plan/core-refinement/cqrs-messages.md) decision 2 Load is logged.
[x] Desktop-mapped Load stores the mapped bytes, then posts mailbox Load for that Workspace Node, Directory Node, or File Node. That Load pushes the subject onto the Parse stack.
[x] The client hop for desktop-mapped Load is retired. That Load does not read a desktop file for parse, and it does not post directory reconcile from the Browser.
[x] The git Load after-step is retired. After git Load returns, the Browser does not run a second reconcile or parse. Git Load pushes that Workspace Node onto the Parse stack.
[x] Load on Directory goes through that Directory's members on disk. 
[x] A new directory on disk gets marked: it is added and starts Unparsed. 
[x] A deleted directory gets marked: it is removed. 
[x] A directory that already exists and is still present is untouched; this operation does nothing to it. 
[x] Load on Directory does not mark a file Unparsed unless it is a new file. 
[x] A new file on disk gets marked Unparsed. 
[x] An existing file that is still present is left alone. 
[x] A deleted file is removed. 
[x] If Git shows a file is modified, that file is marked Unparsed. 
[x] If Git shows a file is moved, deleted, or added, the containing directory is marked Unparsed. 
[x] A modified file does not mark its directory.
[x] git Load is one merge of the tracked remote branch of the whole Workspace work tree, completed by committing that merge as part of the pull.
[x] A file only the Server changed stays the Server file.
[x] A file only the remote changed becomes the remote file.
[x] Both sides edited, or both added the path: the file contents are the remote file, with no conflict markers.
[x] Edit-versus-delete is remote-wins. A Server edit and a remote delete remove the file. A Server delete and a remote edit leave the remote file. No conflict markers.
[x] The merge commit includes the remote tip, so a later git Save can still fast-forward.
[x] git Load commits the work tree before the pull.
[x] git push is fast-forward-only.
[x] A network failure, a credential failure, or a missing remote fails git Load and git Save.
[x] File-shaped Parse stays on the Server. The Browser has no `planParseFile` door. The App has no `planParseFile` door.
[o] [Route registration](../../src/Server/RouteRegistration.fs) calls [Parse thread](../../src/Server/ParseThread.fs) `bootCore`. That function builds the stack and starts the consumer. Route registration does not hold the push function.
[ ] Parse setup (stack, push, and consumer) lives only in [Core](../../src/Server/Core). Route registration does not construct Parse, does not start Parse, and does not hold Parse handles.
[ ] Every handoff uses the Parse stack.
[x] Unparsed starts the parse thread after the Workspace `NodeLockPool.withLock` releases.
[x] Existing member: Directory reconcile does not mark an existing File Node or an existing child Directory Node Unparsed. A disk-newer member is an existing member.
[o] New member: a missing file gets a File Node. A missing child directory gets a Directory Node. Both start Unparsed. A member node that has no file is deleted. When the Directory Node or Workspace Node is Unparsed, the ops start with SetDocumentState from Unparsed to Current.
[ ] New member: a missing file gets a File Node. A missing child directory gets a Directory Node. Both start Unparsed. A member node that has no file is deleted. When the Directory Node or Workspace Node is Unparsed, directory parse posts `Notice.NodeParsing` and `Notice.NodeParsed`. [Message shape](../../plan/core-refinement/cqrs-messages.md) §2 Notice.
[ ] Directory reconcile walks every node tied to that Directory File, including nodes below the immediate children. It creates missing File Nodes. When Directory reconcile is done, that Directory Node is Parsed only. Structure-match on a Directory Node, including a Directory Node that is not a Workspace Node, spots disk members the Graph lacks, with no extra info. Parse thread owns Directory reconcile. Axis rules: Directory Parse done and Client Load on Directory.
## Persist

[x] Persist: turns graph information into files.
[x] The pre Graph owned a File Node or Directory Node under TRASH, and the post `ownerParentByChild` omits that Node: Persist deletes that disk file (regardless of case) or directory tree before executing path moves, and skips post-move document writes for that Node and its descendants.
[x] The incoming File Node or Directory Node takes that disk path.
[x] `validatePathMoves` accepts the disk path of that omitted TRASH File Node or Directory Node as the destination of the incoming Node.
[ ] Core: owns read file, write file, read directory, and write directory. Callers pass a node, or a relative path derived from a node. Core holds the absolute `DataDir` residency.
[ ] No caller outside Core builds or holds a `DataDir` absolute path.
## Lock

[Core locking model](../../plan/core-refinement/arch.md) §6 is this protocol.
[x] `WorkspaceGit.withWorkTreeGate` ([Workspace git](../../src/Server/WorkspaceGit.fs)) and the `GitRun` private gate in `gitExec` ([Git run](../../src/Shared/dotnet/GitRun.fs)) are removed by [31 — Migrate onto the workspace lock](../../plan/core-refinement/issues/31-migrate-onto-the-workspace-lock.md).
[x] Persist, parse-thread file use, git Load, and git Save use `NodeLockPool.withLock`, including the git Save commit.
[x] A coalesced path move holds `NodeLockPool.withLock` on the moved node. `File.Move` or `Directory.Move` runs inside that action.
[x] `withWorkTreeGate` and the former `GitRun` private work-tree gate are gone from Persist and git paths. `NodeLockPool.withLock` is the graph and file lock protocol on those paths.
[x] `GitRun.withRepository` holds a reentrant per-repository lock keyed by canonical repository root across `GitRun.gitExec`, `GitRun.gitCapture`, and multi-step repository git sequences so concurrent git operations wait instead of colliding on `.git/index.lock`. Callers that take both locks acquire `NodeLockPool.withLock` before `GitRun.withRepository`.
[x] There is one graph. The pool stores no graph. Conflict checks read the live graph passed with the request.
[x] An absent node conflicts with nothing.
[ ] A request waits on the same node, a taken ancestor, or a taken descendant.
[ ] Locks are held only long enough to transfer data. A holder calls `withLock` once, runs a finite algorithm, and then releases.
[x] A holder that already holds a pool lock and requests another gets `Error HolderHoldsLock` immediately instead of waiting. The same thread is `Environment.CurrentManagedThreadId`. That reject is how the pool enforces that nobody takes two locks. It prevents a holder waiting on itself.
[ ] A Directory or Workspace `withLock` waits while a conflicting request is in flight. A new conflicting `withLock` waits until that release.
[x] Fetch runs to completion first. Fetch holds `GitRun.withRepository` and holds no `NodeLockPool.withLock`.
[x] The Workspace `withLock` covers the pull. The pull merges the fetched commits and marks the arrived nodes Unparsed. The lock then releases.
[x] `Notice.NodeReceived` fires once per node, when the server first holds that node's bytes. A WebDAV PUT posts it while the File node is still PullingFile. A later PUT posts `Notice.NodeUnparsed` and posts no `Notice.NodeReceived`. Git pull posts `Notice.NodeReceived` only for a file the server never held. A file already received is marked Unparsed and gets no `Notice.NodeReceived`.
[x] git Save calls `withLock` on the Workspace node for the commit.
[x] git Save's pull marks each received file Unparsed. An added or removed file marks its containing Directory Node Unparsed. A renamed file marks the Directory Node it leaves and the Directory Node it enters Unparsed. A modified file leaves its containing Directory Node Current. An absent containing Directory Node uses the nearest ancestor Directory Node that exists. A file at the top of the workspace uses the Workspace Node. Those marks are Notice through core.
[x] A parse read is `withLock` on its node. Directory reconcile calls `withLock` on that Directory node.
[ ] After release, persist of a member waits until that node is Parsed.
[ ] A member can be Unpersisted when the Workspace `withLock` is requested. The pull still marks it Unparsed. A later persist can write the graph over the file that just arrived.
[ ] A write that finds the file still being written waits until the file is released, then proceeds.
## Explanation

An Actor is a different worker.
