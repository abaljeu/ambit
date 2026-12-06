namespace Gambol.Server

open Gambol.Shared

/// One EVENT-DECODE-DROP or RECOVER-INVALID line for each pass.
[<RequireQualifiedAccess>]
module internal DbAgentStartupLog =

    type LogSpan = {
        count: int
        firstId: int
        lastId: int
        firstDetail: string
    }

    let noteStartupDrop (span: LogSpan option) (id: int) (detail: string) =
        match span with
        | None ->
            Some {
                count = 1
                firstId = id
                lastId = id
                firstDetail = detail
            }
        | Some current ->
            Some { current with count = current.count + 1; lastId = id }

    let private spanDetail (span: LogSpan) =
        $"count={span.count} firstEventId={span.firstId} "
        + $"lastEventId={span.lastId} {span.firstDetail}"

    let private writeSpan
        (dataDir: string option)
        (kind: string)
        (span: LogSpan option) =
        match span with
        | None -> ()
        | Some span ->
            ErrorLog.appendForDataDir dataDir kind (spanDetail span)

    let writeDecodeDrops (dataDir: string option) (span: LogSpan option) =
        writeSpan dataDir "EVENT-DECODE-DROP" span

    let recoverLogging
        (dataDir: string option)
        (state: GraphAtEvent)
        (log: EventLog) =
        let span = ref None
        let onInvalid eventId reason =
            span.Value <-
                noteStartupDrop span.Value (EventId.toJson eventId) reason
        let recovered = EventLog.recoverOnInvalid onInvalid state log
        writeSpan dataDir "RECOVER-INVALID" span.Value
        recovered
