namespace Gambol.Server

[<RequireQualifiedAccess>]
module AdminRegistry =

    let tools = [ GitLock.gitStatusTool; GitLock.clearGitLockTool ]

    let listRegisteredTools () =
        AdminTool.listToolInfo tools

    let runRegisteredTool (context: AdminToolContext) (toolName: string) =
        AdminTool.runRegisteredTool tools context toolName
