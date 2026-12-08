namespace Gambol.Server

open System
open System.Collections.Concurrent
open Gambol.Shared

/// The node that this push names.
type PersistRequest = {
    nodeId: NodeId
}

/// LIFO persist requests. take blocks until push.
[<RequireQualifiedAccess>]
module PersistRequestStack =

    type private DeferredGate = {
        pending: int ref
        closed: bool ref
        sync: obj
    }

    let private gates =
        System.Collections.Generic.Dictionary<
            BlockingCollection<PersistRequest>,
            DeferredGate>()

    let private gatesSync = obj ()

    let private gateOf stack =
        lock gatesSync (fun () ->
            match gates.TryGetValue stack with
            | true, gate -> Some gate
            | _ -> None)

    let private addGate stack =
        lock gatesSync (fun () ->
            gates.Add(
                stack,
                { pending = ref 0
                  closed = ref false
                  sync = obj () }))

    /// A live turn claims a step with true. Finished work is false.
    /// Armed work that no turn has claimed does not count.
    let noteDeferred stack armed =
        match gateOf stack with
        | None -> ()
        | Some gate ->
            lock gate.sync (fun () ->
                let next =
                    if armed then gate.pending.Value + 1
                    else max 0 (gate.pending.Value - 1)
                gate.pending.Value <- next
                if next = 0 then
                    System.Threading.Monitor.PulseAll gate.sync)

    /// The holder is the agent's stack cell.
    let noteBound
        (holder: PersistRequest BlockingCollection option ref)
        armed
        =
        match holder.Value with
        | None -> ()
        | Some stack -> noteDeferred stack armed

    /// The mailbox will not run another turn. stop must not wait.
    let releaseDeferred stack () =
        match gateOf stack with
        | None -> ()
        | Some gate ->
            lock gate.sync (fun () ->
                gate.closed.Value <- true
                System.Threading.Monitor.PulseAll gate.sync)

    /// Close the holder's gate. No stack is a no-op.
    let releaseBound
        (holder: PersistRequest BlockingCollection option ref)
        ()
        =
        match holder.Value with
        | None -> ()
        | Some stack -> releaseDeferred stack ()

    let private waitDeferred stack =
        match gateOf stack with
        | None -> ()
        | Some gate ->
            lock gate.sync (fun () ->
                while gate.pending.Value > 0 && not gate.closed.Value do
                    System.Threading.Monitor.Wait gate.sync |> ignore)

    /// Stop after claimed steps finish. A closed gate is not waited on.
    /// takeUntilStop then returns None.
    let stop (stack: BlockingCollection<PersistRequest>) =
        waitDeferred stack
        try
            stack.CompleteAdding()
        with :? InvalidOperationException -> ()

    /// Empty stack. The collection is this concrete request type.
    /// Stop is registered the same way the collector stack was.
    let create () : BlockingCollection<PersistRequest> =
        let store = ConcurrentStack<PersistRequest>()
        let stack = new BlockingCollection<PersistRequest>(store)
        addGate stack
        ServerRunRegistry.registerPersistUnblock (fun () -> stop stack)
        stack

    /// Push this request. The newest request is the next take.
    /// A stopped stack drops the request.
    let push
        (stack: BlockingCollection<PersistRequest>)
        (request: PersistRequest)
        =
        ServerRunRegistry.notePersistQueued ()
        try
            stack.Add request
        with :? InvalidOperationException ->
            ServerRunRegistry.notePersistFinished ()

    /// Push this node when a stack is bound. No stack is a no-op.
    let pushBoundNode
        (holder: PersistRequest BlockingCollection option ref)
        (nodeId: NodeId)
        =
        match holder.Value with
        | None -> ()
        | Some stack ->
            push stack { nodeId = nodeId }

    /// Block until a request is present, then return the newest.
    let take (stack: BlockingCollection<PersistRequest>) : PersistRequest =
        stack.Take ()

    /// Block until a request is present. None means the stack is stopped.
    let takeUntilStop
        (stack: BlockingCollection<PersistRequest>)
        : PersistRequest option =
        try
            Some(stack.Take())
        with :? InvalidOperationException ->
            None
