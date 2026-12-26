namespace Gambol.Shared

/// Split graph-only ops so each DbAgent applyBatch stays under 8s.
[<RequireQualifiedAccess>]
module GraphOnlyChangeChunks =

    /// Max ops per postGraphOnlyChange. DbAgent wraps apply in 8000ms.
    [<Literal>]
    let maxOps = 80

    let split (ops: Op list) : Op list list =
        match ops with
        | [] -> []
        | _ -> List.chunkBySize maxOps ops

    type private ChunkAcc =
        { limit: int
          chunksRev: Op list list
          currentRev: Op list
          currentCount: int }

    type private ParsedPlan =
        { bundles: Map<NodeId, Op list>
          newIds: Set<NodeId>
          existingFieldOps: Op list
          structuralOps: Op list
          stamps: Op list }

    type private Phase2Result =
        { existingOps: Op list
          childMap: Map<NodeId, ChildNode list>
          targets: Map<NodeId, ChildNode list>
          movedSource: Map<NodeId, NodeId> }

    type private AttachContext =
        { bundles: Map<NodeId, Op list>
          newIds: Set<NodeId>
          targets: Map<NodeId, ChildNode list> }

    type private AttachState =
        { acc: ChunkAcc
          childMap: Map<NodeId, ChildNode list>
          movedSource: Map<NodeId, NodeId>
          emittedNew: Set<NodeId> }

    type private StructPack =
        { acc: ChunkAcc
          groupRev: Op list
          balance: Map<NodeId, int>
          futureAdds: Map<NodeId, int> }

    let private createdId = function
        | Op.NewNode(nodeId, _)
        | Op.NewSpecialNode(nodeId, _, _) -> Some nodeId
        | _ -> None

    let private fieldId = function
        | Op.SetText(nodeId, _, _)
        | Op.SetClasses(nodeId, _, _)
        | Op.SetName(nodeId, _, _) -> Some nodeId
        | _ -> None

    let private isStamp = function
        | Op.SetUpdateTime _ -> true
        | _ -> false

    let private prependRev (acc: Op list) (ops: Op list) =
        ops |> List.fold (fun xs op -> op :: xs) acc

    let private emptyAcc (limit: int) : ChunkAcc =
        { limit = limit
          chunksRev = []
          currentRev = []
          currentCount = 0 }

    let private flush (acc: ChunkAcc) : ChunkAcc =
        if acc.currentCount = 0 then
            acc
        else
            { acc with
                chunksRev = List.rev acc.currentRev :: acc.chunksRev
                currentRev = []
                currentCount = 0 }

    let private pushUnit (ops: Op list) (acc: ChunkAcc) : ChunkAcc =
        let len = ops.Length
        if len = 0 then
            acc
        else
            let ready =
                if acc.currentCount > 0 && acc.currentCount + len > acc.limit then
                    flush acc
                else
                    acc
            { ready with
                currentRev = prependRev ready.currentRev ops
                currentCount = ready.currentCount + len }

    let private finishChunks (stamps: Op list) (acc: ChunkAcc) : Op list list =
        let flushed = flush acc
        match flushed.chunksRev with
        | [] ->
            if List.isEmpty stamps then [] else [ stamps ]
        | last :: priorRev ->
            List.rev ((last @ stamps) :: priorRev)

    let private addBundleOp
        (nodeId: NodeId)
        (op: Op)
        (bundlesRev: Map<NodeId, Op list>)
        =
        let prior = Map.tryFind nodeId bundlesRev |> Option.defaultValue []
        Map.add nodeId (op :: prior) bundlesRev

    let private parsePlan (ops: Op list) : ParsedPlan =
        let stamps, nonStamps = ops |> List.partition isStamp
        let newIds =
            nonStamps
            |> List.choose createdId
            |> Set.ofList
        let step (bundlesRev, fieldRev, structRev, seenReplace) op =
            match createdId op with
            | Some nodeId ->
                addBundleOp nodeId op bundlesRev, fieldRev, structRev, seenReplace
            | None ->
                match fieldId op with
                | Some nodeId when Set.contains nodeId newIds ->
                    addBundleOp nodeId op bundlesRev,
                    fieldRev,
                    structRev,
                    seenReplace
                | Some _ when not seenReplace ->
                    bundlesRev, op :: fieldRev, structRev, seenReplace
                | Some _ ->
                    bundlesRev, fieldRev, op :: structRev, seenReplace
                | None ->
                    bundlesRev, fieldRev, op :: structRev, true
        let bundlesRev, fieldRev, structRev, _ =
            nonStamps |> List.fold step (Map.empty, [], [], false)
        { bundles = bundlesRev |> Map.map (fun _ xs -> List.rev xs)
          newIds = newIds
          existingFieldOps = List.rev fieldRev
          structuralOps = List.rev structRev
          stamps = stamps }

    let private ownerIdsOf (children: ChildNode list) : Set<NodeId> =
        children
        |> List.choose (fun c ->
            if c.ref = Ownership.Owner then Some c.id else None)
        |> Set.ofList

    let private allTargetsOf (structuralOps: Op list) =
        structuralOps
        |> List.fold
            (fun acc op ->
                match op with
                | Op.Replace(parentId, _, newChildren) ->
                    Map.add parentId newChildren acc
                | _ -> acc)
            Map.empty

    let private movedToNewOf
        (newIds: Set<NodeId>)
        (allTargets: Map<NodeId, ChildNode list>)
        =
        allTargets
        |> Map.fold
            (fun acc parentId target ->
                if not (Set.contains parentId newIds) then
                    acc
                else
                    target
                    |> List.fold
                        (fun ids c ->
                            if c.ref = Ownership.Owner
                               && not (Set.contains c.id newIds) then
                                Set.add c.id ids
                            else
                                ids)
                        acc)
            Set.empty

    let private recordMoved
        (parentId: NodeId)
        (keptMoved: ChildNode list)
        (movedSource: Map<NodeId, NodeId>)
        =
        keptMoved
        |> List.fold (fun acc c -> Map.add c.id parentId acc) movedSource

    type private Phase2Step =
        { childMap: Map<NodeId, ChildNode list>
          movedSource: Map<NodeId, NodeId>
          existingRev: Op list }

    let private stepExistingOp
        (newIds: Set<NodeId>)
        (movedToNew: Set<NodeId>)
        (st: Phase2Step)
        (op: Op)
        : Phase2Step =
        match op with
        | Op.Replace(parentId, _, _) when Set.contains parentId newIds -> st
        | Op.Replace(parentId, _, newChildren) ->
            let current = Map.tryFind parentId st.childMap |> Option.defaultValue []
            let existingNew =
                newChildren
                |> List.filter (fun c -> not (Set.contains c.id newIds))
            let existingNewOwners = ownerIdsOf existingNew
            let keptMoved =
                current
                |> List.filter (fun c ->
                    c.ref = Ownership.Owner
                    && Set.contains c.id movedToNew
                    && not (Set.contains c.id existingNewOwners))
            let nextMoved = recordMoved parentId keptMoved st.movedSource
            let nextExisting = existingNew @ keptMoved
            if nextExisting = current then
                { st with movedSource = nextMoved }
            else
                let replaceOp = Op.Replace(parentId, current, nextExisting)
                { childMap = Map.add parentId nextExisting st.childMap
                  movedSource = nextMoved
                  existingRev = replaceOp :: st.existingRev }
        | _ ->
            { st with existingRev = op :: st.existingRev }

    let private buildPhase2 (graph: Graph) (plan: ParsedPlan) : Phase2Result =
        let allTargets = allTargetsOf plan.structuralOps
        let movedToNew = movedToNewOf plan.newIds allTargets
        let newTargets =
            allTargets
            |> Map.filter (fun parentId children ->
                Set.contains parentId plan.newIds
                || children |> List.exists (fun c -> Set.contains c.id plan.newIds))
        let initial =
            { childMap = graph.childMap
              movedSource = Map.empty
              existingRev = [] }
        let finalStep =
            plan.structuralOps
            |> List.fold (stepExistingOp plan.newIds movedToNew) initial
        { existingOps = List.rev finalStep.existingRev
          childMap = finalStep.childMap
          targets = newTargets
          movedSource = finalStep.movedSource }

    let private adjustMapCount
        (delta: int)
        (nodeId: NodeId)
        (counts: Map<NodeId, int>)
        =
        let next = (Map.tryFind nodeId counts |> Option.defaultValue 0) + delta
        if next = 0 then Map.remove nodeId counts else Map.add nodeId next counts

    let private futureAddsOf (existingOps: Op list) : Map<NodeId, int> =
        existingOps
        |> List.fold
            (fun acc op ->
                match op with
                | Op.Replace(_, oldChildren, newChildren) ->
                    let added =
                        Set.difference (ownerIdsOf newChildren) (ownerIdsOf oldChildren)
                    added |> Set.fold (fun m id -> adjustMapCount 1 id m) acc
                | _ -> acc)
            Map.empty

    let private applyReplaceBalance
        (pack: StructPack)
        (oldC: ChildNode list)
        (newC: ChildNode list)
        =
        let oldOwners = ownerIdsOf oldC
        let newOwners = ownerIdsOf newC
        let removed = Set.difference oldOwners newOwners
        let added = Set.difference newOwners oldOwners
        let nextFuture =
            added |> Set.fold (fun m id -> adjustMapCount -1 id m) pack.futureAdds
        let nextBalance =
            pack.balance
            |> fun b -> removed |> Set.fold (fun m id -> adjustMapCount -1 id m) b
            |> fun b -> added |> Set.fold (fun m id -> adjustMapCount 1 id m) b
        nextBalance, nextFuture

    let private isBalanced (balance: Map<NodeId, int>) (futureAdds: Map<NodeId, int>) =
        balance
        |> Map.forall (fun id delta ->
            delta < 0 && (Map.tryFind id futureAdds |> Option.defaultValue 0) = 0)

    let private packExistingStructural
        (fieldOps: Op list)
        (existingOps: Op list)
        (acc: ChunkAcc)
        : ChunkAcc =
        let afterFields =
            fieldOps |> List.fold (fun a op -> pushUnit [ op ] a) acc
        let initial: StructPack =
            { acc = afterFields
              groupRev = []
              balance = Map.empty
              futureAdds = futureAddsOf existingOps }
        let step (pack: StructPack) op =
            let nextBalance, nextFuture =
                match op with
                | Op.Replace(_, oldC, newC) -> applyReplaceBalance pack oldC newC
                | _ -> pack.balance, pack.futureAdds
            let nextGroup = op :: pack.groupRev
            if isBalanced nextBalance nextFuture then
                { acc = pushUnit (List.rev nextGroup) pack.acc
                  groupRev = []
                  balance = Map.empty
                  futureAdds = nextFuture }
            else
                { pack with
                    groupRev = nextGroup
                    balance = nextBalance
                    futureAdds = nextFuture }
        let donePack = existingOps |> List.fold step initial
        if List.isEmpty donePack.groupRev then
            donePack.acc
        else
            pushUnit (List.rev donePack.groupRev) donePack.acc

    let private bundleOf (ctx: AttachContext) (nodeId: NodeId) =
        Map.tryFind nodeId ctx.bundles |> Option.defaultValue []

    let private bundleLen (ctx: AttachContext) (nodeId: NodeId) =
        (bundleOf ctx nodeId).Length

    let private takeBatch
        (ctx: AttachContext)
        (budget: int)
        (children: ChildNode list)
        : ChildNode list * ChildNode list =
        let rec take used (accRev: ChildNode list) (rest: ChildNode list) =
            match rest with
            | [] -> List.rev accRev, []
            | child :: tail ->
                let len = bundleLen ctx child.id
                if not (List.isEmpty accRev) && used + len > budget then
                    List.rev accRev, rest
                else
                    take (used + len) (child :: accRev) tail
        take 0 [] children

    let private removeMovedFromSources
        (adopted: ChildNode list)
        (state: AttachState)
        =
        let grouped =
            adopted
            |> List.choose (fun c ->
                Map.tryFind c.id state.movedSource
                |> Option.map (fun src -> src, c.id))
            |> List.groupBy fst
            |> List.map (fun (src, pairs) -> src, pairs |> List.map snd |> Set.ofList)
        grouped
        |> List.fold
            (fun (childMap, opsRev) (srcParent, ids) ->
                let oldSrc = Map.tryFind srcParent childMap |> Option.defaultValue []
                let nextSrc =
                    oldSrc
                    |> List.filter (fun c ->
                        not (c.ref = Ownership.Owner && Set.contains c.id ids))
                if nextSrc = oldSrc then
                    childMap, opsRev
                else
                    Map.add srcParent nextSrc childMap,
                    Op.Replace(srcParent, oldSrc, nextSrc) :: opsRev)
            (state.childMap, [])

    let private adoptMovedChildren
        (parentId: NodeId)
        (target: ChildNode list)
        (adopted: ChildNode list)
        (state: AttachState)
        : AttachState =
        let childMap1, removeOpsRev = removeMovedFromSources adopted state
        let currentParent = Map.tryFind parentId childMap1 |> Option.defaultValue []
        let present = Set.union (Set.ofList currentParent) (Set.ofList adopted)
        let nextParent = target |> List.filter (fun c -> Set.contains c present)
        let attachOps =
            if nextParent = currentParent then
                List.rev removeOpsRev
            else
                List.rev (Op.Replace(parentId, currentParent, nextParent) :: removeOpsRev)
        let nextMoved =
            adopted
            |> List.fold (fun m c -> Map.remove c.id m) state.movedSource
        { state with
            acc = pushUnit attachOps state.acc
            childMap = Map.add parentId nextParent childMap1
            movedSource = nextMoved }

    let private nextChildrenForBatch
        (target: ChildNode list)
        (batch: ChildNode list)
        (parentId: NodeId)
        (state: AttachState)
        =
        let current = Map.tryFind parentId state.childMap |> Option.defaultValue []
        let present = Set.union (Set.ofList current) (Set.ofList batch)
        let inTarget = target |> List.filter (fun c -> Set.contains c present)
        let inTargetIds = inTarget |> List.map (fun c -> c.id) |> Set.ofList
        let stillHeldMoved =
            current
            |> List.filter (fun c ->
                c.ref = Ownership.Owner
                && Map.containsKey c.id state.movedSource
                && not (Set.contains c.id inTargetIds))
        current, inTarget @ stillHeldMoved

    let private prepareBatchAcc
        (ctx: AttachContext)
        (remaining: ChildNode list)
        (acc: ChunkAcc)
        : ChunkAcc =
        match remaining with
        | [] -> acc
        | first :: _ when acc.currentCount > 0 ->
            let totalNeeded =
                (remaining |> List.sumBy (fun c -> bundleLen ctx c.id)) + 1
            let firstNeeded = bundleLen ctx first.id + 1
            if (totalNeeded <= acc.limit && acc.currentCount + totalNeeded > acc.limit)
               || acc.currentCount + firstNeeded > acc.limit then
                flush acc
            else
                acc
        | _ -> acc

    let rec private attachBatches
        (ctx: AttachContext)
        (parentId: NodeId)
        (remaining: ChildNode list)
        (state: AttachState)
        : AttachState =
        match remaining with
        | [] -> state
        | _ ->
            let target = Map.tryFind parentId ctx.targets |> Option.defaultValue []
            let readyAcc = prepareBatchAcc ctx remaining state.acc
            let budget = max 1 (readyAcc.limit - readyAcc.currentCount - 1)
            let batch, rest = takeBatch ctx budget remaining
            let batchOpsRev =
                batch
                |> List.fold (fun ops c -> prependRev ops (bundleOf ctx c.id)) []
            let current, nextChildren =
                nextChildrenForBatch target batch parentId state
            let unitOps =
                List.rev (Op.Replace(parentId, current, nextChildren) :: batchOpsRev)
            let nextChildMap =
                batch
                |> List.fold
                    (fun m c ->
                        if Map.containsKey c.id m then m else Map.add c.id [] m)
                    (Map.add parentId nextChildren state.childMap)
            let nextEmitted =
                batch |> List.fold (fun s c -> Set.add c.id s) state.emittedNew
            attachBatches
                ctx
                parentId
                rest
                { state with
                    acc = pushUnit unitOps readyAcc
                    childMap = nextChildMap
                    emittedNew = nextEmitted }

    let rec private attachParent
        (ctx: AttachContext)
        (parentId: NodeId)
        (state: AttachState)
        : AttachState =
        let target = Map.tryFind parentId ctx.targets |> Option.defaultValue []
        let afterAdopt =
            if Set.contains parentId ctx.newIds then
                let adopted =
                    target
                    |> List.filter (fun c ->
                        c.ref = Ownership.Owner
                        && Map.containsKey c.id state.movedSource)
                if List.isEmpty adopted then
                    state
                else
                    adoptMovedChildren parentId target adopted state
            else
                state
        let newOwners =
            target
            |> List.filter (fun c ->
                c.ref = Ownership.Owner
                && Set.contains c.id ctx.newIds
                && not (Set.contains c.id afterAdopt.emittedNew))
        let afterBatch = attachBatches ctx parentId newOwners afterAdopt
        newOwners
        |> List.fold
            (fun st c ->
                if Map.containsKey c.id ctx.targets then
                    attachParent ctx c.id st
                else
                    st)
            afterBatch

    let private attachRefs (ctx: AttachContext) (state: AttachState) : AttachState =
        ctx.targets
        |> Map.fold
            (fun st parentId target ->
                let current = Map.tryFind parentId st.childMap |> Option.defaultValue []
                if current = target then
                    st
                else
                    { st with
                        acc = pushUnit [ Op.Replace(parentId, current, target) ] st.acc
                        childMap = Map.add parentId target st.childMap })
            state

    let private rootParentsOf (newIds: Set<NodeId>) (targets: Map<NodeId, ChildNode list>) =
        targets
        |> Map.toList
        |> List.choose (fun (parentId, target) ->
            if not (Set.contains parentId newIds)
               && target |> List.exists (fun c ->
                   c.ref = Ownership.Owner && Set.contains c.id newIds) then
                Some parentId
            else
                None)

    /// Ownership-complete chunks: every prefix attaches created nodes.
    let splitOwnershipComplete (graph: Graph) (ops: Op list) : Op list list =
        if List.isEmpty ops then
            []
        elif ops.Length <= maxOps then
            [ ops ]
        else
            let plan = parsePlan ops
            let phase2 = buildPhase2 graph plan
            let limit = max 1 (maxOps - plan.stamps.Length)
            let afterExisting =
                packExistingStructural
                    plan.existingFieldOps
                    phase2.existingOps
                    (emptyAcc limit)
            let ctx: AttachContext =
                { bundles = plan.bundles
                  newIds = plan.newIds
                  targets = phase2.targets }
            let initial: AttachState =
                { acc = afterExisting
                  childMap = phase2.childMap
                  movedSource = phase2.movedSource
                  emittedNew = Set.empty }
            let roots = rootParentsOf plan.newIds phase2.targets
            let afterOwners =
                roots |> List.fold (fun st parentId -> attachParent ctx parentId st) initial
            let finalState = attachRefs ctx afterOwners
            if finalState.emittedNew.Count = plan.newIds.Count
               && Map.isEmpty finalState.movedSource then
                finishChunks plan.stamps finalState.acc
            else
                split ops
