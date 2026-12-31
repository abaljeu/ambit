module Gambol.Server.Tests.WorkspaceGitTests

open System
open System.IO
open System.Threading.Tasks
open Xunit
open Gambol.Server
open Gambol.Shared

let private gitOnPath () = DesktopGit.isAvailable()

let private newTempDir () =
    let dir = Path.Combine(Path.GetTempPath(), $"gambol-wsgit-{Guid.NewGuid()}")
    Directory.CreateDirectory(dir) |> ignore
    dir

let private requireOk label r =
    match r with
    | Ok v -> v
    | Error e -> failwith $"{label}: {e}"

let private git root arguments =
    GitSave.runGit root arguments |> requireOk arguments

let private currentBranch root =
    git root "symbolic-ref --short HEAD"

let private branchOid root branch =
    git root $"rev-parse refs/heads/{branch}"

let private configureIdentity root =
    git root "config user.email test@gambol" |> ignore
    git root "config user.name test" |> ignore

let private commitFile
    (root: string)
    (path: string)
    (text: string)
    (message: string)
    =
    File.WriteAllText(Path.Combine(root, path), text)
    git root "add -A" |> ignore
    git root $"commit -m {message}" |> ignore

let private trackedWorkspace () =
    let parent = newTempDir ()
    let remote = Path.Combine(parent, "remote.git")
    let source = Path.Combine(parent, "source")
    let workspace = Path.Combine(parent, "workspace")
    Directory.CreateDirectory(remote) |> ignore
    git remote "init --bare -b main" |> ignore
    Directory.CreateDirectory(source) |> ignore
    git source "init -b main" |> ignore
    configureIdentity source
    commitFile source "note.txt" "seed" "seed"
    git source $"remote add origin {remote}" |> ignore
    git source "push -u origin main" |> ignore
    git parent $"clone {remote} workspace" |> ignore
    configureIdentity workspace
    parent, remote, source, workspace

let private owned = ChildNode.owners

let private graphWithWorkspace (label: string) : Graph * NodeId =
    let graph0 = Graph.create ()
    let wsId = NodeId.New()
    let wsNode =
        Node.Create(
            wsId,
            text = label,
            name = Filename.create label,
            owner = Graph.workspacesId,
            kind = Special Workspace)
    let graph1 =
        Graph.addDetachedNode wsNode graph0
    let graph2 =
        Graph.replace Graph.workspacesId 0 [] (owned [ wsId ]) graph1
        |> requireOk "workspaces->ws"
    graph2, wsId

[<Fact>]
let ``isRepo is false without git directory`` () =
    let dir = newTempDir ()
    Assert.False(WorkspaceGit.isRepo dir)

[<SkippableFact>]
let ``ensureInit creates .git under workspace root not parent`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let dataDir = newTempDir ()
    let home = Path.Combine(dataDir, "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    Assert.True(WorkspaceGit.isRepo home)
    Assert.False(WorkspaceGit.isRepo dataDir)
    Assert.True(Directory.Exists(Path.Combine(home, ".git")))
    match GitSave.runGit home "symbolic-ref --short HEAD" with
    | Ok branch when not (String.IsNullOrWhiteSpace branch) -> ()
    | _ -> Assert.Fail("expected a checked-out branch after init")

[<SkippableFact>]
let ``ensureInit creates master as default branch`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    Assert.Equal("master", currentBranch home)

[<SkippableFact>]
let ``ensureInit renames lone main branch to master`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    Directory.CreateDirectory(home) |> ignore
    git home "init -b main" |> ignore
    File.WriteAllText(Path.Combine(home, "note.txt"), "main")
    git home "add -A" |> ignore
    git home "-c user.email=test@gambol -c user.name=test commit -m seed"
    |> ignore
    let mainOid = branchOid home "main"

    requireOk "ensureInit" (WorkspaceGit.ensureInit home)

    Assert.Equal("master", currentBranch home)
    Assert.Equal(mainOid, branchOid home "master")

[<SkippableFact>]
let ``ensureInit preserves master branch without renaming`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    Directory.CreateDirectory(home) |> ignore
    git home "init -b master" |> ignore
    File.WriteAllText(Path.Combine(home, "note.txt"), "existing")
    git home "add -A" |> ignore
    git home "-c user.email=test@gambol -c user.name=test commit -m seed"
    |> ignore
    let originalOid = branchOid home "master"

    requireOk "ensureInit" (WorkspaceGit.ensureInit home)

    Assert.Equal("master", currentBranch home)
    Assert.Equal(originalOid, branchOid home "master")

