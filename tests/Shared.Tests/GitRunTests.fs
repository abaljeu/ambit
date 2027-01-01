module GitRunTests

open System
open System.IO
open System.Reflection
open System.Threading.Tasks
open Gambol.Shared
open Xunit

[<Fact>]
let ``gitExec has no private work tree gate`` () =
    let gitRun =
        System.Reflection.Assembly.Load("Gambol.Shared.DotNet")
            .GetType("Gambol.Shared.GitRun")
    Assert.NotNull gitRun
    let names =
        gitRun.GetMethods(
            BindingFlags.Static
            ||| BindingFlags.Public
            ||| BindingFlags.NonPublic
            ||| BindingFlags.DeclaredOnly)
        |> Array.map (fun method -> method.Name)
    Assert.Contains("gitExec", names)
    Assert.DoesNotContain("withWorkTreeGate", names)

let private newTempDir () =
    let dir =
        Path.Combine(
            Path.GetTempPath(),
            $"gambol-gitrun-{Guid.NewGuid()}")
    Directory.CreateDirectory(dir) |> ignore
    dir

[<Fact>]
let ``withRepository holds one repository until the holder returns`` () =
    let root = newTempDir ()
    let release = TaskCompletionSource<unit>()
    let holderEntered = TaskCompletionSource<unit>()
    let waiterEntered = TaskCompletionSource<unit>()
    let holder =
        Task.Run(fun () ->
            GitRun.withRepository root (fun () ->
                holderEntered.SetResult()
                release.Task.Wait()))
    holderEntered.Task.Wait()
    let waiter =
        Task.Run(fun () ->
            GitRun.withRepository root (fun () ->
                waiterEntered.SetResult()))
    (GitRun.waitUntilQueued root 2).Wait()
    Assert.False(waiterEntered.Task.IsCompleted)
    release.SetResult()
    waiterEntered.Task.Wait()
    Task.WaitAll(holder, waiter)

[<SkippableFact>]
let ``withRepository lets the holder run gitExec on that repository`` () =
    Skip.IfNot(DesktopGit.isAvailable(), "git not on PATH")
    let root = newTempDir ()
    GitRun.withRepository root (fun () ->
        match GitRun.gitExec root "--version" with
        | Ok text ->
            Assert.Contains("git", text, StringComparison.OrdinalIgnoreCase)
        | Error err -> Assert.Fail(err))
