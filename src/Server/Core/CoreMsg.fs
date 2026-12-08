namespace Gambol.Server

open Gambol.Shared

[<RequireQualifiedAccess>]
type internal Query =
    | GraphAtEvent of AsyncReplyChannel<Result<GraphAtEvent, string>>
    | LastEventId of AsyncReplyChannel<Result<EventId, string>>
    | EventsSince of
        after: EventId *
        AsyncReplyChannel<Result<EventLog, string>>

[<RequireQualifiedAccess>]
type internal Mailbox =
    | PlaceOrder of
        placed: PlacedOrder *
        caller: Caller *
        reply: AsyncReplyChannel<Result<EventId, string>>
    | Ask of Query

[<RequireQualifiedAccess>]
module internal Mailbox =

    /// Mailbox.PlaceOrder. The PlacedOrder authority is the caller's.
    let internal placeForCaller
        (placed: PlacedOrder)
        (caller: Caller)
        (reply: AsyncReplyChannel<Result<EventId, string>>)
        =
        Mailbox.PlaceOrder (
            { placed with authority = caller.authority },
            caller,
            reply)

[<RequireQualifiedAccess>]
type internal CoreQueue =
    | Public of Mailbox
    | Notice of Notice
    | DropAuthority of stopped: StoppedAdmission
    /// Shutdown asks the loop to exit after this item. The reply means it exited.
    | Shutdown of AsyncReplyChannel<unit>

type CoreMailboxAccess = {
    graphAtEvent: unit -> Result<GraphAtEvent, string>
    getEventId: unit -> Result<EventId, string>
    getEventsSince:
        Gambol.Shared.EventId
            -> Result<Ev list, string>
    getEventLog: unit -> Result<EventLog, string>
    findSubmissionEvent:
        System.Guid -> Result<Ev option, string>
    appendEvent:
        Ev -> Result<unit, string>
    /// Store step runs after the effect and the in-memory apply, before the graph is published.
    /// Ok is the stored event and the acceptance.
    applyEvent:
        Ev
            -> bool
            -> (CoreChangesAccepted -> Result<Ev, string>)
            -> Result<Ev * CoreChangesAccepted, string>
    /// One queued projection write. Ok leaves a failed write pending.
    writeProjection: unit -> Result<unit, string>
    replaceGraph: Notice -> Graph -> unit
    noteDiffDone: NodeId -> unit
    noteParsed: NodeId -> unit
    pushPersist: NodeId -> unit
    notePersisted: unit -> unit
    noteWriteFailed: unit -> unit
}

/// Persist + lifecycle the mailbox hosts. File and Db build this; CoreMailbox
/// does not read agent fields.
type internal PersistFilling = {
    handlers: CoreMailboxAccess
    onError: string -> string -> exn -> unit
    formatError: string -> string
    isReady: unit -> bool
    dispose: unit -> unit
    until: Async<Result<unit, string>> option
    bindPersistFinished: (Notice -> unit) -> unit
    /// True claims one step a live turn will finish. False marks it finished.
    noteDeferred: bool -> unit
    /// The mailbox has stopped. stop must not wait past this.
    releaseDeferred: unit -> unit
}
