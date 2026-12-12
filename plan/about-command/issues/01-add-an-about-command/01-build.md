Check: pass

Deviation: `src/Server/Gambol.Server.fsproj` compiles `BuildInfo.fs` before `RouteAppShell.fs`, so `renderGambolHtml` can name `BuildInfo.programVersion`.
