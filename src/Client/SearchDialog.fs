module Gambol.Client.SearchDialog

open Gambol.Shared
open Gambol.Shared.ViewModel

let mutable lastNodeSearchQuery = ""

let private rememberSearchQuery (q: string) : unit =
    lastNodeSearchQuery <- q

/// The 320px result viewport shows about nine 35px rows; keep a small prefetch margin.
let private searchPageSize = 12

/// Result cap written on the search request. The quiet-gap gate uses this too.
let searchPictureCount = ViewModelSearch.searchHitCap

type private SearchCache =
    { query: string
      zoomRoot: NodeId
      graph: Graph
      resultsRev: NodeSearchResult list
      cursor: ViewModelSearch.SearchCursor option }

let mutable private searchCache: SearchCache option = None

let resetSearchResults () : unit =
    searchCache <- None

let private clientHitCount (model: VM) (query: string) : int =
    ViewModelSearch.searchNodes query model.zoomRoot model.graph
    |> List.length

/// The quiet gap has ended for `armedText`. A newer query sends nothing.
let searchPictureEffects (armedText: string) (model: VM) : VM * Effect list =
    match model.mode with
    | SearchDialog s ->
        let hits = clientHitCount model s.query
        let gap =
            SearchPicture.awaitGap
                hits
                searchPictureCount
                (SearchPicture.Text armedText)
        match
            SearchPicture.startAfterGap
                gap
                (SearchPicture.Text s.query)
                hits
                searchPictureCount
        with
        | None -> model, []
        | Some _ ->
            model, [ RequestSearchPicture (s.query, model.zoomRoot) ]
    | _ -> model, []

let private installCarried (carried: SearchPicture.CarriedWant) (model: VM) : VM =
    if carried.nodes.IsEmpty && carried.childMap.IsEmpty then
        model
    else
        match
            ResidentProjection.installWantAnswer
                carried.childMap
                carried.nodes
                model.graph
        with
        | Ok graph -> { model with graph = graph }
        | Error _ -> model

let private clientFoundIds (model: VM) (query: string) : Set<NodeId> =
    ViewModelSearch.searchNodes query model.zoomRoot model.graph
    |> List.map (fun hit -> hit.nodeId)
    |> Set.ofList

let applyServerReply
    (count: int)
    (reply: SearchPicture.Reply)
    (carried: SearchPicture.CarriedWant)
    (model: VM)
    : VM * Effect list =
    match model.mode with
    | SearchDialog s ->
        let model = installCarried carried model
        let hits = clientHitCount model s.query
        let ids =
            SearchPicture.keepReplyExcluding
                { clientHitCount = hits
                  count = count
                  current = SearchPicture.Text s.query
                  exclude = clientFoundIds model s.query }
                s.serverHitIds
                reply
        { model with
            mode = SearchDialog { s with serverHitIds = ids } }, []
    | _ -> model, []

let private cacheMatches (s: SearchDialogState) (model: VM) (cache: SearchCache) : bool =
    cache.query = s.query
    && cache.zoomRoot = model.zoomRoot
    && LanguagePrimitives.PhysicalEquality cache.graph model.graph

let private loadPage (cache: SearchCache) : SearchCache =
    match cache.cursor with
    | None -> cache
    | Some cursor ->
        let page, nextCursor = ViewModelSearch.takeResults searchPageSize cursor
        { cache with
            resultsRev = List.fold (fun results result -> result :: results) cache.resultsRev page
            cursor = nextCursor }

let private startCache (s: SearchDialogState) (model: VM) : SearchCache =
    { query = s.query
      zoomRoot = model.zoomRoot
      graph = model.graph
      resultsRev = []
      cursor = ViewModelSearch.startSearch s.query model.zoomRoot model.graph }
    |> loadPage

let private sameSearchText (left: SearchCache) (right: SearchCache) : bool =
    left.query = right.query && left.zoomRoot = right.zoomRoot

