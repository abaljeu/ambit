# 25 — Pace server functions scope

## Signatures

[ ] `type ParseThreadDeps = { dataDir: string; consumer: unit -> NodeId option; push: NodeId -> unit; getGraph: unit -> Async<Result<Graph, string>>; postOps: NodeId -> Op list -> Async<Result<unit, string>>; markUnparsed: NodeId -> unit; finishParse: NodeId -> unit }` in `src/Server/ParseThread.fs`.

[ ] `ParseThread.start (deps: ParseThreadDeps)` in `src/Server/ParseThread.fs`.

[ ] Private `InnerDeps` in `ParseThread` mirrors `ParseThreadDeps` without `markUnparsed`.

[ ] Private `parseOne (deps: InnerDeps) (nodeId: NodeId) : Async<unit>` and private `loop (deps: InnerDeps)` in `src/Server/ParseThread.fs`.

[ ] `type internal PersistThreadDeps = { currentState: unit -> GraphAtEvent; take: unit -> PersistRequest option; persistNode: Graph -> NodeId -> Result<DateTime, string>; postNotice: Notice -> unit }` in `src/Server/Core/PersistThread.fs`.

[ ] `PersistThread.start (deps: PersistThreadDeps) : unit -> unit` in `src/Server/Core/PersistThread.fs`.

[ ] Private `runRequest (deps: PersistThreadDeps) (request: PersistRequest)` and private `loop (deps: PersistThreadDeps)` in `src/Server/Core/PersistThread.fs`.

[ ] `and ActorChanges = { postChanges: Ev list -> Async<Result<unit, string>>; graphAtEvent: unit -> Async<Result<GraphAtEvent, string>>; loadNode: NodeId -> Async<Result<EventId, string>>; postNotice: Notice -> unit; eventsSince: EventId -> Async<Ev list>; postGraphOnly: Ev -> Async<Result<unit, string>> }` in `src/Shared/History.fs`.

[ ] `LazyLoadReconciliationServer.reconcileFromChanges (changes: ActorChanges) (dataDir: string) (workspaceLabel: string) (changedPaths: LazyLoadReconciliation.ChangedPath list)` in `src/Server/LazyLoadReconciliationServer.fs`.

[ ] `LazyLoadReconciliationServer.reconcileReceivedFiles (workspace: WorkspaceReconcile) (changedPaths: LazyLoadReconciliation.ChangedPath list)` in `src/Server/LazyLoadReconciliationServer.fs`.

[ ] `GraphOnlyChangePost.postChunks (post: Ev -> Async<Result<CoreChangesAccepted, string>>) (commandName: string) (chunks: Op list list) : Async<Result<unit, string>>` in `src/Server/GraphOnlyChangePost.fs`.

[ ] `GraphOnlyChangeChunks.split (ops: Op list) : Op list list` with `maxOps = 80` in `src/Shared/GraphOnlyChangeChunks.fs`.

[ ] `GithubTransportActor.lockMergeAndMark git locked target tracked` with types `GithubTransportGit`, `LockedWorkspace`, and `WorkspaceTarget` in `src/Server/GithubTransportActor.fs`.

## Match sites

[ ] `ParseThread.bootCore` in `src/Server/ParseThread.fs` calls `startInner` with `consumer`, `push`, `getGraph`, and `postOps` from `ParseStack.create` and `CoreRuntime`.

[ ] `ParseThread.start` in `src/Server/ParseThread.fs` maps `ParseThreadDeps` into `startInner` and starts `loop` on a background thread.

[ ] `ParseThread.loop` in `src/Server/ParseThread.fs` calls `deps.consumer`, then `parseOne deps fileId |> Async.RunSynchronously`, then recurs with no step between items.

[ ] `ParseThread.parseDirectory` in `src/Server/ParseThread.fs` calls `DirectoryReconcile.planDirectoryReconcile` and `afterPost` with `planned.push`.

[ ] `ParseThread.enqueueIfRequeue` in `src/Server/ParseThread.fs` gates `List.iter push` on private `requeueOnUnparsed`.

[ ] `PersistThread.start` in `src/Server/Core/PersistThread.fs` starts `loop` on a background thread named `gambol-persist`.

[ ] `PersistThread.loop` in `src/Server/Core/PersistThread.fs` calls `deps.take`, then `runRequest deps request`, then `ServerRunRegistry.notePersistFinished`, then recurs.