[<SkippableFact>]
let ``currentBranch reads attached branch from HEAD file`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    Directory.CreateDirectory(home) |> ignore
    git home "init -b master" |> ignore
    match WorkspaceGit.currentBranch home with
    | Ok branch -> Assert.Equal("master", branch)
    | Error err -> Assert.Fail(err)

[<SkippableFact>]
let ``ensureInit does not switch away from existing checked out branch`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "initial ensureInit" (WorkspaceGit.ensureInit home)
    git home "branch -m main" |> ignore
    File.WriteAllText(Path.Combine(home, "note.txt"), "main")
    WorkspaceGit.commitAll home "main commit" None
    |> requireOk "main commit"
    |> ignore
    let mainOid = branchOid home "main"
    git home "checkout -b master" |> ignore
    File.WriteAllText(Path.Combine(home, "note.txt"), "master")
    WorkspaceGit.commitAll home "master commit" None
    |> requireOk "master commit"
    |> ignore
    let masterOid = branchOid home "master"

    requireOk "ensureInit" (WorkspaceGit.ensureInit home)

    Assert.Equal("master", currentBranch home)
    Assert.Equal(mainOid, branchOid home "main")
    Assert.Equal(masterOid, branchOid home "master")

[<SkippableFact>]
let ``ensureInit is idempotent when .git already present`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "first" (WorkspaceGit.ensureInit home)
    requireOk "second" (WorkspaceGit.ensureInit home)
    Assert.True(WorkspaceGit.isRepo home)

[<SkippableFact>]
let ``ensureInit excludes reserved gambol dot files from tracking`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    File.WriteAllText(Path.Combine(home, "gambol.events"), "bookkeeping")
    File.WriteAllText(Path.Combine(home, "GAMBOL.meta"), "bookkeeping")
    File.WriteAllText(Path.Combine(home, "gambol"), "ordinary")
    let status = WorkspaceGit.statusPorcelain home |> requireOk "status"
    Assert.DoesNotContain("gambol.events", status)
    Assert.DoesNotContain("GAMBOL.meta", status)
    Assert.Contains("gambol", status)

[<SkippableFact>]
let ``ensureInit sets receive.denyNonFastForwards`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    match GitSave.runGit home "config --get receive.denyNonFastForwards" with
    | Ok value -> Assert.Equal("true", value)
    | Error err -> Assert.Fail(err)

[<SkippableFact>]
let ``writeDocument for Workspace inits repo under label`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let dataDir = newTempDir ()
    let graph, wsId = graphWithWorkspace "home"
    DocumentPersistWrite.writeDocument dataDir graph wsId
    |> requireOk "writeDocument"
    |> ignore
    Assert.True(WorkspaceGit.isRepo (Path.Combine(dataDir, "home")))
    Assert.False(WorkspaceGit.isRepo dataDir)

[<SkippableFact>]
let ``isDirty is false on clean repo and true after edit`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    File.WriteAllText(Path.Combine(home, "a.txt"), "one")
    requireOk "commit"
        (WorkspaceGit.commitAll home "rev 1" (Some "test-client"))
    |> ignore
    match WorkspaceGit.isDirty home with
    | Ok dirty -> Assert.False(dirty)
    | Error err -> Assert.Fail(err)
    File.WriteAllText(Path.Combine(home, "a.txt"), "two")
    match WorkspaceGit.isDirty home with
    | Ok dirty -> Assert.True(dirty)
    | Error err -> Assert.Fail(err)

[<SkippableFact>]
let ``commitAll message includes client hint`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    File.WriteAllText(Path.Combine(home, "note.txt"), "x")
    let hint = "Win32; Mozilla/5.0"
    requireOk "commit"
        (WorkspaceGit.commitAll home "rev 3" (Some hint))
    |> ignore
    match GitSave.runGit home "log -1 --pretty=%s" with
    | Ok subject ->
        Assert.Equal("rev 3 | client: Win32; Mozilla/5.0", subject)
    | Error err -> Assert.Fail(err)

