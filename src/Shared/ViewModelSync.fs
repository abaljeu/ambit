namespace Gambol.Shared

open Gambol.Shared

type SyncState =
    | Idle                       // all confirmed, nothing pending
    | Sending of attempt: int    // POST in-flight; attempt = 1-based send count
    | Polling                    // GET poll in-flight
    | Uploading                  // workspace file push in progress (blocks poll)
    | Loading                    // Load Fetch+Poll in-flight (blocks poll/submit)
    | WaitingToRetry of attempt: int * baseEventId: EventId * events: Ev list
    | ServerRejected  // server returned 400 — change cannot be applied; reload required
    | CodeOutdated    // reload required; not set from apiVersion
    | DataOutdated    // server has newer data with no local pending — reload required

/// A multi-phase request that must start from a settled event id, so it rides the
/// change-ops queue instead of running while a submit or poll is in flight.
type QueuedRequest =
    | QueuedLoad
    /// Preserve a desktop target while another workspace push is in flight.
    | QueuedWorkspacePush of WorkspaceSyncScope * subjectId: NodeId option

/// Optimistic graph at the last server event id before catch-up replay.
type CatchUpBaseline =
    { eventId: Gambol.Shared.EventId
      graph: Graph }

type SyncInfo =
    { syncState: SyncState
      pending: Ev list
      /// Requests parked behind `pending` (see `SyncPlanner.tryReleaseQueued`).
      queuedRequests: QueuedRequest list
      /// Baseline noted from a Post external-changes signal until Poll replay completes.
      catchUp: CatchUpBaseline option
      /// Wanted ids left Absent by a decoded Server reply; cleared on non-Notice Events.
      unansweredWantIds: Set<NodeId>
      isPollingActive: bool
      isServerReady: bool
      /// True after StateLoaded installs the first GraphAtEvent.
      hasGraphAtEvent: bool
      syncRiskAcknowledged: bool }

[<RequireQualifiedAccess>]
module SyncInfo =
    let initial: SyncInfo =
        { syncState = Idle
          pending = []
          queuedRequests = []
          catchUp = None
          unansweredWantIds = Set.empty
          isPollingActive = false
          isServerReady = false
          hasGraphAtEvent = false
          syncRiskAcknowledged = false }

    let withPending (pending: Ev list) (si: SyncInfo) : SyncInfo =
        { si with pending = pending }

    /// Park a request behind the change-ops queue. Pressing the command again while
    /// it waits is not a second request.
    let queueRequest (request: QueuedRequest) (si: SyncInfo) : SyncInfo =
        if List.contains request si.queuedRequests then si
        else { si with queuedRequests = si.queuedRequests @ [ request ] }

    let withServerReady ready (si: SyncInfo) : SyncInfo =
        { si with isServerReady = ready }

    let withGraphAtEvent loaded (si: SyncInfo) : SyncInfo =
        { si with hasGraphAtEvent = loaded }

    let withCatchUp catchUp (si: SyncInfo) : SyncInfo =
        { si with catchUp = catchUp }

    let clearCatchUp (si: SyncInfo) : SyncInfo =
        { si with catchUp = None }

    let withUnansweredWantIds (ids: Set<NodeId>) (si: SyncInfo) : SyncInfo =
        { si with unansweredWantIds = ids }

    let clearUnansweredWantIds (si: SyncInfo) : SyncInfo =
        { si with unansweredWantIds = Set.empty }

    /// Updates sync state. Clears risk acknowledgment when crossing the risk boundary.
    let withSyncState (newState: SyncState) (si: SyncInfo) : SyncInfo =
        let inRisk =
            function
            | ServerRejected | CodeOutdated | DataOutdated -> true
            | _ -> false
        let wasR = inRisk si.syncState
        let nowR = inRisk newState
        if wasR = nowR then { si with syncState = newState }
        else { si with syncState = newState; syncRiskAcknowledged = false }

/// What Upload should do for the current Load focus.
[<RequireQualifiedAccess>]
type WorkspaceUploadAction =
    /// Workspaces focus: pick folder, create named workspace, map, push.
    | CreateWorkspaceFromFolder
    /// Desktop WebDAV push; Some fileId → Parse that file after push (single-file only).
    | DesktopPush of parseFileId: NodeId option
    /// Web (no desktop): stub-reconcile DataDir children under focus.
    | ReconcileServerDisk
    /// Web (no desktop): parse/reconcile file from DataDir into the graph.
    | ParseServerDisk of NodeId
    | Unavailable of reason: string

type Effect =
    | SubmitPendingBatch of baseEventId: EventId * events: Ev list
    /// Find and Move after the search text settles. Query does not use this.
    | RequestSearchPicture of text: string * zoomRoot: NodeId
    /// Arm the quiet gap. The gap sends no Start until it elapses.
    | ArmSearchQuietGap of query: string
    /// A text change or a closed dialog drops an unsent Start.
    | CancelSearchQuietGap
    /// Load carries the desk plan chosen for this command. Save and git Load pass None.
    | SubmitLoadSaveCommand of
        LoadSaveCommandRequest * WorkspaceUploadAction option
    | PollServer of eventId: EventId
    | LoadServer of eventId: EventId * targets: LoadTarget list
    | ScheduleRetry of delayMs: int
    /// The change-ops queue settled: run a request that was parked behind it.
    | RunQueuedRequest of QueuedRequest
    | SavePendingQueue of Ev list
    | RequestDesktopFileStatus of nodeId: NodeId * path: string
    | RequestServerFileStatus of nodeId: NodeId * path: string
    /// Desktop: refresh mapped labels + sync-ledger facts for path-status UI.
    | RequestWorkspacePathSyncSnapshot
    /// Refresh Workspace bullet-tip git remotes from server work trees.
    | RequestWorkspaceRemotes
    /// After create or Upload: async inventory, then local stubs + structure POST.
    | ContinueWorkspaceStubsThenPush of WorkspaceSyncScope * subjectId: NodeId option
    /// After local stubs painted: async structure Change POST, then workspace-push.
    | ContinuePostUploadStructure of
        Ev * WorkspaceSyncScope * subjectId: NodeId option
    /// Deferred async workspace-push. Some id is the Load subject after the push.
    | ContinueWorkspacePush of WorkspaceSyncScope * subjectId: NodeId option
    /// Poll `GET /_desktop/workspace-download?id=` until job completes or fails.
    | ContinueWorkspaceDownload of jobId: string
    /// Existing desk Save POST to `/{file}/save`.
    | ContinueDeskSave
    /// Arm (or re-arm) the debounced auto-download tick after a delay.
    | ScheduleAutoDownloadTick of delayMs: int