[ ] `DbAgent` in `src/Server/Core/DbAgent.fs` calls `PersistThread.start` with `take = fun () -> PersistRequestStack.takeUntilStop stack`.

[ ] `FileAgent` in `src/Server/Core/FileAgent.fs` calls `PersistThread.start` with the same `PersistRequestStack.takeUntilStop` pattern.

[ ] `GithubTransportActor.lockMergeAndMark` in `src/Server/GithubTransportActor.fs` runs `mergeLocked` under `NodeLockPool.withLockAsync`, then `markChanged`.

[ ] `GithubTransportActor.markChanged` in `src/Server/GithubTransportActor.fs` calls `LazyLoadReconciliationServer.reconcileFromChanges` with `target.changes`, `target.dataDir`, `label`, and `changedPaths`.

[ ] `GithubTransportActor.finishLoadPull` in `src/Server/GithubTransportActor.fs` calls `finishLoadOn`, which awaits `markChanged` then `startParse`.

[ ] `LazyLoadReconciliationServer.reconcileWith` in `src/Server/LazyLoadReconciliationServer.fs` awaits `reconcileListed LazyLoadReconciliationReport.planReceivedFiles`.

[ ] `LazyLoadReconciliationServer.postReconcileReport` in `src/Server/LazyLoadReconciliationServer.fs` calls `postBeforeChange`, then `GraphOnlyChangePost.postChunks (postChunk listed.postGraphOnly) "Parse" (GraphOnlyChangeChunks.split ops)`, then `postAfterChange`.

[ ] `LazyLoadReconciliationServer.postChunk` in `src/Server/LazyLoadReconciliationServer.fs` adapts `postGraphOnly` to the `postChunks` callback.

[ ] `GraphOnlyChangePost.postChunks` in `src/Server/GraphOnlyChangePost.fs` posts one chunk, then recurses on the tail in the same async workflow.

[ ] Tests call `ParseThread.start` in `tests/Server.Tests/ParseThreadLoadTests.fs`, `LoadSaveCommandFixtures.fs`, `MailboxExpandTests.fs`, `NodeEventExpandTests.fs`, and `WorkspaceGitTests.fs`.

[ ] Tests call `PersistThread.start` in `tests/Server.Tests/PersistThreadTests.fs`.

[ ] Tests call `GithubTransportActor.lockMergeAndMark` in `tests/Server.Tests/GithubTransportLoadPullTests.fs`.

[ ] Tests call `LazyLoadReconciliationServer.reconcileReceivedFiles` in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` and `NodeEventExpandTests.fs`.

[ ] Tests call `GraphOnlyChangePost.postChunks` in `tests/Server.Tests/GraphOnlyChangePostTests.fs` and `CoreRuntimeTests.fs`.

## Existing tests

[ ] ``persist thread writes from the live graph`` in `tests/Server.Tests/PersistThreadTests.fs` checks disk text after one persist job.

[ ] ``repeated pushes write once`` in `tests/Server.Tests/PersistThreadTests.fs` checks deduplication across four stack takes.

[ ] ``persist thread posts NodePersisted on success only`` in `tests/Server.Tests/PersistThreadTests.fs` checks notice pairs for success and failure.

[ ] ``persist thread posts the version it read`` in `tests/Server.Tests/PersistThreadTests.fs` checks `EventId` on `NodePersisted`.

[ ] ``NodePersisted carries the written file time`` in `tests/Server.Tests/PersistThreadTests.fs` checks update time on notice and graph.

[ ] ``NodeParsed leaves the written node Persisted`` in `tests/Server.Tests/PersistThreadTests.fs` checks persist after a `NodeParsed` notice.

[ ] ``postChunks mints Ev with EventId.zero and commandName`` in `tests/Server.Tests/GraphOnlyChangePostTests.fs` checks two sequential chunk posts with authority `Parse`.

[ ] ``fetch completes before the workspace lock then the pull merges and marks`` in `tests/Server.Tests/GithubTransportLoadPullTests.fs` exercises `lockMergeAndMark` ordering with a stub `postNotice`.

[ ] ``git pull marks received files at any depth and does not discover`` in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` exercises `reconcileReceivedFiles` Unparsed marks and one-level disk discovery.

[ ] ``git pull add marks the containing directory Unparsed`` in `tests/Server.Tests/LazyLoadReconciliationServerTests.fs` exercises added-path reconcile.