[<SkippableFact>]
let ``commitAll does not touch sibling workspace`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let dataDir = newTempDir ()
    let home = Path.Combine(dataDir, "home")
    let other = Path.Combine(dataDir, "other")
    requireOk "init home" (WorkspaceGit.ensureInit home)
    requireOk "init other" (WorkspaceGit.ensureInit other)
    File.WriteAllText(Path.Combine(home, "h.txt"), "h1")
    File.WriteAllText(Path.Combine(other, "o.txt"), "o1")
    requireOk "seed home"
        (WorkspaceGit.commitAll home "seed" None)
    |> ignore
    requireOk "seed other"
        (WorkspaceGit.commitAll other "seed" None)
    |> ignore
    File.WriteAllText(Path.Combine(home, "h.txt"), "h2")
    File.WriteAllText(Path.Combine(other, "o.txt"), "o2")
    requireOk "commit home"
        (WorkspaceGit.commitAll home "rev 9" (Some "client-a"))
    |> ignore
    match WorkspaceGit.isDirty home with
    | Ok dirty -> Assert.False(dirty)
    | Error err -> Assert.Fail(err)
    match WorkspaceGit.isDirty other with
    | Ok dirty -> Assert.True(dirty)
    | Error err -> Assert.Fail(err)
    match GitSave.runGit other "log -1 --pretty=%s" with
    | Ok subject -> Assert.Equal("seed", subject)
    | Error err -> Assert.Fail(err)

[<SkippableFact>]
let ``statusPorcelain reports untracked file`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    File.WriteAllText(Path.Combine(home, "new.txt"), "n")
    match WorkspaceGit.statusPorcelain home with
    | Ok text -> Assert.False(String.IsNullOrWhiteSpace text)
    | Error err -> Assert.Fail(err)

[<SkippableFact>]
let ``jitCommitBeforeWorkspacePush commits dirty tree`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = Path.Combine(newTempDir (), "home")
    requireOk "ensureInit" (WorkspaceGit.ensureInit home)
    File.WriteAllText(Path.Combine(home, "a.txt"), "one")
    match WorkspaceGit.isDirty home with
    | Ok dirty -> Assert.True(dirty)
    | Error err -> Assert.Fail(err)
    requireOk "jit"
        (WorkspaceGit.jitCommitBeforeWorkspacePush home (Some "test-client"))
    |> ignore
    match WorkspaceGit.isDirty home with
    | Ok dirty -> Assert.False(dirty)
    | Error err -> Assert.Fail(err)
    match GitSave.runGit home "log -1 --pretty=%s" with
    | Ok subject ->
        Assert.Contains("workspace-push", subject)
        Assert.Contains("client: test-client", subject)
    | Error err -> Assert.Fail(err)

[<Fact>]
let ``parseChangedPaths handles NUL separated A D R and M rows`` () =
    let raw =
        "A\000added.txt\000"
        + "D\000deleted.txt\000"
        + "R087\000old name.txt\000new name.txt\000"
        + "M\000modified.txt\000"
    let parsed = WorkspaceGit.parseChangedPaths raw |> requireOk "parse"
    let expected =
        [ LazyLoadReconciliation.Added "added.txt"
          LazyLoadReconciliation.Deleted "deleted.txt"
          LazyLoadReconciliation.Renamed("old name.txt", "new name.txt")
          LazyLoadReconciliation.Modified "modified.txt" ]
    Assert.Equal<LazyLoadReconciliation.ChangedPath list>(expected, parsed)

[<SkippableFact>]
let ``changedPathsBetween extracts rename delete add and modify`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let root = Path.Combine(newTempDir (), "home")
    requireOk "init" (WorkspaceGit.ensureInit root)
    File.WriteAllText(Path.Combine(root, "rename.txt"), "rename")
    File.WriteAllText(Path.Combine(root, "delete.txt"), "delete")
    File.WriteAllText(Path.Combine(root, "modify.txt"), "before")
    requireOk "seed" (WorkspaceGit.commitAll root "seed" None) |> ignore
    let oldHead = WorkspaceGit.tryHead root |> requireOk "old head" |> Option.get
    File.Move(
        Path.Combine(root, "rename.txt"),
        Path.Combine(root, "renamed.txt"))
    File.Delete(Path.Combine(root, "delete.txt"))
    File.WriteAllText(Path.Combine(root, "modify.txt"), "after")
    File.WriteAllText(Path.Combine(root, "added.txt"), "added")
    requireOk "change" (WorkspaceGit.commitAll root "change" None) |> ignore
    let newHead = WorkspaceGit.tryHead root |> requireOk "new head" |> Option.get
    let changes =
        WorkspaceGit.changedPathsBetween root (Some oldHead) newHead
        |> requireOk "changed paths"
    Assert.Contains(LazyLoadReconciliation.Added "added.txt", changes)
    Assert.Contains(LazyLoadReconciliation.Deleted "delete.txt", changes)
    Assert.Contains(LazyLoadReconciliation.Modified "modify.txt", changes)
    Assert.Contains(
        LazyLoadReconciliation.Renamed("rename.txt", "renamed.txt"),
        changes)

