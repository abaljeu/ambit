module Gambol.Server.Tests.ResetBetweenTestsHangTests

open System.Threading
open Xunit
open Gambol.CloudAgents
open Gambol.Server
open Gambol.Server.Tests.TestBackend

let private unusedConfig = { RunnerConfig.ApiKey = "unused" }

let private finishedUnused =
    Finished
        { AgentResult.Text = "unused"
          Git = [] }

let private waitUntilPolled baseline remainingMs =
    let rec spin left =
        if AgentRunner.fakeStreamPollCount () > baseline then
            true
        elif left <= 0 then
            false
        else
            Thread.Sleep 10
            spin (left - 10)
    spin remainingMs

let private emptyFold = { Seed = (); OnEvent = fun () _ -> () }

/// A fake stream with no stored result polls in waitFakeStream.
/// Clearing the fake used to leave that poll running, and the reset
/// join on that thread then waited with no bound.
[<Fact>]
let ``reset between tests ends when a fake stream never completes`` () =
    Assert.True(AgentRunner.setFake (Some (fun _ -> finishedUnused)))
    let baseline = AgentRunner.fakeStreamPollCount ()
    let streamThread =
        Thread(fun () ->
            AgentRunner.streamUntilComplete
                { Config = unusedConfig
                  AgentId = "reset-hang"
                  RunId = "reset-hang"
                  MaxWaitMs = None }
                emptyFold
            |> ignore)
    streamThread.IsBackground <- true
    streamThread.Start()
    try
        Assert.True(
            waitUntilPolled baseline 2000,
            "fake stream did not poll")
        Assert.True(AgentRunner.setFake None)
        Assert.True(
            streamThread.Join 2000,
            "fake stream still polling after the fake was cleared")
        ServerRunRegistry.registerParseJoin (fun () ->
            streamThread.Join() |> ignore)
        let conn = requireDbConnStr ()
        resetTestDatabase conn |> fun work ->
            work.GetAwaiter().GetResult()
    finally
        AgentRunner.setFake None |> ignore

/// The reset's parse join used to call thread.Join with no timeout.
[<Fact>]
let ``reset between tests names the test when a join hits its bound`` () =
    let release = new ManualResetEventSlim(false)
    let blocked = Thread(fun () -> release.Wait() |> ignore)
    blocked.IsBackground <- true
    blocked.Start()
    ServerRunRegistry.registerParseJoin (fun () -> blocked.Join())
    try
        let message =
            try
                ServerRunRegistry.stopAll ()
                ""
            with ex ->
                ex.ToString()
        Assert.Contains("reset between tests timed out", message)
        Assert.Contains("parse join", message)
        Assert.Contains(
            "reset between tests names the test when a join hits its bound",
            message)
    finally
        release.Set()
        blocked.Join() |> ignore

/// The first await returns from the test method.
/// The timeout still names this test.
[<Fact>]
let ``reset between tests names the test after the test method returns`` () =
    task {
        let release = new ManualResetEventSlim(false)
        let blocked = Thread(fun () -> release.Wait() |> ignore)
        blocked.IsBackground <- true
        blocked.Start()
        ServerRunRegistry.registerParseJoin (fun () -> blocked.Join())
        try
            do! System.Threading.Tasks.Task.Yield()
            let message =
                try
                    ServerRunRegistry.stopAll ()
                    ""
                with ex ->
                    ex.ToString()
            let expected =
                "reset between tests timed out in '"
                + "reset between tests names the test after the test method returns"
                + "' while waiting for parse join"
            Assert.Contains(expected, message)
        finally
            release.Set()
            blocked.Join() |> ignore
    }