[ ] ``ParseThread loop runs planParseFile for stacked File`` and additional ``ParseThread`` facts in `tests/Server.Tests/ParseThreadLoadTests.fs` exercise parse stack behavior with `ParseThread.start`.

[ ] ``Graph-only post does not repeat entry admission`` in `tests/Server.Tests/CoreRuntimeTests.fs` calls `GraphOnlyChangePost.postChunks` through `CoreDoor.postGraphOnly`.

[ ] No test file under `tests` names `reconcileFromChanges`, `requeueOnUnparsed`, or parse or persist pacing.

## Copy-from

[ ] No server module already injects a production pace or sleep between workspace walk slices.

[ ] `ParseThreadDeps` and `PersistThreadDeps` already inject behavior through function fields (`consumer`, `take`, `postOps`, `persistNode`, `postNotice`).

[ ] `LazyLoadReconciliationServer` private `ReconcileCaps` already injects `postNotice` and `postGraphOnly` callbacks for reconcile.

[ ] `GraphOnlyChangePost.postChunks` already injects the `post` callback per chunk.

[ ] Tests avoid real delays with `Task.Delay` polling in `ParseThreadLoadTests.waitUntil` and `Thread.Sleep 5` in `PersistThreadTests.waitUntil`.

## implement

[ ] Ticket claim: `loop` sleeps after each `parseOne`. Code: `ParseThread.loop` runs the next `consumer` take immediately after `Async.RunSynchronously` on `parseOne`.

[ ] Ticket claim: `loop` sleeps after each `runOne`. Code: `PersistThread.loop` calls `runRequest` and recurs with no pace step.

[ ] Ticket claim: post-pull pass sleeps after each Change order and each notice. Code: `postReconcileReport` runs `postBeforeChange` (batched `List.iter` notices), then `postChunks` (recursive chunk posts), then `postAfterChange` (more batched notices) in one async turn.

[ ] Ticket claim: sleep is injectable for tests. Code: parse, persist, reconcile, and `postChunks` have no `unit -> unit` or `Async<unit>` pace parameter.

[ ] Ticket claim: parse stack with two ids sleeps between them. Code: no test counts pace invocations on `ParseThread.start`.

[ ] Ticket claim: persist stack with two jobs sleeps between them. Code: no test counts pace invocations on `PersistThread.start`.

[ ] Ticket claim: post-pull with two Change orders sleeps between them. Code: ``postChunks mints Ev`` checks post count only, with an immediate async callback.

[ ] Ticket claim: `requeueOnUnparsed` stays false. Code: private `requeueOnUnparsed = false` in `ParseThread.fs` matches the flag claim; no dedicated test asserts the flag.

[ ] New parse pace test can call `ParseThread.start` with an injected pace field on `ParseThreadDeps`, push two ids on a test `ParseStack`, and assert the pace counter is two after both complete.

[ ] New persist pace test can call `PersistThread.start` with an injected pace on `PersistThreadDeps`, push two jobs on `PersistRequestStack`, and assert the pace counter is two.

[ ] New post-pull pace test can call `LazyLoadReconciliationServer.reconcileFromChanges` or `reconcileReceivedFiles` with stub caps that record posts, a changed-path plan yielding at least two `GraphOnlyChangeChunks.split` chunks, and assert pace fires after each chunk post and after each notice batch item when the implementation slices notices per id.

[ ] New `requeueOnUnparsed` test can run a directory reconcile that returns `push` ids and assert those ids are not consumed from the parse stack while Unparsed remains set.

## Hot loops

[ ] `ParseThread.loop` in `src/Server/ParseThread.fs` — named parse call site. Pulls ids from `consumer` and runs `parseOne` back-to-back on one thread turn per stack drain burst.

[ ] `PersistThread.loop` in `src/Server/Core/PersistThread.fs` — named persist call site. Takes `PersistRequest` values and runs `runRequest` back-to-back.

[ ] `GithubTransportActor.lockMergeAndMark` in `src/Server/GithubTransportActor.fs` — named post-pull entry. Awaits full `LazyLoadReconciliationServer.reconcileFromChanges` inside one workspace lock async.

[ ] `LazyLoadReconciliationServer.reconcileWith` and `postReconcileReport` in `src/Server/LazyLoadReconciliationServer.fs` — named post-pull body. Plans the changed list, posts all pre-change notices, all Change chunks, then all post-change notices in one async workflow.