[<SkippableFact>]
let ``remoteExists reports any configured remote`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let root = Path.Combine(newTempDir (), "home")
    requireOk "init" (WorkspaceGit.ensureInit root)
    Assert.False(WorkspaceGit.remoteExists root |> requireOk "without remote")
    git root "remote add backup https://example.invalid/repo.git" |> ignore
    Assert.True(WorkspaceGit.remoteExists root |> requireOk "with remote")

[<SkippableFact>]
let ``pullTracked fast forwards the current tracked branch`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, source, workspace = trackedWorkspace ()
    commitFile source "note.txt" "from remote" "remote-change"
    git source "push origin main" |> ignore

    let tracked = WorkspaceGit.trackedBranch workspace |> requireOk "tracked"
    Assert.Equal("main", tracked.branch)
    Assert.Equal("origin", tracked.remote)
    Assert.Equal("refs/heads/main", tracked.upstream)
    WorkspaceGit.pullTracked workspace |> requireOk "pull" |> ignore

    Assert.Equal("from remote", File.ReadAllText(Path.Combine(workspace, "note.txt")))
    Assert.Equal(branchOid source "main", branchOid workspace "main")

[<SkippableFact>]
let ``pullTracked keeps a file only the Server changed`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, source, workspace = trackedWorkspace ()
    commitFile workspace "server.txt" "server" "server-change"
    commitFile source "remote.txt" "remote" "remote-change"
    git source "push origin main" |> ignore

    WorkspaceGit.pullTracked workspace |> requireOk "pull" |> ignore

    Assert.Equal(
        "server",
        File.ReadAllText(Path.Combine(workspace, "server.txt")))
    Assert.Equal(
        "remote",
        File.ReadAllText(Path.Combine(workspace, "remote.txt")))

let private assertNoConflictMarkers (text: string) =
    Assert.DoesNotContain("<<<<<<<", text)
    Assert.DoesNotContain("=======", text)
    Assert.DoesNotContain(">>>>>>>", text)

[<SkippableFact>]
let ``pullTracked takes the remote file when both sides edited`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, source, workspace = trackedWorkspace ()
    commitFile workspace "note.txt" "server" "server-edit"
    commitFile source "note.txt" "remote" "remote-edit"
    git source "push origin main" |> ignore

    WorkspaceGit.pullTracked workspace |> requireOk "pull" |> ignore

    let text = File.ReadAllText(Path.Combine(workspace, "note.txt"))
    Assert.Equal("remote", text)
    assertNoConflictMarkers text
    let remoteTip = branchOid source "main"
    Assert.Equal(remoteTip, git workspace "rev-parse HEAD^2")
    File.WriteAllText(Path.Combine(workspace, "later.txt"), "later")
    WorkspaceGit.saveTracked workspace "later" None
    |> requireOk "save"
    |> ignore