/// A new walk for the same text must not wipe rows already shown.
let private holdShownRows (previous: SearchCache option) (fresh: SearchCache) : SearchCache =
    match previous with
    | Some prev when
        sameSearchText prev fresh
        && not prev.resultsRev.IsEmpty
        && fresh.resultsRev.IsEmpty ->
        { fresh with
            resultsRev = prev.resultsRev
            cursor = prev.cursor }
    | _ -> fresh

let private ensureSearchCache (s: SearchDialogState) (model: VM) : SearchCache =
    match searchCache with
    | Some cache when cacheMatches s model cache -> cache
    | previous ->
        let fresh = startCache s model
        let cache = holdShownRows previous fresh
        searchCache <- Some cache
        cache

let private rowFromNode (node: Node) : NodeSearchResult =
    { nodeId = node.id
      text = node.text
      name = node.name }

let private serverOnlyRows
    (s: SearchDialogState)
    (model: VM)
    (local: NodeSearchResult list)
    : NodeSearchResult list =
    let seen = local |> List.map (fun row -> row.nodeId) |> Set.ofList
    s.serverHitIds
    |> List.choose (fun id ->
        if Set.contains id seen then
            None
        else
            Map.tryFind id model.graph.nodes |> Option.map rowFromNode)

let currentSearchResults (model: VM) : NodeSearchResult list =
    match model.mode with
    | SearchDialog s ->
        let local =
            ensureSearchCache s model
            |> fun cache -> List.rev cache.resultsRev
        local @ serverOnlyRows s model local
    | _ -> []

let openSearchDialogWithOnPick
    (invokedCommand: string)
    (onPick: NodeSearchResult -> VM -> VM * Effect list)
    (model: VM)
    : VM * Effect list =
    resetSearchResults ()
    let next =
        { model with
            mode =
                SearchDialog
                    { invokedCommand = invokedCommand
                      query = lastNodeSearchQuery
                      selectedIndex = 0
                      returnTo = model.mode
                      onPick = onPick
                      serverHitIds = [] } }
    next, [ ArmSearchQuietGap lastNodeSearchQuery ]

let closeSearchDialogOp (model: VM) : VM * Effect list =
    match model.mode with
    | SearchDialog s ->
        rememberSearchQuery s.query
        resetSearchResults ()
        { model with mode = s.returnTo }, [ CancelSearchQuietGap ]
    | _ -> model, []

let searchSelectUpOp (model: VM) : VM * Effect list =
    match model.mode with
    | SearchDialog s ->
        { model with
            mode =
                SearchDialog
                    { s with
                        selectedIndex = max 0 (s.selectedIndex - 1) } }, []
    | _ -> model, []

let searchSelectDownOp (model: VM) : VM * Effect list =
    match model.mode with
    | SearchDialog s ->
        let cache = ensureSearchCache s model
        let loaded = cache.resultsRev.Length
        let cache =
            if s.selectedIndex + 1 >= loaded then loadPage cache else cache
        searchCache <- Some cache
        let n = List.length (currentSearchResults model)
        let cap = max 0 (n - 1)
        let next = min (s.selectedIndex + 1) cap
        { model with mode = SearchDialog { s with selectedIndex = next } }, []
    | _ -> model, []

let loadMoreSearchResultsOp (model: VM) : VM * Effect list =
    match model.mode with
    | SearchDialog s ->
        let cache = ensureSearchCache s model |> loadPage
        searchCache <- Some cache
        model, []
    | _ -> model, []

let private tryResultAtIndex
    (selectedIndex: int)
    (results: NodeSearchResult list)
    : NodeSearchResult option =
    if results.IsEmpty then
        None
    else
        selectedIndex
        |> min (results.Length - 1)
        |> max 0
        |> fun index -> List.tryItem index results

let runSearchSelectionOp (mode: Mode) (model: VM) : VM * Effect list =
    match mode with
    | SearchDialog s ->
        rememberSearchQuery s.query
        let closed = { model with mode = s.returnTo }
        let hit = currentSearchResults model |> tryResultAtIndex s.selectedIndex
        resetSearchResults ()
        match hit with
        | None -> model, []
        | Some hit -> s.onPick hit closed
    | _ -> model, []
