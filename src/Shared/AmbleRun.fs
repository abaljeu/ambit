namespace Gambol.Shared

[<RequireQualifiedAccess>]
module AmbleRun =

    let private isSpecialFocus (graph: Graph) (focusNodeId: NodeId) : bool =
        match Map.tryFind focusNodeId graph.nodes with
        | None -> false
        | Some node ->
            match node.kind with
            | Special _ -> true
            | Normal -> false

    let private emptyPlan : ExprRun.Plan = { ops = []; unfold = false }

    let runPlan
        (focusNodeId: NodeId)
        (graph: Graph)
        (line: string)
        : Result<ExprRun.Plan, string> =
        if isSpecialFocus graph focusNodeId
           || CommandRequest.isCommandLineText line then
            Ok emptyPlan
        else
            match ExprRun.run focusNodeId graph line with
            | ExprRun.Apply plan -> Ok plan
            | ExprRun.Ignore -> Ok emptyPlan

    let run (focusNodeId: NodeId) (graph: Graph) (line: string) : Result<Op list, string> =
        runPlan focusNodeId graph line |> Result.map (fun plan -> plan.ops)

    let runPlanOnNode
        (focusNodeId: NodeId)
        (graph: Graph)
        : Result<ExprRun.Plan, string> =
        match Map.tryFind focusNodeId graph.nodes with
        | None -> Ok emptyPlan
        | Some node -> runPlan focusNodeId graph node.text

    let shouldExec (graph: Graph) (focusNodeId: NodeId) : bool =
        if isSpecialFocus graph focusNodeId then
            false
        else
            match Map.tryFind focusNodeId graph.nodes with
            | None -> false
            | Some node ->
                let line = node.text
                not (CommandRequest.isCommandLineText line)
                && ExprRun.isRunStatement line

    /// Unfold the query node's instance one level (spec: unfold that Node).
    let applyUnfold
        (unfold: bool)
        (instanceId: SiteId)
        (graph: Graph)
        (siteMap: SiteMap)
        (nextId: SiteId)
        : SiteMap * SiteId =
        if unfold then
            ViewModel.expandEntry instanceId graph siteMap nextId
        else
            siteMap, nextId