[<SkippableFact>]
let ``pullTracked takes the remote file when both sides added the path`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, source, workspace = trackedWorkspace ()
    commitFile workspace "added.txt" "server" "server-add"
    commitFile source "added.txt" "remote" "remote-add"
    git source "push origin main" |> ignore

    WorkspaceGit.pullTracked workspace |> requireOk "pull" |> ignore

    let text = File.ReadAllText(Path.Combine(workspace, "added.txt"))
    Assert.Equal("remote", text)
    assertNoConflictMarkers text

[<SkippableFact>]
let ``pullTracked removes a file the remote deleted`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, source, workspace = trackedWorkspace ()
    commitFile workspace "note.txt" "server" "server-edit"
    git source "rm note.txt" |> ignore
    git source "commit -m remote-delete" |> ignore
    git source "push origin main" |> ignore

    WorkspaceGit.pullTracked workspace |> requireOk "pull" |> ignore

    Assert.False(File.Exists(Path.Combine(workspace, "note.txt")))

[<SkippableFact>]
let ``pullTracked keeps a remote edit when the Server deleted the path`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, source, workspace = trackedWorkspace ()
    git workspace "rm note.txt" |> ignore
    git workspace "commit -m server-delete" |> ignore
    commitFile source "note.txt" "remote" "remote-edit"
    git source "push origin main" |> ignore

    WorkspaceGit.pullTracked workspace |> requireOk "pull" |> ignore

    let text = File.ReadAllText(Path.Combine(workspace, "note.txt"))
    Assert.Equal("remote", text)
    assertNoConflictMarkers text

[<SkippableFact>]
let ``saveTracked commits then pushes while honoring gitignore`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let parent, remote, _, workspace = trackedWorkspace ()
    File.WriteAllText(Path.Combine(workspace, ".gitignore"), "ignored.txt\n")
    File.WriteAllText(Path.Combine(workspace, "saved.txt"), "saved")
    File.WriteAllText(Path.Combine(workspace, "ignored.txt"), "ignored")

    WorkspaceGit.saveTracked workspace "save" None
    |> requireOk "save"
    |> ignore

    let verify = Path.Combine(parent, "verify")
    git parent $"clone {remote} verify" |> ignore
    Assert.True(File.Exists(Path.Combine(verify, "saved.txt")))
    Assert.False(File.Exists(Path.Combine(verify, "ignored.txt")))
    Assert.Equal(branchOid verify "main", branchOid workspace "main")

[<SkippableFact>]
let ``saveTracked rejects a non fast forward push`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let parent, remote, _, workspace = trackedWorkspace ()
    let peer = Path.Combine(parent, "peer")
    git parent $"clone {remote} peer" |> ignore
    configureIdentity peer
    commitFile peer "peer.txt" "peer" "peer-change"
    git peer "push origin main" |> ignore
    File.WriteAllText(Path.Combine(workspace, "local.txt"), "local")

    match WorkspaceGit.saveTracked workspace "save" None with
    | Ok _ -> Assert.Fail("expected non-fast-forward rejection")
    | Error error ->
        Assert.True(
            error.Contains("non-fast-forward", StringComparison.OrdinalIgnoreCase)
            || error.Contains("fetch first", StringComparison.OrdinalIgnoreCase))
        Assert.True(error.Length <= 400)

[<SkippableFact>]
let ``saveTracked conflict error names an unmerged path`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, _, workspace = trackedWorkspace ()
    git workspace "checkout -b other" |> ignore
    commitFile workspace "note.txt" "other" "other-change"
    git workspace "checkout main" |> ignore
    commitFile workspace "note.txt" "main" "main-change"
    GitSave.runGit workspace "merge other" |> ignore

    match WorkspaceGit.saveTracked workspace "save" None with
    | Ok _ -> Assert.Fail("expected conflict rejection")
    | Error error ->
        Assert.Contains("note.txt", error)
        Assert.True(error.Length <= 400)