[ ] `GraphOnlyChangePost.postChunks` in `src/Server/GraphOnlyChangePost.fs` — named Change-order walker used by post-pull. Recurses through every chunk with no yield between chunk posts.

[ ] `LazyLoadReconciliationServer.postNotices`, `postContainerUnparsed`, `postCurrentUnparsed`, and `postFirstReceipt` in `src/Server/LazyLoadReconciliationServer.fs` — extra notice walkers inside post-pull. Each uses `List.iter` over ids in one turn.

[ ] `LazyLoadReconciliationServer.readDirInfoArtifacts` in `src/Server/LazyLoadReconciliationServer.fs` — extra site for ticket item 5. `List.choose` reads every qualifying changed path file synchronously before posting.

[ ] `WorkspaceGit.resolveUnmergedPaths` in `src/Server/WorkspaceGit.fs` — extra site for ticket item 5. `List.fold` resolves each unmerged path during merge inside `lockMergeAndMark`'s pull path.

[ ] `WorkspaceWebDav.walkIncluded` in `src/Server/WorkspaceWebDav.fs` — extra site for ticket item 5. Recursive `List.fold` over workspace children for WebDAV listing depth.

[ ] `ParseThread.enqueueIfRequeue` in `src/Server/ParseThread.fs` — extra iterator gated off while `requeueOnUnparsed` is false. Would `List.iter push` child ids in one turn if re-enabled.

## Seams for tests

[ ] Public `ParseThread.start` and `ParseThread.bootCore` are the parse thread entry points tests already use.

[ ] Public `ParseThread.postParseOps`, `ParseThread.graphFromHost`, and `ParseStack.create` support parse integration fixtures.

[ ] `PersistThread.start` is `internal` and reachable from `Gambol.Server.Tests` as today.

[ ] `LazyLoadReconciliationServer.reconcileReceivedFiles` and `reconcileFromChanges` are `internal` reconcile entry points.

[ ] `GithubTransportActor.lockMergeAndMark`, `finishLoadPull`, and `withWorkspaceLock` are `internal` git-load seams.

[ ] `GraphOnlyChangePost.postChunks` and `GraphOnlyChangePost.mint` are public Change posting seams.

[ ] Injectable pace fits the existing record-field pattern: add `paceAfterSlice: unit -> unit` (or `Async<unit>`) on `ParseThreadDeps` and `PersistThreadDeps`, on private `ReconcileCaps`, and as an optional argument on `GraphOnlyChangePost.postChunks`, defaulting to production sleep in `bootCore`, `DbAgent`, and `FileAgent` wiring.

[ ] Exact signatures today:

```
type ParseThreadDeps =
    { dataDir: string
      consumer: unit -> NodeId option
      push: NodeId -> unit
      getGraph: unit -> Async<Result<Graph, string>>
      postOps: NodeId -> Op list -> Async<Result<unit, string>>
      markUnparsed: NodeId -> unit
      finishParse: NodeId -> unit }

let start (deps: ParseThreadDeps)

type internal PersistThreadDeps = {
    currentState: unit -> GraphAtEvent
    take: unit -> PersistRequest option
    persistNode: Graph -> NodeId -> Result<DateTime, string>
    postNotice: Notice -> unit
}

let internal start (deps: PersistThreadDeps) : unit -> unit

let rec postChunks
    (post: Ev -> Async<Result<CoreChangesAccepted, string>>)
    (commandName: string)
    (chunks: Op list list)
    : Async<Result<unit, string>>

let internal reconcileFromChanges
    (changes: ActorChanges)
    (dataDir: string)
    (workspaceLabel: string)
    (changedPaths: LazyLoadReconciliation.ChangedPath list)

let internal lockMergeAndMark git locked target tracked
```

## Size

[ ] Source files that must change for pacing: `src/Server/ParseThread.fs`, `src/Server/Core/PersistThread.fs`, `src/Server/LazyLoadReconciliationServer.fs`, `src/Server/GraphOnlyChangePost.fs`, plus persist boot wiring in `src/Server/Core/DbAgent.fs` and `src/Server/Core/FileAgent.fs` — six files.

[ ] Optional seventh file only if production default sleep is factored into a shared helper; the ticket allows inline pace on the deps records.

[ ] Tests to add: four facts for two-id parse pace, two-job persist pace, two Change-order post-pull pace, and `requeueOnUnparsed` still false — fits the four-test limit.

[ ] The ticket's four observations map one-to-one to those four tests.