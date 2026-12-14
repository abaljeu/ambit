namespace Gambol.Server

[<RequireQualifiedAccess>]
module AdminRegistry =

    let tools = [ GitLock.gitStatusTool; GitLock.clearGitLockTool ]

    let listRegisteredTools () =
        AdminTool.listToolInfo tools

    let apply dataDir graph nodeId toolName =
        AdminTool.apply tools dataDir graph nodeId toolName

    let actorOrder dataDir toolName nodeId =
        AdminTool.actorOrder tools dataDir toolName nodeId