[<SkippableFact>]
let ``pullTracked local conflict error names the path`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let _, _, source, workspace = trackedWorkspace ()
    commitFile source "note.txt" "remote" "remote-change"
    git source "push origin main" |> ignore
    File.WriteAllText(Path.Combine(workspace, "note.txt"), "local")

    match WorkspaceGit.pullTracked workspace with
    | Ok _ -> Assert.Fail("expected local conflict rejection")
    | Error error ->
        Assert.Contains("note.txt", error)
        Assert.True(error.Length <= 400)

[<SkippableFact>]
let ``pullTracked condenses other git failures`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let root = Path.Combine(newTempDir (), "home")
    requireOk "init" (WorkspaceGit.ensureInit root)
    commitFile root "note.txt" "seed" "seed"
    let missing = Path.Combine(newTempDir (), "missing.git")
    git root $"remote add origin {missing}" |> ignore
    git root "config branch.master.remote origin" |> ignore
    git root "config branch.master.merge refs/heads/master" |> ignore

    match WorkspaceGit.pullTracked root with
    | Ok _ -> Assert.Fail("expected pull failure")
    | Error error ->
        Assert.Contains("does not appear to be a git repository", error)
        Assert.True(error.Length <= 400)

let private holdWorkspace
    (graph: Graph)
    (workspaceId: NodeId)
    (release: TaskCompletionSource<unit>)
    (held: TaskCompletionSource<unit>)
    =
    Task.Run(fun () ->
        match
            NodeLockPool.withLock graph workspaceId (fun () ->
                held.SetResult()
                release.Task.Wait()
                ())
        with
        | Ok () -> ()
        | Error rejection -> Assert.Fail($"holder: {rejection}"))

[<Fact>]
let ``Persist write waits while the Workspace lock is held`` () =
    let dataDir = newTempDir ()
    let graph, wsId = graphWithWorkspace "home"
    let release = TaskCompletionSource<unit>()
    let held = TaskCompletionSource<unit>()
    let before = NodeLockPool.entryCount ()
    let holder = holdWorkspace graph wsId release held
    held.Task.Wait()
    let entered = TaskCompletionSource<unit>()
    let persist =
        Task.Run(fun () ->
            let result =
                DocumentPersistWrite.writeDocument dataDir graph wsId
            entered.SetResult()
            result)
    (NodeLockPool.waitUntilQueued (before + 2)).Wait()
    Assert.False(entered.Task.IsCompleted)
    Assert.False(File.Exists(Path.Combine(dataDir, "home", ".amb")))
    release.SetResult()
    persist.Wait()
    persist.Result |> requireOk "Persist" |> ignore
    Assert.True(File.Exists(Path.Combine(dataDir, "home", ".amb")))
    holder.Wait()
    Assert.Equal(before, NodeLockPool.entryCount ())

[<Fact>]
let ``parse reads wait while the Workspace lock is held`` () =
    let dataDir = newTempDir ()
    let graph, wsId, dirId, fileId, _ =
        DocumentPersistenceTests.Fixtures.graphWithNestedDocs ()
    DocumentPersistWrite.writeAllDocuments dataDir graph
    |> requireOk "layout"
    |> ignore
    let release = TaskCompletionSource<unit>()
    let held = TaskCompletionSource<unit>()
    let before = NodeLockPool.entryCount ()
    let holder = holdWorkspace graph wsId release held
    held.Task.Wait()
    let fileEntered = TaskCompletionSource<unit>()
    let parse =
        Task.Run(fun () ->
            let result =
                DocumentPersistWrite.planParseFile
                    dataDir
                    graph
                    fileId
                    None
            fileEntered.SetResult()
            result)
    let fileQueued = NodeLockPool.waitUntilQueued (before + 2)
    Task.WaitAny(fileQueued, fileEntered.Task) |> ignore
    Assert.True(fileQueued.IsCompleted, "parse read did not request the lock")
    Assert.False(fileEntered.Task.IsCompleted)
    release.SetResult()
    parse.Wait()
    parse.Result |> requireOk "parse" |> ignore
    holder.Wait()
    let graph =
        GraphMutate.setParseState dirId ParseState.Unparsed graph
        |> requireOk "unparsed directory"
    let releaseDir = TaskCompletionSource<unit>()
    let heldDir = TaskCompletionSource<unit>()
    let beforeDir = NodeLockPool.entryCount ()
    let holderDir = holdWorkspace graph wsId releaseDir heldDir
    heldDir.Task.Wait()
    let posted = TaskCompletionSource<unit>()
    let threadDone = TaskCompletionSource<unit>()
    let once = ref true
    ParseThread.start
        { dataDir = dataDir
          consumer =
            fun () ->
                if once.Value then
                    once.Value <- false
                    Some dirId
                else
                    threadDone.SetResult()
                    None
          push = ignore
          getGraph = fun () -> async.Return (Ok graph)
          postOps =
            fun _ _ ->
                posted.SetResult()
                async.Return (Ok ())
          markUnparsed = ignore
          finishParse = ignore }
    let dirQueued = NodeLockPool.waitUntilQueued (beforeDir + 2)
    Task.WaitAny(dirQueued, threadDone.Task) |> ignore
    Assert.True(
        dirQueued.IsCompleted,
        "directory reconcile did not request the lock")
    Assert.False(posted.Task.IsCompleted)
    releaseDir.SetResult()
    posted.Task.Wait()
    holderDir.Wait()
    Assert.Equal(beforeDir, NodeLockPool.entryCount ())

[<SkippableFact>]
let ``commitAll and ensureInit on one repository both return Ok`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let home = newTempDir ()
    requireOk "init" (WorkspaceGit.ensureInit home) |> ignore
    configureIdentity home
    File.WriteAllText(Path.Combine(home, "note.txt"), "one")
    requireOk "seed" (WorkspaceGit.commitAll home "seed" None) |> ignore
    File.WriteAllText(Path.Combine(home, "note.txt"), "two")
    let commit = Task.Run(fun () -> WorkspaceGit.commitAll home "concurrent" None)
    let init = Task.Run(fun () -> WorkspaceGit.ensureInit home)
    Task.WaitAll(commit, init)
    match commit.Result with
    | Ok _ -> ()
    | Error err -> Assert.Fail(err)
    match init.Result with
    | Ok () -> ()
    | Error err -> Assert.Fail(err)
    Assert.False(File.Exists(Path.Combine(home, ".git", "index.lock")))

[<Fact>]
let ``Persist and git paths have no work tree gate`` () =
    let flags =
        Reflection.BindingFlags.Static
        ||| Reflection.BindingFlags.Public
        ||| Reflection.BindingFlags.NonPublic
        ||| Reflection.BindingFlags.DeclaredOnly
    let methodNames (typeName: string) =
        let moduleType =
            typeof<GithubTransportGit>.Assembly.GetType typeName
        Assert.NotNull moduleType
        moduleType.GetMethods flags
        |> Array.map (fun method -> method.Name)
    let sharedNames =
        System.Reflection.Assembly.Load("Gambol.Shared.DotNet")
            .GetType("Gambol.Shared.GitRun")
    Assert.NotNull sharedNames
    let gitRunNames =
        sharedNames.GetMethods flags
        |> Array.map (fun method -> method.Name)
    Assert.DoesNotContain("withWorkTreeGate", gitRunNames)
    Assert.DoesNotContain(
        "withWorkTreeGate",
        methodNames "Gambol.Server.WorkspaceGit")
    Assert.DoesNotContain(
        "withWorkTreeGates",
        methodNames "Gambol.Server.DocumentPersistPath")
    let gitFields =
        typeof<GithubTransportGit>.GetProperties()
        |> Array.map (fun property -> property.Name)
    Assert.DoesNotContain("withWorkTreeGate", gitFields)

[<SkippableFact>]
let ``remoteTip is absent until a remote exists then reports ahead`` () =
    Skip.IfNot(gitOnPath(), "git not on PATH")
    let bare = newTempDir ()
    git bare "init -b master" |> ignore
    Assert.Equal(Ok None, WorkspaceGit.remoteTip bare)
    let _, remote, _, workspace = trackedWorkspace ()
    let synced = WorkspaceGit.remoteTip workspace |> requireOk "synced"
    match synced with
    | None -> failwith "expected a remote"
    | Some tip ->
        Assert.Contains("remote.git", tip.remote.Replace('\\', '/'))
        Assert.Equal(0, tip.ahead)
        Assert.Equal(0, tip.behind)
        Assert.Contains(Path.GetFileName remote, tip.remote)
    commitFile workspace "note.txt" "changed" "ahead-one"
    let ahead = WorkspaceGit.remoteTip workspace |> requireOk "ahead"
    match ahead with
    | Some tip -> Assert.Equal(1, tip.ahead)
    | None -> failwith "expected a remote after commit"
